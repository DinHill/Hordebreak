// The HUD's frames for UI Toolkit 9-slicing, its bar fills, the off-screen chest arrow and the title logo.
// A 9-sliced image keeps its corners and stretches the rest, so every frame here keeps a fixed-width border (ink, a
// trim, a bevel) inside its slice, and is uniform along each edge and flat in the middle. Slice widths (px, all four
// sides): Frame_Panel 8, Frame_Card / Frame_CardHover 8, Frame_Slot 4, Frame_Button / Frame_ButtonHover 6,
// Bar_Frame 3 (its fill sits 2 px in). Bar fills are uniform along x: stretch them as they are.
// frames() returns [[name, Img]].

import { Img } from "./img.mjs";
import { INK, GOLD, CUE_KEEPER } from "./palette.mjs";

/**
 * A framed box: rings of colour from the outside in, then a flat body. `rings[i]` is { light, dark } (top-left vs
 * bottom-right) or one colour. The outer ring's corner pixels are left clear, so the box reads rounded.
 */
function box(w, h, rings, body, { bands = [] } = {}) {
  const img = new Img(w, h);
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
    const e = Math.min(x, y, w - 1 - x, h - 1 - y);
    if (e === 0 && (x === 0 || x === w - 1) && (y === 0 || y === h - 1)) continue; // rounded corner
    if (e < rings.length) {
      const r = rings[e];
      if (typeof r === "string") { img.px(x, y, r); continue; }
      // Bottom and right edges take the dark side; the top and left the light; the corners split on the diagonal.
      const dark = (y === h - 1 - e && x >= e + 1) || (x === w - 1 - e && y >= e + 1);
      img.px(x, y, dark ? r.dark : r.light);
      continue;
    }
    const band = bands.find((b) => y >= b.from && y <= b.to);
    img.px(x, y, band ? band.color : body);
  }
  return img;
}

/** A small gold stud (2 x 2) or corner bracket in each corner, `inset` px in. */
function corners(img, inset, draw) {
  const { w, h } = img;
  for (const [sx, sy] of [[1, 1], [-1, 1], [1, -1], [-1, -1]]) {
    const ox = sx > 0 ? inset : w - 1 - inset, oy = sy > 0 ? inset : h - 1 - inset;
    draw((dx, dy, c) => img.px(ox + dx * sx, oy + dy * sy, c), sx, sy);
  }
  return img;
}
const stud = (put) => { put(0, 0, GOLD[1]); put(1, 0, GOLD[2]); put(0, 1, GOLD[2]); put(1, 1, GOLD[3]); put(2, 2, "#0a0a10"); };
const bracket = (bright) => (put) => {
  const a = bright ? GOLD[0] : GOLD[2], b = bright ? GOLD[1] : GOLD[3];
  put(0, 0, a); put(1, 0, b); put(2, 0, b); put(0, 1, b); put(0, 2, b);
};

const TRIM = { light: GOLD[2], dark: GOLD[4] };
const TRIM_HOT = { light: GOLD[0], dark: GOLD[1] };

function panel() {
  const img = box(24, 24, [INK, TRIM, "#0a0a10", { light: "#262a3a", dark: "#0e0f17" }], "#161824");
  return corners(img, 4, stud);
}

function card(hover) {
  const img = box(24, 32, [INK, hover ? TRIM_HOT : TRIM, hover ? "#6a4a1a" : "#0c0812", { light: hover ? "#54406a" : "#3e3050", dark: "#1a1424" }], hover ? "#32263f" : "#2a2036");
  return corners(img, 4, bracket(hover));
}

function slot() {
  return box(18, 18, [INK, { light: "#33374b", dark: "#676e84" }, { light: "#06070b", dark: "#141722" }], "#10121a");
}

function button(hover) {
  return box(24, 16, [INK, hover ? TRIM_HOT : TRIM], hover ? "#3e3456" : "#2e2840", {
    bands: [
      { from: 2, to: 3, color: hover ? "#6a5a84" : "#4a3e5e" },
      { from: 12, to: 13, color: hover ? "#2a2240" : "#1e1a2a" },
    ],
  });
}

function barFrame() {
  return box(24, 8, [INK, { light: "#8b92a7", dark: "#4b5166" }], "#0a0a12");
}

/** A bar fill, 8 x 4: a highlight row, two body rows, a shadow row. */
function fill(rows) {
  const img = new Img(8, 4);
  rows.forEach((c, y) => img.rect(0, y, 8, 1, c));
  return img;
}

/** The keeper arrow's ramp, light to dark: the keeper ring's violet. */
const KEEPER_ARROW = [CUE_KEEPER.rim[0], CUE_KEEPER.rim[1], CUE_KEEPER.rim[2], CUE_KEEPER.spent[0]];

