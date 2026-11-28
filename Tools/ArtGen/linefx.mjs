// Line-art VFX generator: hand-drawn look, white strokes with a black outline, 3 "boil" frames
// per shape (same drawing, re-jittered each frame, the way animators redraw a line 3 times).
//
//   node Tools/ArtGen/linefx.mjs assets            -> Assets/Art/FX/Line/<Name>_<0..2>.png + Halftone.png
//   node Tools/ArtGen/linefx.mjs preview out.png   -> contact sheet of every shape and frame
//
// Shapes are drawn in a -1..1 box (y up). Strokes are polylines (round caps); fills are closed
// polygons. Everything becomes one signed distance field: < 0 = white, < OUTLINE = black edge.
// White fills tint with Image.color in Unity while the black edge stays black.
// Hand-drawn sheets can replace any of these later: keep the file names.

import fs from "node:fs";
import path from "node:path";
import zlib from "node:zlib";

const FRAMES = 3;

// ---------------------------------------------------------------- random + jitter

function rng(seed) {
  let s = seed >>> 0 || 1;
  return () => { s ^= s << 13; s >>>= 0; s ^= s >>> 17; s ^= s << 5; s >>>= 0; return s / 4294967296; };
}
const TAU = Math.PI * 2;

// Subdivide a polyline so the boil wobbles along the line, not just at the corners.
function subdivide(pts, step, closed) {
  const out = [];
  const n = closed ? pts.length : pts.length - 1;
  for (let i = 0; i < n; i++) {
    const a = pts[i], b = pts[(i + 1) % pts.length];
    const k = Math.max(1, Math.ceil(Math.hypot(b[0] - a[0], b[1] - a[1]) / step));
    for (let j = 0; j < k; j++) out.push([a[0] + (b[0] - a[0]) * j / k, a[1] + (b[1] - a[1]) * j / k]);
  }
  if (!closed) out.push(pts[pts.length - 1]);
  return out;
}

// Smooth noise along the line: a few random sines, so the wobble looks drawn, not shaky.
function boil(pts, amp, r, closed) {
  const p = subdivide(pts, 0.06, closed);
  // Frequencies are per unit of line length, so short and long lines wobble alike.
  const w = [0, 1, 2].map(() => ({ f: 0.6 + r() * 1.6, ph: r() * TAU, a: (0.4 + r() * 0.6) * amp }));
  let s = 0;
  return p.map(([x, y], i) => {
    if (i > 0) s += Math.hypot(x - p[i - 1][0], y - p[i - 1][1]);
    const t = s;
    let dx = 0, dy = 0;
    for (const s of w) { dx += Math.sin(t * s.f * TAU + s.ph) * s.a; dy += Math.cos(t * s.f * TAU + s.ph * 1.3) * s.a; }
    return [x + dx, y + dy];
  });
}

// ---------------------------------------------------------------- distance field

function segDist(px, py, ax, ay, bx, by) {
  const abx = bx - ax, aby = by - ay;
  const t = Math.max(0, Math.min(1, ((px - ax) * abx + (py - ay) * aby) / (abx * abx + aby * aby || 1)));
  return Math.hypot(px - ax - abx * t, py - ay - aby * t);
}
function polySd(px, py, pts) {
  let d = Infinity, inside = false;
  for (let i = 0, j = pts.length - 1; i < pts.length; j = i++) {
    const [xi, yi] = pts[i], [xj, yj] = pts[j];
    d = Math.min(d, segDist(px, py, xi, yi, xj, yj));
    if ((yi > py) !== (yj > py) && px < (xj - xi) * (py - yi) / (yj - yi) + xi) inside = !inside;
  }
  return inside ? -d : d;
}

