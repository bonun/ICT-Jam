// Manga ink VFX generator: 3 "boil" frames per shape (the same drawing, re-jittered, the way
// animators redraw a line 3 times; Unity plays them on twos = 12 fps).
//
//   node Tools/ArtGen/linefx.mjs assets            -> Assets/Art/FX/Line/<Name>_<0..2>.png + Halftone.png
//   node Tools/ArtGen/linefx.mjs preview out.png   -> contact sheet of every shape and frame
//
// Two inks, like a manga page:
//   INK   = solid black, tapered to sharp points, thin white edge so it reads on dark feeds
//           (zigzag impact spikes, focus/speed lines, brush strokes, emphasis ticks)
//   PAPER = white fill with a black outline: tintable with Image.color in Unity
//           (explosion word bubble, flash star, sweat drop, anger mark)
// Everything is drawn in a -1..1 box (y up) as closed polygons -> one signed distance field.
// Hand-drawn sheets can replace any of these later: keep the file names.

import fs from "node:fs";
import path from "node:path";
import zlib from "node:zlib";

const FRAMES = 3;
const TAU = Math.PI * 2;
const INK = { fill: [12, 12, 14], edge: [255, 255, 255] };
const PAPER = { fill: [255, 255, 255], edge: [12, 12, 14] };

// ---------------------------------------------------------------- random + jitter

function rng(seed) {
  let s = seed >>> 0 || 1;
  return () => { s ^= s << 13; s >>>= 0; s ^= s >>> 17; s ^= s << 5; s >>>= 0; return s / 4294967296; };
}
const lerp = (a, b, t) => a + (b - a) * t;
const polar = (a, r) => [Math.cos(a) * r, Math.sin(a) * r];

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

// Smooth wobble along the line (frequency per unit length): the boil.
function boil(pts, amp, r, closed) {
  const p = subdivide(pts, 0.05, closed);
  const w = [0, 1, 2].map(() => ({ f: 0.6 + r() * 1.6, ph: r() * TAU, a: (0.4 + r() * 0.6) * amp }));
  let s = 0;
  return p.map(([x, y], i) => {
    if (i > 0) s += Math.hypot(x - p[i - 1][0], y - p[i - 1][1]);
    let dx = 0, dy = 0;
    for (const q of w) { dx += Math.sin(s * q.f * TAU + q.ph) * q.a; dy += Math.cos(s * q.f * TAU + q.ph * 1.3) * q.a; }
    return [x + dx, y + dy];
  });
}

// A brush stroke as a polygon: centreline + width profile w(t) (t = 0..1 along the line).
// Ends taper to sharp points like a G-pen stroke.
function stroke(center, widthAt) {
  const p = subdivide(center, 0.03, false);
  let total = 0; const acc = [0];
  for (let i = 1; i < p.length; i++) { total += Math.hypot(p[i][0] - p[i - 1][0], p[i][1] - p[i - 1][1]); acc.push(total); }
  const left = [], right = [];
  for (let i = 0; i < p.length; i++) {
    const a = p[Math.max(0, i - 1)], b = p[Math.min(p.length - 1, i + 1)];
    let tx = b[0] - a[0], ty = b[1] - a[1]; const l = Math.hypot(tx, ty) || 1; tx /= l; ty /= l;
    const w = widthAt(acc[i] / (total || 1)) / 2;
    left.push([p[i][0] - ty * w, p[i][1] + tx * w]);
    right.push([p[i][0] + ty * w, p[i][1] - tx * w]);
  }
  return [...left, ...right.reverse()];
}
const taper = (w, head = 0.15, tail = 1) => t => w * Math.min(1, t / head) * Math.pow(Math.max(0, 1 - t), 0.5 * tail + 0.2);
const spindle = (w, p = 0.7) => t => w * Math.pow(Math.sin(Math.PI * Math.min(1, Math.max(0, t))), p);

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
function bbox(pts, pad) {
  let a = [Infinity, Infinity, -Infinity, -Infinity];
  for (const [x, y] of pts) a = [Math.min(a[0], x), Math.min(a[1], y), Math.max(a[2], x), Math.max(a[3], y)];
  return [a[0] - pad, a[1] - pad, a[2] + pad, a[3] + pad];
}
const clamp01 = v => Math.max(0, Math.min(1, v));