/**
 * A dart-shaped arrow pointing right, lit from above, ink outline: marks a chest (gold) or a calling keeper (violet)
 * off the screen's edge. `ramp` runs light to dark: spine, upper face, middle row, lower face.
 */
function arrowEdge(ramp = GOLD) {
  const img = new Img(12, 12), tip = [10, 5.5], top = [1.5, 1], bot = [1.5, 10], notch = [4.5, 5.5];
  const side = (p, a, b) => (b[0] - a[0]) * (p[1] - a[1]) - (b[1] - a[1]) * (p[0] - a[0]);
  const inTri = (p, a, b, c) => { const s1 = side(p, a, b), s2 = side(p, b, c), s3 = side(p, c, a); return (s1 >= 0 && s2 >= 0 && s3 >= 0) || (s1 <= 0 && s2 <= 0 && s3 <= 0); };
  for (let y = 0; y < 12; y++) for (let x = 0; x < 12; x++) {
    const p = [x, y];
    if (!(inTri(p, top, tip, notch) || inTri(p, notch, tip, bot))) continue;
    img.px(x, y, y < 5 ? ramp[1] : y === 5 ? ramp[2] : ramp[3]);
  }
  for (let x = 2; x <= 9; x++) if (img.alpha(x, 5)) img.px(x, 5, ramp[0]); // a bright spine
  img.px(2, 2, ramp[0]);
  img.outline(INK);
  return img;
}

// ---- the title: HORDEBREAK in chunky gothic letters, each a 7 x 11 grid of 2 x 2 cells.
// Cells: # full, . empty, 1-4 a chamfered cell missing its top-left, top-right, bottom-left or bottom-right pixel,
// ^ a full cell with a spike rising off its right pixel (the pointed tops of blackletter stems), v a full cell with a
// spur dropping off its left pixel (their slanted feet).
const GLYPHS = {
  H: ["1^...1^", "##...##", "##...##", "##...##", "##...##", "#######", "##...##", "##...##", "##...##", "##...##", "v4...v4"],
  O: [".1###2.", "1#...#2", "##...##", "##...##", "##...##", "##...##", "##...##", "##...##", "##...##", "3#...#4", ".3###4."],
  R: ["1^###2.", "##...#2", "##...##", "##...#4", "#####4.", "##3#2..", "##.3#2.", "##..3#2", "##...##", "##...##", "v4...v4"],
  D: ["1^###2.", "##...#2", "##...##", "##...##", "##...##", "##...##", "##...##", "##...##", "##...##", "##...#4", "v####4."],
  E: ["1^####^", "##....#", "##.....", "##.....", "##.....", "#####..", "##.....", "##.....", "##.....", "##....#", "v#####4"],
  B: ["1^###2.", "##...#2", "##...##", "##...#4", "#####4.", "#####2.", "##...#2", "##...##", "##...##", "##...#4", "v####4."],
  A: ["..1^2..", ".1#.#2.", "1#...#2", "##...##", "##...##", "#######", "##...##", "##...##", "##...##", "##...##", "v4...v4"],
  K: ["1^...1^", "##..1#4", "##.1#4.", "##1#4..", "####...", "##3#2..", "##.3#2.", "##..3#2", "##...##", "##...##", "v4...v4"],
};
const CELL_GAP = { 1: [0, 0], 2: [1, 0], 3: [0, 1], 4: [1, 1] };

function titleLogo(word = "HORDEBREAK") {
  const cw = 14, ch = 22, gap = 2, W = word.length * cw + (word.length - 1) * gap;
  const w = W + 6, h = 32, ox = 2, oy = 3;
  const mask = new Uint8Array(w * h);
  [...word].forEach((ch_, i) => {
    GLYPHS[ch_].forEach((row, gy) => [...row].forEach((c, gx) => {
      if (c === ".") return;
      for (let py = 0; py < 2; py++) for (let px = 0; px < 2; px++) {
        const miss = CELL_GAP[c];
        if (miss && miss[0] === px && miss[1] === py) continue;
        mask[(oy + gy * 2 + py) * w + ox + i * (cw + gap) + gx * 2 + px] = 1;
      }
      const at = (px, py) => (mask[(oy + gy * 2 + py) * w + ox + i * (cw + gap) + gx * 2 + px] = 1);
      if (c === "^") at(1, -1);
      if (c === "v") at(0, 2);
    }));
  });
  const on = (x, y) => x >= 0 && y >= 0 && x < w && y < h && mask[y * w + x] === 1;
  const img = new Img(w, h);
  // The crimson-ink shadow, two pixels down and right, darker where it is deepest.
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
    if (on(x - 2, y - 2) || on(x - 1, y - 1)) img.px(x, y, on(x - 1, y - 1) ? "#7a1424" : "#4a0a16");
  }
  // The letters: bone white, cooling to old bone toward the foot; moonlight on the upper and left edges.
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
    if (!on(x, y)) continue;
    const t = (y - oy) / ch, edgeTop = !on(x, y - 1), edgeLeft = !on(x - 1, y);
    let c = t < 0.55 ? "#f2ead8" : t < 0.78 ? ((x + y) % 2 ? "#f2ead8" : "#c9bfa6") : "#c9bfa6";
    if (!on(x, y + 1) || !on(x + 1, y)) c = "#958a74";
    if (edgeLeft) c = "#e4f6f4";
    if (edgeTop) c = "#e8fffa";
    img.px(x, y, c);
  }
  img.outline(INK);
  return img;
}

