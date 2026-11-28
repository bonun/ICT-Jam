// Art generator for the phone + hand cut-outs (halftone collage style).
//
//   node Tools/ArtGen/hands.mjs assets            -> writes Assets/Art/Hands/*.png
//   node Tools/ArtGen/hands.mjs preview out.png   -> composite preview (rest + touch poses)
//
// Everything is drawn for the LEFT phone / LEFT hand in canvas units, with the phone centre at
// (0, 0). Unity mirrors the rig for the right hand. Keep the BOX and pose numbers below in sync
// with PhoneSceneBuilder.cs (HandArt class) and ThumbSwipe defaults.

import fs from "node:fs";
import path from "node:path";
import zlib from "node:zlib";

// ---------------------------------------------------------------- shared numbers

export const PX = 2;                                   // pixels per canvas unit in the PNGs
export const CANVAS = { w: 2133, h: 1200 };            // CanvasScaler reference: 1200 tall = phones shown at 90% on 1080p, with margin
export const PHONE_X = 420;                            // phone centres at x = -420 / +420
export const SCREEN = { w: 508, h: 1032, r: 44 };      // glass (matches FeedLayout.ScreenSize)
export const PHONE = { w: SCREEN.w + 24, h: SCREEN.h + 28, r: 60 };   // outer body: 12 / 14 bezel

// Hands are modelled in "hand space" (first drawn around a 464 x 856 phone) and placed on the
// canvas with: canvas = hand * HAND.s + (0, HAND.ty). Change these to resize / move the hands.
export const HAND = { s: 1.15, ty: 140 };
const toCanvas = ([x, y]) => [x * HAND.s, y * HAND.s + HAND.ty];
const toHand = (x, y) => [x / HAND.s, (y - HAND.ty) / HAND.s];
const boxToCanvas = b => ({ x: b.x * HAND.s, y: b.y * HAND.s + HAND.ty, w: b.w * HAND.s, h: b.h * HAND.s });
const boxScale = b => ({ x: b.x * HAND.s, y: b.y * HAND.s, w: b.w * HAND.s, h: b.h * HAND.s });

export const BOX = {
  handBack: boxToCanvas({ x: -580, y: -720, w: 920, h: 640 }),   // HandBack.png, canvas space
  thumb: boxScale({ x: -90, y: -110, w: 190, h: 460 }),          // thumb-local (base joint at 0,0)
  frame: { x: -(PHONE.w / 2 + 14), y: -(PHONE.h / 2 + 14), w: PHONE.w + 28, h: PHONE.h + 28 },
};
export const THUMB_PIVOT = toCanvas([-284, -446]);     // base joint, in phone space
export const THUMB_LENGTH = 300 * HAND.s;              // base joint to tip (ThumbSwipe.tipDistance)
export const POSE = { rest: -4, touch: -50, up: -22, down: -75 };

const INK = [16, 16, 18];
const PAPER = [250, 250, 247];
const WHITE = [255, 255, 255];
const OUTLINE = 7;                                     // white sticker edge, canvas units
const CELL = 6;                                        // halftone cell, canvas units
// "shadow" = solid black silhouette (current look); "halftone" = dotted collage shading.
const STYLE = process.env.HAND_STYLE || "shadow";

// ---------------------------------------------------------------- SDF helpers