// shape = { fills: [poly], lines: [{pts, w}] (uniform round lines), ink: INK|PAPER } -> RGBA
function raster(shape, size, outline) {
  const buf = Buffer.alloc(size * size * 4);
  const px = 2 / size;
  const items = [
    ...shape.fills.map(f => ({ f, bb: bbox(f, outline + px) })),
    ...(shape.lines || []).map(s => ({ s, bb: bbox(s.pts, s.w + outline + px) })),
  ];
  const { fill, edge } = shape.ink;
  for (let j = 0; j < size; j++) {
    const y = 1 - (j + 0.5) * px;
    for (let i = 0; i < size; i++) {
      const x = -1 + (i + 0.5) * px;
      let sd = Infinity;
      for (const it of items) {
        const b = it.bb;
        if (x < b[0] || x > b[2] || y < b[1] || y > b[3]) continue;
        if (it.f) sd = Math.min(sd, polySd(x, y, it.f));
        else {
          const p = it.s.pts; let d = Infinity;
          for (let k = 0; k < p.length - 1; k++) d = Math.min(d, segDist(x, y, p[k][0], p[k][1], p[k + 1][0], p[k + 1][1]));
          sd = Math.min(sd, d - it.s.w / 2);
        }
      }
      const inner = clamp01(0.5 - sd / px);
      const all = clamp01(0.5 - (sd - outline) / px);
      const o = (j * size + i) * 4;
      const k = all > 0 ? inner / all : 0;
      for (let c = 0; c < 3; c++) buf[o + c] = Math.round(lerp(edge[c], fill[c], k));
      buf[o + 3] = Math.round(255 * all);
    }
  }
  return { w: size, h: size, buf };
}

// ---------------------------------------------------------------- shapes
// Each draw(r) returns one frame; r = that frame's random source (the boil).

const J = 0.018;

// Lightning-zigzag spike (ref: comic impact burst): a centreline that kinks left/right,
// thick in the middle, razor tips at both ends.
// Drawn as one jagged polygon in (along, across) space: sharp tips at both ends and two hooked
// notches on each side, like the reference's ink spikes.
const BOLT = [[0, 0], [0.3, 0.08], [0.36, 0.015], [0.6, 0.13], [0.67, 0.05], [1, 0],
              [0.74, -0.09], [0.66, -0.02], [0.42, -0.12], [0.34, -0.035]];
function bolt(r, a, r0, r1, w) {
  const L = r1 - r0, ca = Math.cos(a), sa = Math.sin(a), flip = r() < 0.5 ? 1 : -1, wobble = 0.85 + r() * 0.3;
  const pts = BOLT.map(([u, v]) => {
    const along = r0 + u * L, across = v * flip * w * wobble;   // one width per bolt: no self-crossing
    return [ca * along - sa * across, sa * along + ca * across];
  });
  return boil(pts, J * 0.35, r, true);
}