/** The 9-slice widths the frames are drawn for (px, all four sides). */
export const SLICES = { Frame_Panel: 8, Frame_Card: 8, Frame_CardHover: 8, Frame_Slot: 4, Frame_Button: 6, Frame_ButtonHover: 6, Bar_Frame: 3 };

/** Stretches an image to w x h the way UI Toolkit's 9-slice does (corners kept, edges and middle stretched). */
export function nineSlice(src, s, w, h) {
  const out = new Img(w, h);
  const map = (v, n, size) => (v < s ? v : v >= size - s ? n - (size - v) : s + Math.floor(((v - s) * (n - 2 * s)) / (size - 2 * s)));
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
    const sx = map(x, src.w, w), sy = map(y, src.h, h), i = (sy * src.w + sx) * 4, o = (y * w + x) * 4;
    for (let c = 0; c < 4; c++) out.data[o + c] = src.data[i + c];
  }
  return out;
}

/** For the preview only: each frame stretched to a typical size, a bar with its fill, to check the slices hold. */
export function sliceDemo(list) {
  const get = (n) => list.find(([name]) => name === n)[1];
  const demo = new Img(200, 120);
  demo.rect(0, 0, demo.w, demo.h, "#141c1c");
  demo.paste(nineSlice(get("Frame_Panel"), 8, 90, 56), 4, 4);
  demo.paste(nineSlice(get("Frame_Card"), 8, 44, 70), 100, 4);
  demo.paste(nineSlice(get("Frame_CardHover"), 8, 44, 70), 150, 4);
  demo.paste(nineSlice(get("Frame_Slot"), 4, 26, 26), 12, 14);
  demo.paste(nineSlice(get("Frame_Button"), 6, 60, 18), 4, 78);
  demo.paste(nineSlice(get("Frame_ButtonHover"), 6, 60, 18), 4, 98);
  for (const [k, fillName, frac] of [[0, "Bar_Fill_Health", 0.7], [1, "Bar_Fill_Xp", 0.4], [2, "Bar_Fill_Boss", 0.9]]) {
    const y = 80 + k * 12;
    demo.paste(nineSlice(get("Bar_Frame"), 3, 120, 8), 72, y);
    const f = get(fillName), fw = Math.round(116 * frac), stretched = new Img(fw, 4);
    for (let yy = 0; yy < 4; yy++) for (let xx = 0; xx < fw; xx++) stretched.px(xx, yy, f.get(Math.min(7, Math.floor((xx * 8) / fw)), yy));
    demo.paste(stretched, 74, y + 2);
  }
  return demo;
}

/** Every frame, as [name, Img]. */
export function frames() {
  return [
    ["Frame_Panel", panel()],
    ["Frame_Card", card(false)],
    ["Frame_CardHover", card(true)],
    ["Frame_Slot", slot()],
    ["Frame_Button", button(false)],
    ["Frame_ButtonHover", button(true)],
    ["Bar_Frame", barFrame()],
    ["Bar_Fill_Health", fill(["#ff8a78", "#cc2a34", "#cc2a34", "#6a101c"])],
    ["Bar_Fill_Xp", fill(["#a6f2e2", "#2a9a9c", "#2a9a9c", "#114a55"])],
    ["Bar_Fill_Boss", fill(["#d86a9a", "#8e1c4c", "#8e1c4c", "#4a0e34"])],
    ["Bar_Fill_Break", fill(["#d6f0ff", "#5a9ad8", "#5a9ad8", "#1c3a6a"])],
    ["Bar_Fill_BreakFull", fill(["#ffffff", "#ffe08a", "#ffe08a", "#c87a1c"])],
    ["Arrow_Edge", arrowEdge()],
    ["Arrow_Keeper", arrowEdge(KEEPER_ARROW)],
    ["Title_Logo", titleLogo()],
  ];
}