// shape = { strokes: [{pts, w}], fills: [pts] } -> RGBA buffer
function raster(shape, size, outline) {
  const buf = Buffer.alloc(size * size * 4);
  const px = 2 / size;
  // Bounding boxes keep it fast enough.
  const items = [
    ...shape.strokes.map(s => ({ s, bb: bbox(s.pts, s.w + outline) })),
    ...shape.fills.map(f => ({ f, bb: bbox(f, outline) })),
  ];
  for (let j = 0; j < size; j++) {
    const y = 1 - (j + 0.5) * px;
    for (let i = 0; i < size; i++) {
      const x = -1 + (i + 0.5) * px;
      let sd = Infinity;
      for (const it of items) {
        const b = it.bb;
        if (x < b[0] || x > b[2] || y < b[1] || y > b[3]) continue;
        if (it.s) {
          const p = it.s.pts;
          let d = Infinity;
          for (let k = 0; k < p.length - 1; k++) d = Math.min(d, segDist(x, y, p[k][0], p[k][1], p[k + 1][0], p[k + 1][1]));
          sd = Math.min(sd, d - it.s.w / 2);
        } else sd = Math.min(sd, polySd(x, y, it.f));
      }
      const white = clamp01(0.5 - sd / px);
      const all = clamp01(0.5 - (sd - outline) / px);
      const o = (j * size + i) * 4;
      const g = all > 0 ? Math.round(255 * white / all) : 0;
      buf[o] = buf[o + 1] = buf[o + 2] = g;
      buf[o + 3] = Math.round(255 * all);
    }
  }
  return { w: size, h: size, buf };
}
const clamp01 = v => Math.max(0, Math.min(1, v));
function bbox(pts, pad) {
  let a = [Infinity, Infinity, -Infinity, -Infinity];
  for (const [x, y] of pts) a = [Math.min(a[0], x), Math.min(a[1], y), Math.max(a[2], x), Math.max(a[3], y)];
  return [a[0] - pad, a[1] - pad, a[2] + pad, a[3] + pad];
}

// ---------------------------------------------------------------- shapes
// Each returns { strokes, fills } for one frame; r = that frame's random source.

const polar = (a, rad) => [Math.cos(a) * rad, Math.sin(a) * rad];
const arc = (cx, cy, rad, a0, a1, n = 24) => Array.from({ length: n + 1 }, (_, i) => {
  const a = a0 + (a1 - a0) * i / n; return [cx + Math.cos(a) * rad, cy + Math.sin(a) * rad];
});
const J = 0.025;   // boil amplitude