const SHAPES = {
  // Emphasis ticks: 3 short tapered strokes fanning out (tap / like / pickup "!").
  Spark: { size: 128, outline: 0.035, draw: r => ({ ink: INK, fills: [-0.5, 0, 0.5].map(k => {
    const a = TAU / 4 + k * 0.9 + (r() - 0.5) * 0.15;
    return stroke(boil([polar(a, 0.95), polar(a, 0.3)], J * 0.5, r), taper(0.28, 0.25, 1.4));
  }) }) },

  // Pop ring: 10 short ink ticks around a centre (pickup / hit).
  Circle: { size: 128, outline: 0.03, draw: r => ({ ink: INK, fills: Array.from({ length: 10 }, (_, k) => {
    const a = k * TAU / 10 + (r() - 0.5) * 0.2, l = 0.62 + r() * 0.12;
    return stroke(boil([polar(a, 0.97), polar(a, l)], J * 0.4, r), taper(0.18, 0.2, 1.2));
  }) }) },

  // Sparkle / impact flash star: white 4-point star, black outline (ref: impact flash).
  Star: { size: 128, outline: 0.06, draw: r => ({ ink: PAPER, fills: [boil(Array.from({ length: 8 }, (_, k) =>
    polar(TAU / 4 + k * TAU / 8, k % 2 ? 0.2 + r() * 0.04 : (k % 4 ? 0.62 : 0.9) + r() * 0.06)), J * 0.5, r, true)] }) },

  // Manga sweat drop: white, black outline. Tintable.
  Sweat: { size: 128, outline: 0.08, draw: r => ({ ink: PAPER,
    fills: [boil([[0, 0.9], ...Array.from({ length: 23 }, (_, i) => polar(Math.PI * 0.08 - Math.PI * 1.16 * i / 22, 0.5)).map(([x, y]) => [x, y - 0.22])], J, r, true)] }) },

  // Anger mark: four bent brackets. White with black outline; tinted red in Unity.
  Anger: { size: 128, outline: 0.07, draw: r => ({ ink: PAPER, fills: [0, 1, 2, 3].map(k => {
    const a = TAU / 8 + k * TAU / 4, c = polar(a, 0.58), t = [-Math.sin(a), Math.cos(a)];
    const p0 = [c[0] + t[0] * 0.34, c[1] + t[1] * 0.34], p2 = [c[0] - t[0] * 0.34, c[1] - t[1] * 0.34];
    return stroke(boil([p0, [c[0] * 0.5, c[1] * 0.5], p2], J, r), spindle(0.2, 0.3));
  }) }) },

  // Angry ink tangle.
  Scribble: { size: 128, outline: 0.035, draw: r => {
    const pts = [];
    for (let i = 0; i <= 90; i++) {
      const t = i / 90, a = t * TAU * 5;
      pts.push([Math.cos(a) * 0.32 + (t - 0.5) * 1.1, Math.sin(a) * 0.36 + Math.sin(t * 7) * 0.12]);
    }
    return { ink: INK, fills: [], lines: [{ pts: boil(pts, J * 1.4, r), w: 0.06 }] };
  } },

  // "?!" brushed in ink.
  Huh: { size: 128, outline: 0.04, draw: r => ({ ink: INK, fills: [
    stroke(boil([[-0.6, 0.45], [-0.5, 0.75], [-0.25, 0.8], [-0.08, 0.6], [-0.15, 0.35], [-0.32, 0.18], [-0.32, -0.25]], J, r), t => 0.17 * (1 - 0.5 * t)),
    stroke(boil([[-0.32, -0.5], [-0.32, -0.72]], J, r), spindle(0.2, 0.3)),
    stroke(boil([[0.42, 0.85], [0.32, -0.3]], J, r), t => 0.24 * (1 - 0.8 * t)),
    stroke(boil([[0.3, -0.52], [0.3, -0.74]], J, r), spindle(0.2, 0.3)),
  ] }) },

  // Brush X.
  Cross: { size: 128, outline: 0.04, draw: r => ({ ink: INK, fills: [
    stroke(boil([[-0.75, 0.7], [0.72, -0.72]], J, r), taper(0.26, 0.1, 1)),
    stroke(boil([[0.72, 0.75], [-0.7, -0.7]], J, r), taper(0.26, 0.1, 1)),
  ] }) },

  // Concentration lines (shuuchuu-sen): many thin wedges from outside the box toward an empty
  // centre. Used screen-sized, centred on the drop spot.
  Focus: { size: 512, outline: 0.006, draw: r => {
    const fills = [];
    const n = 110;
    for (let k = 0; k < n; k++) {
      const a = k * TAU / n + (r() - 0.5) * 0.05, w = 0.006 + r() * 0.018;
      const r0 = 0.42 + r() * 0.3;
      fills.push([polar(a - w, 1.5), polar(a + w, 1.5), polar(a, r0)]);
    }
    return { ink: INK, fills };
  } },

  // Impact spikes: zigzag lightning bolts radiating from an empty centre (ref 1).
  Zap: { size: 512, outline: 0.012, draw: r => {
    const fills = [];
    const n = 7;
    for (let k = 0; k < n; k++) {
      const a = k * TAU / n + (r() - 0.5) * 0.4;
      const r0 = 0.3 + r() * 0.12, r1 = 0.86 + r() * 0.12;
      fills.push(bolt(r, a, r0, r1, 0.75 + r() * 0.3));
      if (r() < 0.5) fills.push(stroke(boil([polar(a + 0.28, r0 + 0.12), polar(a + 0.28, r0 + 0.35)], J * 0.4, r), spindle(0.035)));
    }
    return { ink: INK, fills };
  } },

  // Explosion word bubble: spiky irregular white burst, black outline, ink ticks around (ref 2).
  Burst: { size: 256, outline: 0.03, draw: r => {
    const pts = [];
    const n = 16;
    for (let k = 0; k < n * 2; k++) {
      const a = k * TAU / (n * 2) + (r() - 0.5) * 0.08;
      const rad = k % 2 ? 0.6 + r() * 0.06 : 0.78 + r() * 0.2;
      pts.push([Math.cos(a) * rad, Math.sin(a) * rad * 0.62]);
    }
    return { ink: PAPER, fills: [boil(pts, J * 0.4, r, true)] };
  } },

  // Tapered speed line (drag trail, thumb streak): thick head, needle tail. Stretched by Unity.
  Dash: { size: 128, outline: 0.04, draw: r => ({ ink: INK,
    fills: [stroke(boil(Array.from({ length: 6 }, (_, i) => [-0.92 + i * 0.37, (r() - 0.5) * 0.05]), J * 0.4, r), t => 0.22 * Math.pow(t, 0.8) * Math.min(1, (1 - t) / 0.1))] }) },

  // Speed streaks: a block of parallel tapered lines (behind onomatopoeia, fast drags) (ref 2).
  Speed: { size: 256, outline: 0.012, draw: r => {
    const fills = [];
    for (let k = 0; k < 16; k++) {
      const y = -0.62 + k * 0.083 + (r() - 0.5) * 0.04;
      const x1 = 0.95 - r() * 0.25, x0 = -0.95 + r() * 0.7;
      fills.push(stroke([[x0, y], [x1, y + (r() - 0.5) * 0.02]], t => (0.012 + r() * 0.0) + 0.035 * Math.pow(t, 1.5)));
    }
    return { ink: INK, fills };
  } },

  // Impact flash: big white 4-point star with crack lines (ref 3). Paper.
  Flash: { size: 512, outline: 0.018, draw: r => {
    const star = Array.from({ length: 8 }, (_, k) => polar(TAU / 8 + k * TAU / 8 + (r() - 0.5) * 0.1, k % 2 ? 0.11 : 0.55 + r() * 0.4));
    const fills = [boil(star, J * 0.3, r, true)];
    const lines = [];
    for (let k = 0; k < 7; k++) {
      let a = r() * TAU, rad = 0.25; const pts = [polar(a, rad)];
      while (rad < 0.95) { rad += 0.12 + r() * 0.12; a += (r() - 0.5) * 0.5; pts.push(polar(a, rad)); }
      lines.push({ pts, w: 0.012 });
    }
    return { ink: PAPER, fills, lines };
  } },

  // Converging brush strokes with arrow heads (ref 4): thick ink sweeps pointing at the centre.
  Brush: { size: 512, outline: 0.008, draw: r => {
    const fills = [];
    for (let k = 0; k < 9; k++) {
      const a = k * TAU / 9 + (r() - 0.5) * 0.35;
      const r0 = 0.45 + r() * 0.12, r1 = 1.35 + r() * 0.2, bend = (r() - 0.5) * 0.25;
      const mid = polar(a + bend, (r0 + r1) / 2);
      const line = boil([polar(a, r1), mid, polar(a, r0)], J * 0.5, r);
      fills.push(stroke(line, t => 0.03 + 0.16 * Math.sin(Math.PI * Math.min(1, t * 1.1)) * (1 - t * 0.55)));
      // arrow head at the inner end
      const tip = polar(a, r0 - 0.08), back = polar(a, r0 + 0.1), n = [-Math.sin(a) * 0.08, Math.cos(a) * 0.08];
      fills.push([tip, [back[0] + n[0], back[1] + n[1]], [back[0] - n[0], back[1] - n[1]]]);
    }
    return { ink: INK, fills };
  } },
};