const clamp = (v, a, b) => Math.max(a, Math.min(b, v));
const smoothstep = (a, b, v) => { const t = clamp((v - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); };
const len = (x, y) => Math.hypot(x, y);
function capsule(px, py, ax, ay, bx, by, ra, rb) {
  const abx = bx - ax, aby = by - ay;
  const t = clamp(((px - ax) * abx + (py - ay) * aby) / (abx * abx + aby * aby), 0, 1);
  return len(px - ax - abx * t, py - ay - aby * t) - (ra + (rb - ra) * t);
}
function smin(a, b, k) { const h = clamp(0.5 + 0.5 * (b - a) / k, 0, 1); return b + (a - b) * h - k * h * (1 - h); }
function roundBox(px, py, cx, cy, hw, hh, r) {
  const qx = Math.abs(px - cx) - hw + r, qy = Math.abs(py - cy) - hh + r;
  return len(Math.max(qx, 0), Math.max(qy, 0)) + Math.min(Math.max(qx, qy), 0) - r;
}
function ellipse(px, py, cx, cy, ux, uy, ra, rb) {     // ellipse with major axis along (ux, uy)
  const dx = px - cx, dy = py - cy;
  const a = dx * ux + dy * uy, b = -dx * uy + dy * ux;
  return (len(a / ra, b / rb) - 1) * Math.min(ra, rb);
}

// Halftone dot coverage (45-degree screen). s = darkness 0..1.
function halftone(x, y, s) {
  if (s <= 0.02) return 0;
  const u = (x + y) * Math.SQRT1_2 / CELL, v = (y - x) * Math.SQRT1_2 / CELL;
  const fu = u - Math.floor(u) - 0.5, fv = v - Math.floor(v) - 0.5;
  const d = len(fu, fv) * CELL;
  const r = CELL * 0.5 * 1.25 * Math.sqrt(clamp(s, 0, 1));
  return clamp(0.5 + (r - d) * PX, 0, 1);
}

const mix = (a, b, t) => [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t];

// Turns a signed distance + shade into RGBA: halftone fill, white sticker edge, AA silhouette.
function cutout(x, y, d, shade, outlineFade = 1) {
  const fill = clamp(0.5 - d * PX, 0, 1);                       // inside the silhouette
  const edge = clamp(0.5 - (d - OUTLINE) * PX, 0, 1) * outlineFade;
  if (fill <= 0 && edge <= 0) return null;
  const body = STYLE === "shadow" ? INK : mix(PAPER, INK, halftone(x, y, shade));
  // fill composited over the white edge (no white bleeds into AA pixels where there is no edge)
  const a = fill + edge * (1 - fill);
  const rgb = mix(WHITE, body, fill / a);
  return [rgb[0], rgb[1], rgb[2], a];
}

// ---------------------------------------------------------------- hand behind the phone

const ARM_CUT = [-392, -548];
const WRIST = [-235, -430];
const ARM_DIR = (() => { const dx = WRIST[0] - ARM_CUT[0], dy = WRIST[1] - ARM_CUT[1], l = len(dx, dy); return [dx / l, dy / l]; })();
const FINGERS = [ // y at base, tip x, radius
  [-150, 300, 32], [-224, 296, 33], [-294, 286, 31], [-356, 262, 27],
];

function handBackSDF(x, y) {
  [x, y] = toHand(x, y);
  // forearm, flat-cut at ARM_CUT
  let arm = capsule(x, y, ARM_CUT[0], ARM_CUT[1], WRIST[0], WRIST[1], 104, 94);
  const along = (x - ARM_CUT[0]) * ARM_DIR[0] + (y - ARM_CUT[1]) * ARM_DIR[1];
  arm = Math.max(arm, -along);
  let d = smin(arm, capsule(x, y, WRIST[0], WRIST[1], -60, -330, 128, 120), 50);
  // Fingers are separate sprites (Finger0..3) so they can animate; see fingerSDF.
  // sleeve opening: the arm's cut end seen at an angle
  const hole = ellipse(x, y, ARM_CUT[0], ARM_CUT[1], -ARM_DIR[1], ARM_DIR[0], 104, 36);
  return { d: Math.min(d, hole) * HAND.s, hole: hole * HAND.s };   // back to canvas units
}

function handBackPixel(x, y) {
  const { d, hole } = handBackSDF(x, y);
  if (hole <= 0) {                                    // black sleeve opening with a white rim
    const rim = clamp(0.5 - (hole + 5) * PX, 0, 1);
    const inner = mix(WHITE, INK, rim);
    return [inner[0], inner[1], inner[2], 1];
  }
  let s = 0.14 + 0.58 * (1 - smoothstep(0, 34, -d));   // round forms: darker toward the edges
  s += 0.18 * (1 - smoothstep(-700, -150, y));        // light from above
  const along = (x - WRIST[0]) * ARM_DIR[0] + (y - WRIST[1]) * ARM_DIR[1];
  if (Math.abs(along + 26) < 3.5 && d < -12) s = 0.95; // wrist crease
  return cutout(x, y, d, s);
}

// ---------------------------------------------------------------- fingers (behind the phone)

// Finger i: from its base joint (behind the phone) out past the phone's right edge.
const fingerBase = i => [60, FINGERS[i][0] + 6];
const fingerTip = i => [FINGERS[i][1], FINGERS[i][0] - 6];
function fingerBox(i) {
  const [fy, tx, r] = FINGERS[i], pad = r + OUTLINE + 12;
  const x0 = 60 - pad, x1 = tx + pad, y0 = fy - 6 - pad, y1 = fy + 6 + pad;
  return { x: x0, y: y0, w: x1 - x0, h: y1 - y0 };
}
function fingerPixel(i) {
  const [, , r] = FINGERS[i], [bx, by] = fingerBase(i), [tx, ty] = fingerTip(i);
  return (x, y) => {
    const [hx, hy] = toHand(x, y);
    const d = capsule(hx, hy, bx, by, tx, ty, r + 3, r) * HAND.s;
    let s = 0.14 + 0.58 * (1 - smoothstep(0, 24, -d));
    s += 0.15 * smoothstep(232, tx, hx);                // fingertip pad shading
    return cutout(x, y, d, s);
  };
}

// ---------------------------------------------------------------- thumb (in front)

// Thumb-local: base joint (CMC) at the origin, pointing up; it bends toward +x (the screen).
function thumbSDF(x, y) {
  let d = capsule(x, y, -4, -20, 10, 110, 50, 42);     // metacarpal + thenar pad
  d = smin(d, capsule(x, y, 10, 110, 17, 212, 42, 37), 14);
  d = smin(d, capsule(x, y, 17, 212, 13, 290, 37, 31), 10);
  return d;
}
const NAIL = [21, 266, 13, 22, 11];

function thumbPixel(cx, cy) {
  const x = cx / HAND.s, y = cy / HAND.s;              // thumb-local hand space
  const d = thumbSDF(x, y) * HAND.s;
  // the base melts into the hand behind: no outline there
  const fade = STYLE === "shadow" ? smoothstep(120, 150, y) : smoothstep(30, 90, y);
  let s = 0.12 + 0.58 * (1 - smoothstep(0, 28, -d));
  s += 0.12 * smoothstep(-20, 40, -x);                  // shadow side (away from the screen)
  const crease = (cy, w) => Math.abs(y - cy - 0.006 * (x - 12) ** 2) < 3 && Math.abs(x - 12) < w && d < -8;
  if (crease(112, 34) || crease(214, 30)) s = 0.95;      // knuckle lines
  const nail = roundBox(x, y, NAIL[0], NAIL[1], NAIL[2], NAIL[3], NAIL[4]);
  if (nail < 0) s = nail > -3 ? 0.95 : 0.06;              // light nail, dark rim
  return cutout(cx, cy, d, s, fade);
}

// ---------------------------------------------------------------- phone frame (overlay)

function framePixel(x, y) {
  let outer = roundBox(x, y, 0, 0, PHONE.w / 2, PHONE.h / 2, PHONE.r);
  // side buttons
  outer = Math.min(outer, roundBox(x, y, -PHONE.w / 2 - 2, 300, 5, 40, 4));
  outer = Math.min(outer, roundBox(x, y, -PHONE.w / 2 - 2, 196, 5, 40, 4));
  outer = Math.min(outer, roundBox(x, y, PHONE.w / 2 + 2, 250, 5, 62, 4));
  const hole = roundBox(x, y, 0, 0, SCREEN.w / 2, SCREEN.h / 2, SCREEN.r);
  const island = roundBox(x, y, 0, SCREEN.h / 2 - 24, 52, 14, 14);

  const inFrame = clamp(0.5 - outer * PX, 0, 1);
  const edge = clamp(0.5 - (outer - OUTLINE) * PX, 0, 1);
  if (inFrame <= 0 && edge <= 0) return null;
  // transparent glass, except the camera island
  const glass = clamp(0.5 - hole * PX, 0, 1) * (1 - clamp(0.5 - island * PX, 0, 1));
  const body = Math.max(inFrame * (1 - glass), 0);
  const a = Math.max(body, edge * (1 - glass));
  if (a <= 0) return null;
  const rgb = mix(WHITE, INK, body / a);
  return [rgb[0], rgb[1], rgb[2], a];
}

// ---------------------------------------------------------------- rendering

function render(box, pixel) {
  const w = Math.round(box.w * PX), h = Math.round(box.h * PX);
  const buf = Buffer.alloc(w * h * 4);
  for (let j = 0; j < h; j++) {
    const y = box.y + box.h - (j + 0.5) / PX;          // PNG rows go top-down
    for (let i = 0; i < w; i++) {
      const x = box.x + (i + 0.5) / PX;
      const c = pixel(x, y);
      if (!c) continue;
      const o = (j * w + i) * 4;
      buf[o] = c[0]; buf[o + 1] = c[1]; buf[o + 2] = c[2]; buf[o + 3] = Math.round(c[3] * 255);
    }
  }
  return { w, h, buf };
}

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

// ---------------------------------------------------------------- preview

const BG = [22, 161, 231];
const FINGER_PIXELS = FINGERS.map((_, i) => fingerPixel(i));
function over(dst, c) { if (!c) return dst; const a = c[3]; return mix(dst, c, a); }

function previewPanel(angleDeg, x0, x1, y0, y1, scale) {
  const a = angleDeg * Math.PI / 180, ca = Math.cos(-a), sa = Math.sin(-a);
  const w = Math.round((x1 - x0) * scale), h = Math.round((y1 - y0) * scale);
  const out = [];
  for (let j = 0; j < h; j++) {
    const row = [];
    const y = y1 - (j + 0.5) / scale;
    for (let i = 0; i < w; i++) {
      const x = x0 + (i + 0.5) / scale;
      let c = BG;
      c = over(c, handBackPixel(x, y));
      for (let f = 0; f < FINGERS.length; f++) c = over(c, FINGER_PIXELS[f](x, y));
      if (Math.abs(x) < SCREEN.w / 2 && Math.abs(y) < SCREEN.h / 2) c = y < -SCREEN.h / 2 + 120 ? [205, 205, 205] : [155, 155, 155];
      c = over(c, framePixel(x, y));
      const dx = x - THUMB_PIVOT[0], dy = y - THUMB_PIVOT[1];
      c = over(c, thumbPixel(dx * ca - dy * sa, dx * sa + dy * ca));
      row.push(c);
    }
    out.push(row);
  }
  return out;
}

function preview(file) {
  // Left half of the canvas, in phone space (left phone centre at x = -PHONE_X).
  const x0 = -CANVAS.w / 2 + PHONE_X, x1 = PHONE_X, y0 = -CANVAS.h / 2, y1 = CANVAS.h / 2;
  const scale = 0.5, panels = [POSE.rest, POSE.touch, POSE.up, POSE.down].map(p => previewPanel(p, x0, x1, y0, y1, scale));
  const ph = panels[0].length, pw = panels[0][0].length, gap = 8;
  const w = pw * panels.length + gap * (panels.length - 1);
  const buf = Buffer.alloc(w * ph * 4, 255);
  panels.forEach((p, k) => p.forEach((row, j) => row.forEach((c, i) => {
    const o = (j * w + k * (pw + gap) + i) * 4;
    buf[o] = c[0]; buf[o + 1] = c[1]; buf[o + 2] = c[2]; buf[o + 3] = 255;
  })));
  fs.writeFileSync(file, png({ w, h: ph, buf }));
  console.log("preview ->", file, `${w}x${ph}`);
}

// ---------------------------------------------------------------- main

const [mode, out] = process.argv.slice(2);
if (mode === "assets") {
  const dir = path.join(process.cwd(), "Assets", "Art", "Hands");
  fs.mkdirSync(dir, { recursive: true });
  const sprites = [["HandBack", BOX.handBack, handBackPixel], ["Thumb", BOX.thumb, thumbPixel], ["PhoneFrame", BOX.frame, framePixel]];
  FINGERS.forEach((_, i) => sprites.push([`Finger${i}`, boxToCanvas(fingerBox(i)), fingerPixel(i)]));
  for (const [name, box, fn] of sprites) {
    const img = render(box, fn);
    fs.writeFileSync(path.join(dir, name + ".png"), png(img));
    console.log(name, `${img.w}x${img.h}`);
  }
  // Layout read by PhoneSceneBuilder: where each sprite sits, in canvas units around the left phone.
  const layout = {
    handBack: BOX.handBack, thumb: BOX.thumb, frame: BOX.frame,
    thumbPivot: { x: THUMB_PIVOT[0], y: THUMB_PIVOT[1] }, thumbLength: THUMB_LENGTH,
    phone: { x: 0, y: 0, w: PHONE.w, h: PHONE.h }, screen: { x: 0, y: 0, w: SCREEN.w, h: SCREEN.h },
    canvas: { x: 0, y: 0, w: CANVAS.w, h: CANVAS.h }, phoneX: PHONE_X,
    fingers: FINGERS.map((_, i) => { const p = toCanvas(fingerBase(i)); return { box: boxToCanvas(fingerBox(i)), pivot: { x: p[0], y: p[1] } }; }),
  };
  fs.writeFileSync(path.join(dir, "layout.json"), JSON.stringify(layout, null, 2));
  console.log("layout.json");
} else if (mode === "full") {
  // Whole canvas, both phones at rest (right phone = mirrored left), as seen in the Game view.
  const scale = 0.45, w = Math.round(CANVAS.w * scale), h = Math.round(CANVAS.h * scale);
  const a = POSE.rest * Math.PI / 180, ca = Math.cos(-a), sa = Math.sin(-a);
  const buf = Buffer.alloc(w * h * 4);
  for (let j = 0; j < h; j++) for (let i = 0; i < w; i++) {
    const cx = -CANVAS.w / 2 + (i + 0.5) / scale, cy = CANVAS.h / 2 - (j + 0.5) / scale;
    const x = cx < 0 ? cx + PHONE_X : -(cx - PHONE_X), y = cy;
    let c = over(BG, handBackPixel(x, y));
    for (let f = 0; f < FINGERS.length; f++) c = over(c, FINGER_PIXELS[f](x, y));
    if (Math.abs(x) < SCREEN.w / 2 && Math.abs(y) < SCREEN.h / 2) c = cx < 0 ? [140, 200, 240] : [228, 150, 175];
    c = over(c, framePixel(x, y));
    const dx = x - THUMB_PIVOT[0], dy = y - THUMB_PIVOT[1];
    c = over(c, thumbPixel(dx * ca - dy * sa, dx * sa + dy * ca));
    const o = (j * w + i) * 4; buf[o] = c[0]; buf[o + 1] = c[1]; buf[o + 2] = c[2]; buf[o + 3] = 255;
  }
  fs.writeFileSync(out || "full-preview.png", png({ w, h, buf }));
  console.log("full preview ->", out, `${w}x${h}`);
} else if (mode === "preview") {
  preview(out || "hands-preview.png");
} else {
  console.log("usage: node Tools/ArtGen/hands.mjs assets | preview <file.png>");
}