const SHAPES = {
  // 4 short dashes flying out (tap / like / pickup sparks).
  Spark: { size: 128, outline: 0.07, draw: r => ({
    strokes: [0, 1, 2, 3].map(k => {
      const a = k * TAU / 4 + TAU / 8 + (r() - 0.5) * 0.25;
      return { pts: boil([polar(a, 0.42), polar(a, 0.8)], J, r), w: 0.13 };
    }), fills: [] }) },

  // Boiled circle (pickup ring).
  Circle: { size: 128, outline: 0.06, draw: r => ({
    strokes: [{ pts: boil(arc(0, 0, 0.74, 0.3, 0.3 + TAU * 1.04, 40), J, r), w: 0.1 }], fills: [] }) },

  // Five-point star, filled (sticker / reward / drag icon).
  Star: { size: 128, outline: 0.08, draw: r => ({
    strokes: [], fills: [boil(Array.from({ length: 10 }, (_, k) => polar(TAU / 4 + k * TAU / 10, k % 2 ? 0.36 : 0.86)), J, r, true)] }) },

  // Sweat drop (fast drag / wrong).
  Sweat: { size: 128, outline: 0.08, draw: r => {
    const pts = [[0, 0.85], ...arc(0, -0.25, 0.48, TAU * 0.05, TAU * 0.45 - TAU, 20).reverse().map(p => p), ];
    return { strokes: [], fills: [boil([[0, 0.88], ...arc(0, -0.22, 0.5, Math.PI * 0.08, -Math.PI * 1.08, 22)], J, r, true)] };
  } },

  // Anger mark: four bent brackets around a gap. Tint red in Unity.
  Anger: { size: 128, outline: 0.07, draw: r => ({
    strokes: [0, 1, 2, 3].map(k => {
      const a = TAU / 8 + k * TAU / 4;
      const c = polar(a, 0.58);
      // Bracket bowed toward the centre.
      const t = [-Math.sin(a), Math.cos(a)];
      const p0 = [c[0] + t[0] * 0.32, c[1] + t[1] * 0.32], p2 = [c[0] - t[0] * 0.32, c[1] - t[1] * 0.32];
      const p1 = [c[0] * 0.55, c[1] * 0.55];
      return { pts: boil([p0, p1, p2], J, r), w: 0.15 };
    }), fills: [] }) },

  // Scribble cloud (the "angry tangle" over a wrong drop).
  Scribble: { size: 128, outline: 0.05, draw: r => {
    const pts = [];
    for (let i = 0; i <= 90; i++) {
      const t = i / 90, a = t * TAU * 5;
      pts.push([Math.cos(a) * 0.32 + (t - 0.5) * 1.1, Math.sin(a) * 0.36 + Math.sin(t * 7) * 0.12]);
    }
    return { strokes: [{ pts: boil(pts, J * 1.4, r), w: 0.07 }], fills: [] };
  } },

  // "?!"
  Huh: { size: 128, outline: 0.07, draw: r => ({
    strokes: [
      { pts: boil([...arc(-0.32, 0.42, 0.28, Math.PI * 0.95, -Math.PI * 0.4, 16), [-0.3, 0.05], [-0.3, -0.25]], J, r), w: 0.14 },
      { pts: boil([[-0.3, -0.58], [-0.3, -0.6]], J, r), w: 0.18 },
      { pts: boil([[0.38, 0.75], [0.33, -0.25]], J, r), w: 0.16 },
      { pts: boil([[0.32, -0.58], [0.32, -0.6]], J, r), w: 0.18 },
    ], fills: [] }) },

  // X (wrong).
  Cross: { size: 128, outline: 0.07, draw: r => ({
    strokes: [{ pts: boil([[-0.62, 0.62], [0.62, -0.62]], J, r), w: 0.2 }, { pts: boil([[0.62, 0.62], [-0.62, -0.62]], J, r), w: 0.2 }],
    fills: [] }) },

  // Manga focus lines: thin wedges pointing at the centre, empty middle (correct drop).
  Focus: { size: 256, outline: 0.02, draw: r => {
    const fills = [];
    const n = 30;
    for (let k = 0; k < n; k++) {
      const a = k * TAU / n + (r() - 0.5) * 0.12, w = 0.025 + r() * 0.03;
      const r0 = 0.5 + r() * 0.2;
      fills.push([polar(a - w, 1.05), polar(a + w, 1.05), polar(a, r0)]);
    }
    return { strokes: [], fills };
  } },

  // Line fireworks: rays with a dot at each tip.
  Fireworks: { size: 256, outline: 0.03, draw: r => {
    const strokes = [];
    for (let k = 0; k < 12; k++) {
      const a = k * TAU / 12 + (r() - 0.5) * 0.15, l = 0.68 + r() * 0.2;
      strokes.push({ pts: boil([polar(a, 0.3), polar(a, l)], J * 0.6, r), w: 0.05 });
      strokes.push({ pts: [polar(a, l + 0.1), polar(a, l + 0.1)], w: 0.08 });
    }
    return { strokes, fills: [] };
  } },

  // Spiky speech-burst backing for stamps (Persona / comic onomatopoeia).
  Burst: { size: 256, outline: 0.04, draw: r => {
    const pts = [];
    const n = 18;
    for (let k = 0; k < n * 2; k++) {
      const a = k * TAU / (n * 2);
      const rad = k % 2 ? 0.66 + r() * 0.06 : 0.86 + r() * 0.1;
      pts.push([Math.cos(a) * rad, Math.sin(a) * rad * 0.62]);
    }
    return { strokes: [], fills: [boil(pts, J * 0.5, r, true)] };
  } },

  // Noodle dash: one wavy speed line (drag trail, thumb streak). Stretched by Unity.
  Dash: { size: 128, outline: 0.06, draw: r => {
    const pts = Array.from({ length: 9 }, (_, i) => [-0.85 + i * 0.2125, Math.sin(i * 0.9 + r() * 2) * 0.08]);
    return { strokes: [{ pts: boil(pts, J * 0.6, r), w: 0.16 }], fills: [] };
  } },
};

// ---------------------------------------------------------------- halftone background tile