// ---------------------------------------------------------------- halftone background tile

function halftone(size = 64) {
  const buf = Buffer.alloc(size * size * 4);
  const cell = size / 4;
  for (let j = 0; j < size; j++) for (let i = 0; i < size; i++) {
    const cx = (Math.floor(i / cell) + 0.5) * cell, cy = (Math.floor(j / cell) + 0.5) * cell;
    const ox = ((Math.floor(j / cell) % 2) * cell) / 2;
    const dx = ((i - cx - ox) % cell + cell * 1.5) % cell - cell / 2, dy = j - cy;
    const a = clamp01(0.5 - (Math.hypot(dx, dy) - cell * 0.22));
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
  // Drop frames of shapes that no longer exist (e.g. the old Fireworks).
  for (const f of fs.readdirSync(dir)) {
    const m = /^([A-Za-z]+)_\d\.png(\.meta)?$/.exec(f);
    if (m && !SHAPES[m[1]]) { fs.unlinkSync(path.join(dir, f)); console.log("removed", f); }
  }
  for (const name of Object.keys(SHAPES)) {
    frames(name).forEach((img, f) => fs.writeFileSync(path.join(dir, `${name}_${f}.png`), png(img)));
    console.log(name);
  }
  fs.writeFileSync(path.join(dir, "Halftone.png"), png(halftone()));
  console.log("Halftone");
} else if (mode === "preview") {
  // Contact sheet: one row per shape, 3 frames; left half on paper white, right half on a dark feed.
  const cell = 160, names = Object.keys(SHAPES);
  const w = cell * FRAMES * 2, h = cell * names.length;
  const buf = Buffer.alloc(w * h * 4);
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
    const o = (y * w + x) * 4, dark = x >= cell * FRAMES;
    const c = dark ? [40, 44, 52] : [22, 161, 231];
    buf[o] = c[0]; buf[o + 1] = c[1]; buf[o + 2] = c[2]; buf[o + 3] = 255;
  }
  names.forEach((name, row) => frames(name).forEach((img, f) => {
    const step = img.w / cell;
    for (const half of [0, 1]) for (let j = 0; j < cell; j++) for (let i = 0; i < cell; i++) {
      const s = (Math.floor(j * step) * img.w + Math.floor(i * step)) * 4, a = img.buf[s + 3] / 255;
      const o = ((row * cell + j) * w + (half * FRAMES + f) * cell + i) * 4;
      for (let c = 0; c < 3; c++) buf[o + c] = Math.round(buf[o + c] * (1 - a) + img.buf[s + c] * a);
    }
  }));
  fs.writeFileSync(out || "linefx-preview.png", png({ w, h, buf }));
  console.log("preview ->", out || "linefx-preview.png");
} else {
  console.log("usage: node Tools/ArtGen/linefx.mjs assets | preview <file.png>");
}