function halftone(size = 64) {
  const buf = Buffer.alloc(size * size * 4);
  const cell = size / 4;
  for (let j = 0; j < size; j++) for (let i = 0; i < size; i++) {
    // Dots on a 45-degree grid; radius grows down the tile row for a subtle gradient feel.
    const cx = (Math.floor(i / cell) + 0.5) * cell, cy = (Math.floor(j / cell) + 0.5) * cell;
    const ox = ((Math.floor(j / cell) % 2) * cell) / 2;
    const dx = ((i - cx - ox) % cell + cell * 1.5) % cell - cell / 2, dy = j - cy;
    const d = Math.hypot(dx, dy) - cell * 0.22;
    const a = clamp01(0.5 - d);
    const o = (j * size + i) * 4;
    buf[o] = buf[o + 1] = buf[o + 2] = 0;
    buf[o + 3] = Math.round(255 * a);
  }
  return { w: size, h: size, buf };
}

// ---------------------------------------------------------------- png

const CRC = (() => { const t = new Uint32Array(256); for (let n = 0; n < 256; n++) { let c = n; for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1; t[n] = c >>> 0; } return t; })();
function crc32(b) { let c = 0xffffffff; for (const x of b) c = CRC[(c ^ x) & 255] ^ (c >>> 8); return (c ^ 0xffffffff) >>> 0; }
function chunk(type, data) {
  const t = Buffer.from(type), l = Buffer.alloc(4), c = Buffer.alloc(4);
  l.writeUInt32BE(data.length); c.writeUInt32BE(crc32(Buffer.concat([t, data])));
  return Buffer.concat([l, t, data, c]);
}
function png({ w, h, buf }) {
  const ihdr = Buffer.alloc(13);
  ihdr.writeUInt32BE(w, 0); ihdr.writeUInt32BE(h, 4); ihdr[8] = 8; ihdr[9] = 6;
  const raw = Buffer.alloc((w * 4 + 1) * h);
  for (let j = 0; j < h; j++) buf.copy(raw, j * (w * 4 + 1) + 1, j * w * 4, (j + 1) * w * 4);
  return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk("IHDR", ihdr),
    chunk("IDAT", zlib.deflateSync(raw, { level: 9 })), chunk("IEND", Buffer.alloc(0))]);
}

// ---------------------------------------------------------------- main

function frames(name) {
  const s = SHAPES[name];
  let seed = 0; for (const ch of name) seed = seed * 31 + ch.charCodeAt(0);
  return Array.from({ length: FRAMES }, (_, f) => raster(s.draw(rng(seed * 7 + f * 977 + 13)), s.size, s.outline));
}

const [mode, out] = process.argv.slice(2);
if (mode === "assets") {
  const dir = path.join(process.cwd(), "Assets", "Art", "FX", "Line");
  fs.mkdirSync(dir, { recursive: true });
  for (const name of Object.keys(SHAPES)) {
    frames(name).forEach((img, f) => fs.writeFileSync(path.join(dir, `${name}_${f}.png`), png(img)));
    console.log(name);
  }
  fs.writeFileSync(path.join(dir, "Halftone.png"), png(halftone()));
  console.log("Halftone");
} else if (mode === "preview") {
  // Contact sheet: one row per shape, 3 frames, on a mid-blue background like the game.
  const cell = 128, names = Object.keys(SHAPES);
  const w = cell * FRAMES, h = cell * names.length;
  const buf = Buffer.alloc(w * h * 4);
  for (let p = 0; p < w * h; p++) { buf[p * 4] = 22; buf[p * 4 + 1] = 161; buf[p * 4 + 2] = 231; buf[p * 4 + 3] = 255; }
  names.forEach((name, row) => frames(name).forEach((img, f) => {
    const step = img.w / cell;
    for (let j = 0; j < cell; j++) for (let i = 0; i < cell; i++) {
      const s = (Math.floor(j * step) * img.w + Math.floor(i * step)) * 4, a = img.buf[s + 3] / 255;
      const o = ((row * cell + j) * w + f * cell + i) * 4;
      for (let c = 0; c < 3; c++) buf[o + c] = Math.round(buf[o + c] * (1 - a) + img.buf[s + c] * a);
    }
  }));
  fs.writeFileSync(out || "linefx-preview.png", png({ w, h, buf }));
  console.log("preview ->", out || "linefx-preview.png");
} else {
  console.log("usage: node Tools/ArtGen/linefx.mjs assets | preview <file.png>");
}
