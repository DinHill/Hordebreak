// The HUD's icons: 16 x 16 pixel art in the Moonlit palette, a 1-pixel ink outline round each, transparent behind.
// Base weapons and passives are flat and bold; evolved weapons add a two-step glow edge (gold or violet) outside the
// ink, so a level-up card shows at a glance which picks are evolutions. Light falls from the top-left, like the map.
// Each icon is either a pixel map (16 strings of 16 keys, see KEY) or drawn in code with the helpers below; finish()
// outlines it. icons() returns [[name, Img]] in a fixed order.

import { Img } from "./img.mjs";
import { INK } from "./palette.mjs";

const S = 16;

/** Pixel-map keys. Ramps run light to dark. */
const KEY = {
  ".": null, k: INK,
  W: "#ffffff", w: "#f2ead8", q: "#c9bfa6", Q: "#958a74",                         // bone
  Y: "#fff6c4", y: "#ffe066", o: "#f0b424", O: "#c48412", n: "#86520c",           // gold
  C: "#c8f0ff", c: "#7cc8ff", b: "#3f8cff", B: "#2550d0", v: "#172a78",           // electric
  I: "#d8f4ff", i: "#9bdcff", j: "#58b4ec", J: "#2f7fcc", h: "#1f4f94",           // ice
  F: "#ffe27a", f: "#ffae35", r: "#f2701f", R: "#cc3a1a", d: "#8c1d1c",           // fire
  T: "#e8fffa", t: "#a6f2e2", s: "#56c9c0", z: "#2a9a9c", Z: "#1a6f78",           // spirit teal
  P: "#d6b0f0", p: "#a774cf", m: "#7c48a6", M: "#59307e", x: "#3b1f5a",           // violet
  G: "#e0ff8a", g: "#a8e04a", e: "#6cb82a", E: "#3f8a1e", a: "#265e18",           // poison green
  H: "#c8ffc4", X: "#7ee88a", V: "#3ec466", N: "#24924e",                         // healing green
  L: "#ff9a8a", l: "#ff5a50", u: "#d42a30", U: "#a01824", D: "#6a101c",           // red
  A: "#d0d8e6", 1: "#b6bccb", 2: "#8b92a7", 3: "#676e84", 4: "#4b5166", 5: "#33374b", // stone and steel
  6: "#b47c40", 7: "#8e5c2c", 8: "#6a421e", 9: "#4a2c14",                         // wood and leather
  _: "#9bdcff40",                                                                 // glass
};
const K = (c) => KEY[c] ?? c;

const GLOW = { gold: ["#ffe066e0", "#f0b42470"], violet: ["#c890ffe0", "#7c48a670"] };

/** A pixel map to an image. Every row must be 16 keys. */
function map(name, rows) {
  if (rows.length !== S) throw new Error(`${name}: ${rows.length} rows`);
  const img = new Img(S, S);
  rows.forEach((row, y) => {
    if (row.length !== S) throw new Error(`${name}: row ${y} is ${row.length} wide`);
    [...row].forEach((ch, x) => {
      if (!(ch in KEY)) throw new Error(`${name}: unknown key ${ch}`);
      if (KEY[ch]) img.px(x, y, KEY[ch]);
    });
  });
  return img;
}

// ---- drawing helpers (coordinates are pixel centres)
const clamp01 = (v) => Math.max(0, Math.min(1, v));
/** A ramp (light to dark) step for a point lit from the top-left; nx, ny in -1..1 across the shape. */
const lit = (ramp, nx, ny, bias = 0) => K(ramp[Math.min(ramp.length - 1, Math.floor(clamp01(0.5 + (nx * 0.55 + ny * 0.6) * 0.5 + bias) * ramp.length))]);
function disc(img, cx, cy, r, fill) {
  for (let y = Math.floor(cy - r); y <= Math.ceil(cy + r); y++) for (let x = Math.floor(cx - r); x <= Math.ceil(cx + r); x++) {
    const dx = x - cx, dy = y - cy;
    if (dx * dx + dy * dy > r * r + 0.3) continue;
    const c = typeof fill === "function" ? fill(dx / r, dy / r, x, y) : fill;
    if (c) img.px(x, y, K(c));
  }
}
function ring(img, cx, cy, r, w, fill) {
  for (let y = 0; y < S; y++) for (let x = 0; x < S; x++) {
    const d = Math.hypot(x - cx, y - cy);
    if (Math.abs(d - r) > w / 2) continue;
    const c = typeof fill === "function" ? fill(x - cx, y - cy, d, x, y) : fill;
    if (c) img.px(x, y, K(c));
  }
}
/** Pixels within `r` of the segment; fill(u along 0..1, v across -1..1) picks the colour. */
function seg(img, x0, y0, x1, y1, r, fill) {
  const dx = x1 - x0, dy = y1 - y0, L2 = dx * dx + dy * dy || 1;
  for (let y = 0; y < S; y++) for (let x = 0; x < S; x++) {
    const u = clamp01(((x - x0) * dx + (y - y0) * dy) / L2), px = x0 + dx * u, py = y0 + dy * u;
    const rr = typeof r === "function" ? r(u) : r, d = Math.hypot(x - px, y - py);
    if (d > rr + 0.01) continue;
    const side = Math.sign((x - x0) * dy - (y - y0) * dx) || 1;
    const c = typeof fill === "function" ? fill(u, (side * d) / Math.max(0.5, rr), x, y) : fill;
    if (c) img.px(x, y, K(c));
  }
}
const pts = (img, list, c) => { for (const [x, y] of list) img.px(x, y, K(c)); };

/** Outlines in ink; an evolved icon also gets a glow edge (two dilated rings) outside the ink. */
function finish(img, glow) {
  img.outline(INK);
  if (!glow) return img;
  const [g1, g2] = GLOW[glow], solid = (im, x, y) => im.alpha(x, y) > 0;
  const n8 = [[1, 0], [-1, 0], [0, 1], [0, -1], [1, 1], [-1, 1], [1, -1], [-1, -1]];
  for (const [c, ring4] of [[g1, true], [g2, false]]) {
    const marks = [], n = ring4 ? n8.slice(0, 4) : n8;
    for (let y = 0; y < S; y++) for (let x = 0; x < S; x++) {
      if (solid(img, x, y)) continue;
      if (n.some(([dx, dy]) => solid(img, x + dx, y + dy))) marks.push([x, y]);
    }
    for (const [x, y] of marks) img.px(x, y, c);
  }
  return img;
}

// ---- base weapons

const arcBolt = () => map("ArcBolt", [
  "................",
  "........CCCCC...",
  ".......CcccB....",
  "......CcccB.....",
  ".....CcccB......",
  "....CWccccccC...",
  ".......CcccB....",
  "......CccB......",
  ".....CccBcC.....",
  "....CccB..cC....",
  "...CccB....cB...",
  "...CcB......cB..",
  "..CcB...........",
  "..cB............",
  ".cB.............",
  "................",
]);

function novaRing() {
  const img = new Img(S, S), c = 7.5;
  for (let k = 0; k < 8; k++) { // rays
    const a = (k / 8) * Math.PI * 2 + Math.PI / 8, long = k % 2 === 0;
    seg(img, c + Math.cos(a) * 5.2, c + Math.sin(a) * 5.2, c + Math.cos(a) * (long ? 7 : 6.2), c + Math.sin(a) * (long ? 7 : 6.2), 0.5, long ? "y" : "o");
  }
  ring(img, c, c, 3.9, 2.2, (dx, dy) => lit(["Y", "y", "o", "O"], dx / 4, dy / 4));
  pts(img, [[6, 6], [9, 9]], "Y"); // sparkles inside the ring
  return img;
}

function shardFan() {
  const img = new Img(S, S), ox = 3, oy = 13;
  for (const [deg, len] of [[-100, 11], [-55, 12], [-12, 11]]) {
    const a = (deg * Math.PI) / 180, x1 = ox + Math.cos(a) * len, y1 = oy + Math.sin(a) * len;
    seg(img, ox + Math.cos(a) * 2, oy + Math.sin(a) * 2, x1, y1, (u) => 1.6 * Math.sin(Math.PI * Math.min(1, u * 1.15)) + 0.2,
      (u, v) => (u > 0.82 ? "I" : v < -0.25 ? "I" : v < 0.35 ? "i" : "J"));
  }
  pts(img, [[3, 13], [2, 12]], "j");
  return img;
}

function fireball() {
  const img = new Img(S, S);
  // Three tongues of flame streaming down-left behind the ball.
  for (const [x1, y1, r0] of [[2, 13, 2.4], [6, 14, 1.5], [2, 8, 1.4]]) {
    seg(img, 9.5, 6.5, x1, y1, (u) => r0 * (1 - u) + 0.3, (u, v) => (u > 0.75 ? "R" : Math.abs(v) < 0.45 && u < 0.5 ? "f" : "r"));
  }
  disc(img, 9.8, 6.2, 3.9, (dx, dy) => { const d = Math.hypot(dx + 0.25, dy + 0.25); return d < 0.35 ? "W" : d < 0.62 ? "F" : d < 0.88 ? "f" : "r"; });
  return img;
}

function spiritOrbs() {
  const img = new Img(S, S);
  for (const [x, y, r] of [[7.5, 4, 2.8], [3.8, 11, 2.6], [11.2, 11, 2.6]]) {
    disc(img, x, y, r, (dx, dy) => { const d = Math.hypot(dx + 0.35, dy + 0.35); return d < 0.4 ? "T" : d < 0.85 ? "t" : lit(["s", "z", "Z"], dx, dy); });
  }
  pts(img, [[6, 3], [2, 10], [10, 10]], "W");
  pts(img, [[7, 8], [8, 8], [5, 13], [10, 13]], "z"); // faint motes linking them
  return img;
}

const lightningStrike = () => map("LightningStrike", [
  "................",
  "......yyyy......",
  ".....YyyO.......",
  ".....YyO........",
  "....YyO.........",
  "....YyyyyyO.....",
  ".......YyO......",
  "......YyO.......",
  "......YyO.......",
  ".....YyO........",
  "..y..YO...y.....",
  "...y.WY..y......",
  ".yo.yWWy.oy.....",
  "..444444444.....",
  "................",
  "................",
]);

function holyAura() {
  const img = new Img(S, S), c = 7.5;
  ring(img, c, c, 6, 1.6, (dx, dy) => lit(["y", "o", "O"], dx / 6, dy / 6));
  ring(img, c, c, 3.6, 1, (dx, dy, d, x, y) => ((x + y) % 2 ? "o" : "O")); // the inner rune band
  for (let k = 0; k < 8; k++) { const a = (k / 8) * Math.PI * 2; img.px(c + Math.cos(a) * 4.9, c + Math.sin(a) * 4.9, K(k % 2 ? "Y" : "y")); }
  pts(img, [[7, 6], [8, 6], [6, 7], [9, 7], [6, 8], [9, 8], [7, 9], [8, 9]], "y");
  pts(img, [[7, 7], [8, 7], [7, 8], [8, 8]], "W");
  return img;
}

/** A steel crescent: inside one circle, outside another nudged down and right; kept above `maxY`, left of `maxX`. */
function crescent(img, ax, ay, ar, bx, by, br, maxX, maxY, ramp) {
  for (let y = 0; y <= maxY; y++) for (let x = 0; x <= maxX; x++) {
    const da = Math.hypot(x - ax, y - ay);
    if (da > ar || Math.hypot(x - bx, y - by) <= br) continue;
    img.px(x, y, K(da > ar - 1 ? ramp[0] : da > ar - 2 ? ramp[1] : ramp[2]));
  }
}

function scytheReap() {
  const img = new Img(S, S);
  seg(img, 12, 1.5, 4.5, 14, 0.65, (u, v) => (v < 0 ? "6" : "8"));
  crescent(img, 9, 7.5, 7, 9.5, 10.2, 7, 12, 8, ["A", "1", "2"]);
  pts(img, [[4, 14]], "9");
  return img;
}

function homingMissiles() {
  const img = new Img(S, S);
  const puff = (x, y, r) => disc(img, x, y, r, (dx, dy) => (dx + dy < 0 ? "q" : "Q"));
  const missile = (x0, y0, x1, y1, r) => {
    const dx = x1 - x0, dy = y1 - y0, L = Math.hypot(dx, dy), ux = dx / L, uy = dy / L, nx = -uy, ny = ux;
    seg(img, x0 + nx * (r + 1), y0 + ny * (r + 1), x0 - nx * (r + 1), y0 - ny * (r + 1), 0.55, "U"); // fins
    seg(img, x0, y0, x1, y1, (u) => (u > 0.7 ? Math.max(0.3, r * (1 - (u - 0.7) * 3)) : r), (u, v) => (u > 0.68 ? (v < 0 ? "l" : "u") : v < -0.2 ? "A" : v < 0.5 ? "1" : "3"));
    img.px(x0 - ux * (r + 0.8), y0 - uy * (r + 0.8), K("F"));
  };
  // Each trail swings round before the missile: they turned to find their mark.
  for (const [x, y, r] of [[4.5, 14, 1], [2, 12.5, 1.1], [1.6, 9.8, 0.8]]) puff(x, y, r);
  for (const [x, y, r] of [[10.5, 14, 0.8], [8.5, 13.6, 0.6]]) puff(x, y, r);
  missile(4, 8, 8.5, 2.5, 1.4);
  missile(10.5, 12, 13.8, 7.2, 1.2);
  return img;
}

function poisonCloud() {
  const img = new Img(S, S);
  // Puffs, lit from above: pale yellow-green crowns, darker underneath.
  for (const [x, y, r] of [[4.5, 8.5, 3], [8, 5.5, 3.6], [11.5, 8, 3], [8, 10, 3.4]]) disc(img, x, y, r, (dx, dy, px, py) => lit(["G", "g", "e", "E"], (px - 8) / 7, (py - 7) / 5, -0.05));
  // A skull's face in the fumes: poison.
  img.rect(5, 7, 2, 2, K("a")); img.rect(9, 7, 2, 2, K("a"));
  pts(img, [[7, 10], [8, 10], [6, 11], [8, 11], [10, 11]], "a");
  pts(img, [[6, 3], [7, 2]], "G");
  for (const [x, y] of [[2, 3], [13, 3], [14, 12]]) disc(img, x, y, 0.8, "g"); // drifting bubbles
  return img;
}

// ---- evolved weapons (subjects stay inside 2..13 so the glow edge fits)

function stormLance() {
  const img = new Img(S, S);
  seg(img, 2.5, 13.5, 9, 7, 0.75, (u, v) => (v < 0 ? "1" : "3"));           // the haft
  seg(img, 8, 8, 13.2, 2.8, (u) => 1.9 * (1 - u) + 0.3, (u, v) => (v < -0.2 ? "W" : v < 0.4 ? "C" : "c")); // the head
  seg(img, 7, 7.5, 9.5, 10, 0.6, "o");                                      // the gold collar
  pts(img, [[4, 10], [5, 11], [5, 9], [6, 10], [7, 12], [3, 12]], "c");     // arcs crawling up the haft
  pts(img, [[6, 9], [3, 11]], "W");
  return img;
}

function graveBloom() {
  const img = new Img(S, S);
  for (let y = 3; y <= 12; y++) for (let x = 2; x <= 8; x++) {
    if (y < 5 && Math.hypot(x - 5, y - 5.2) > 3.4) continue;
    img.px(x, y, lit(["1", "2", "3", "4"], (x - 5) / 3, (y - 7) / 5));
  }
  pts(img, [[5, 5], [5, 6], [5, 7], [5, 8], [4, 6], [6, 6]], "4");          // the cross
  seg(img, 2, 12.5, 13, 12.5, 0.6, "E");                                      // grass at its foot
  seg(img, 10, 12, 10, 9, 0.4, "V"); pts(img, [[11, 11], [12, 10]], "X");             // stem and leaf
  // The bloom: violet petals round a gold heart.
  for (let k = 0; k < 6; k++) { const a = (k / 6) * Math.PI * 2 - Math.PI / 2; disc(img, 10 + Math.cos(a) * 1.9, 6.5 + Math.sin(a) * 1.9, 1.25, k < 3 && k > 0 ? "m" : k === 0 || k === 5 ? "P" : "p"); }
  disc(img, 10, 6.5, 1, "y"); img.px(10, 6, K("Y"));
  return img;
}

function boneGale() {
  const img = new Img(S, S);
  // A whirlwind: stacked strokes narrowing to the ground, each with its shadow under it.
  for (const [y, x0, x1] of [[3, 3, 12], [6, 4, 11], [9, 5, 10], [12, 7, 9]]) {
    seg(img, x0, y, x1, y, 0.5, "t");
    seg(img, x0 + 1, y + 1, x1 - 1, y + 1, 0.5, "z");
  }
  // Bones flung round it.
  const bone = (x0, y0, x1, y1) => {
    seg(img, x0, y0, x1, y1, 0.5, (u, v) => (v < 0 ? "w" : "q"));
    for (const [x, y] of [[x0, y0], [x1, y1]]) pts(img, [[x - 0.6, y], [x + 0.6, y]].map(([a, b]) => [Math.round(a), Math.round(b)]), "w");
  };
  bone(2.5, 9.5, 2.5, 12.5);
  bone(12.5, 7, 13.5, 10);
  bone(8, 4.5, 10.5, 4.5);
  return img;
}

function meteorFall() {
  const img = new Img(S, S);
  seg(img, 13, 2, 7, 8, (u) => 0.4 + u * 2.6, (u, v) => (u < 0.3 ? "R" : u < 0.6 ? (Math.abs(v) < 0.5 ? "f" : "r") : Math.abs(v) < 0.5 ? "F" : "f"));
  disc(img, 6, 9.5, 3.6, (dx, dy) => (Math.hypot(dx + 0.5, dy + 0.5) < 0.45 ? "F" : lit(["2", "3", "4", "d"], dx, dy)));
  pts(img, [[5, 10], [7, 11]], "R"); // cracks of fire in the rock
  disc(img, 12, 10, 1.3, (dx, dy) => lit(["f", "r", "R"], dx, dy)); // a second, smaller one
  pts(img, [[13, 8], [13, 7]], "r");
  return img;
}

const soulLantern = () => map("SoulLantern", [
  "................",
  "................",
  ".......33.......",
  "......3..3......",
  ".....444444.....",
  "....45555554....",
  "....4sszzsz4....",
  "....4stWtsz4....",
  "....4sTWWtz4....",
  "....4stWTsZ4....",
  "....4zstszZ4....",
  "....4zzZzZZ4....",
  "....45555554....",
  ".....444444.....",
  "................",
  "................",
]);

const thunderhead = () => map("Thunderhead", [
  "................",
  "................",
  "......222.......",
  "....2211122.....",
  "...221111123....",
  "..22111111223...",
  "..2211112223....",
  "..332223333.....",
  "...444yy444.....",
  "......Yo........",
  ".....Yo.........",
  ".....YyyO.......",
  ".......Yo.......",
  "......Yo........",
  "......o.........",
  "................",
]);

function sanctum() {
  const img = new Img(S, S), c = 7.5;
  ring(img, c, c, 5.4, 1.4, (dx, dy) => lit(["Y", "y", "o", "O"], dx / 5.4, dy / 5.4));
  for (let k = 0; k < 8; k++) { const a = (k / 8) * Math.PI * 2 + Math.PI / 8; img.px(c + Math.cos(a) * 3.8, c + Math.sin(a) * 3.8, K("O")); }
  // A shield at the heart, white-gold, with a cross.
  for (let y = 5; y <= 10; y++) for (let x = 6; x <= 9; x++) {
    if (y === 10 && (x === 6 || x === 9)) continue;
    img.px(x, y, K(x < 8 ? "Y" : "y"));
  }
  pts(img, [[7, 11], [8, 11]], "o");
  pts(img, [[7, 6], [8, 6], [7, 7], [8, 7], [7, 8], [8, 8], [7, 9], [8, 9], [6, 7], [9, 7]], "O");
  return img;
}

function reapersWaltz() {
  const img = new Img(S, S), c = 7.5;
  // The waltz: a violet arc the blade has swept, round the bottom and up the right, brightest where it leads.
  ring(img, c, c + 0.5, 5.4, 1.3, (dx, dy) => {
    const a = Math.atan2(dy, dx); // -pi..pi, 0 = right, pi/2 = down
    if (a < -0.6 && a > -Math.PI + 0.35) return null;
    const t = a < -0.6 ? a + Math.PI * 2 : a; // runs -0.6 .. ~2.8 (trailing, at the left) round to the leading end at top right
    return t > 2.2 ? "M" : t > 0.9 ? "p" : "P";
  });
  seg(img, 10.5, 2.5, 5.5, 12, 0.6, (u, v) => (v < 0 ? "6" : "8"));
  crescent(img, 8, 6.8, 5.2, 8.6, 9, 5.2, 10, 6, ["A", "1", "2"]);
  return img;
}

function willOWisps() {
  const img = new Img(S, S);
  const wisp = (x, y, r) => {
    seg(img, x, y, x + r * 0.5, y - r * 2.3, (u) => r * (1 - u) + 0.2, (u) => (u > 0.6 ? "s" : "t"));
    disc(img, x, y, r, (dx, dy) => (Math.hypot(dx + 0.3, dy + 0.3) < 0.5 ? "T" : dx + dy > 0.6 ? "z" : "t"));
  };
  wisp(4.5, 11, 2);
  wisp(10.5, 9.5, 2.4);
  wisp(7, 5.5, 1.5);
  pts(img, [[5, 10], [10, 8]], "W");
  return img;
}

function blightMire() {
  const img = new Img(S, S);
  // A skull sinking: only its crown and eyes above the muck.
  disc(img, 7.5, 8.5, 3.3, (dx, dy) => lit(["w", "q", "Q"], dx, dy));
  img.rect(5, 8, 2, 2, K("k")); img.rect(9, 8, 2, 2, K("k"));
  for (let y = 10; y <= 13; y++) for (let x = 2; x <= 13; x++) {
    const dx = (x - 7.5) / 6, dy = (y - 11.5) / 2.4;
    if (dx * dx + dy * dy > 1) continue;
    img.px(x, y, K(y === 10 ? "g" : (x * 3 + y) % 5 === 0 ? "M" : y === 11 ? "E" : "a"));
  }
  // Bubbles rising off the mire.
  for (const [x, y, r] of [[3.5, 6, 1.2], [12, 5, 1.4], [10, 2.5, 0.7]]) disc(img, x, y, r, (dx, dy) => (dx + dy < -0.5 ? "G" : "g"));
  return img;
}

// ---- passives

const vitality = () => map("Vitality", [
  "................",
  "................",
  "...lll....lll...",
  "..lLLll..llllu..",
  ".lLWLlllllllluu.",
  ".lLLllllllllluu.",
  ".llllllllllluuu.",
  ".lllllllllluuuU.",
  "..llllllllluuU..",
  "...llllllluuU...",
  "....llllluuU....",
  ".....lllluU.....",
  "......lluU......",
  ".......uU.......",
  "................",
  "................",
]);

const swiftness = () => map("Swiftness", [
  "................",
  "................",
  "......66666.....",
  "..WW..77777.....",
  ".WIII.77778.....",
  "..WIIi77778.....",
  ".WIIii77778.....",
  "..Iiij77778.....",
  "....jj77778.....",
  "......7oo788....",
  "......7777778...",
  "......77777778..",
  "......99999999..",
  "................",
  "................",
  "................",
]);

const magnet = () => map("Magnet", [
  "................",
  "................",
  "..AAA....AAA....",
  "..A12.c..A12....",
  "..Llu..c.Llu....",
  "..Llu.c..Llu....",
  "..Llu....Llu....",
  "..Llu....Llu....",
  "..Llu....Llu....",
  "..Llu....Llu....",
  "..Lllu..lluu....",
  "...lllllluu.....",
  "....uuuuUU......",
  "................",
  "................",
  "................",
]);

const power = () => map("Power", [
  "................",
  ".......A........",
  "......AA2.......",
  "......A12.......",
  "......A12.......",
  "......A12.......",
  "......A12.......",
  "......A12.......",
  "......A12.......",
  "......A12.......",
  "...yooouoooO....",
  ".......78.......",
  ".......78.......",
  ".......78.......",
  "......yoO.......",
  "................",
]);

const haste = () => map("Haste", [
  "................",
  "...6666666666...",
  "...81yyyyyy28...",
  "...81oooooo28...",
  "...8.1oooo2.8...",
  "...8..1oo2..8...",
  "...8...oy...8...",
  "...8...yo...8...",
  "...8..1y_2..8...",
  "...8.1_y__2.8...",
  "...81__y___28...",
  "...81__oo__28...",
  "...81oooooo28...",
  "...6666666666...",
  "................",
  "................",
]);

function multishot() {
  const img = new Img(S, S), ux = Math.SQRT1_2, uy = -Math.SQRT1_2, nx = Math.SQRT1_2, ny = Math.SQRT1_2;
  // Three arrows flying side by side, up and to the right.
  for (const [k, back, len] of [[-3.6, 1.5, 9.5], [0, 0, 12.5], [3.6, 1.5, 9.5]]) {
    const x0 = 2 + nx * k + ux * back, y0 = 13.5 + ny * k + uy * back, tx = x0 + ux * len, ty = y0 + uy * len;
    seg(img, x0, y0, tx - ux * 2, ty - uy * 2, 0.45, "6");
    seg(img, tx - ux * 2.8, ty - uy * 2.8, tx, ty, (u) => 1.3 * (1 - u) + 0.2, (u, v) => (v < 0 ? "A" : "2"));
    img.px(x0 + nx * 0.9, y0 - 0.2 + ny * 0.9, K("u")); img.px(x0 - nx * 0.9 + 0.4, y0 - ny * 0.9, K("u"));
  }
  return img;
}

function piercing() {
  const img = new Img(S, S);
  ring(img, 7.5, 8, 4.6, 1.6, (dx, dy) => lit(["L", "u", "U"], dx / 4.6, dy / 4.6));
  ring(img, 7.5, 8, 2.2, 1.3, "w");
  disc(img, 7.5, 8, 0.9, "u");
  seg(img, 1.5, 13.5, 11, 4.5, 0.5, "6");                                                      // shaft through it
  seg(img, 10.5, 5, 14, 1.5, (u) => 1.4 * (1 - u) + 0.15, (u, v) => (v < 0 ? "A" : "2"));     // head out the far side
  pts(img, [[1, 12], [2, 14], [3, 13]], "u");                                                   // fletching
  return img;
}

const velocity = () => map("Velocity", [
  "................",
  "................",
  "..tt....tt......",
  "...tt....tt.....",
  "....ts....ts....",
  ".....ts....ts...",
  "......Ts....Ts..",
  ".......Ts....Ts.",
  ".......sz....sz.",
  "......sz....sz..",
  ".....sz....sz...",
  "....sz....sz....",
  "...zz....zz.....",
  "..zz....zz......",
  "................",
  "................",
]);

const wisdom = () => map("Wisdom", [
  "................",
  "......mmmm......",
  "....mm.TT.mm....",
  "...m..TzzT..m...",
  "....mm.TT.mm....",
  "......mmmm......",
  "................",
  "..wwwww.wwwww...",
  ".qwqqqw.wqqqwq..",
  ".qwwwww.wwwwwq..",
  ".qwqqww.wwqqwq..",
  ".qwwwwwywwwwwq..",
  ".mmmmmmymmmmmm..",
  "..MMMMM.MMMMM...",
  "................",
  "................",
]);

const regeneration = () => map("Regeneration", [
  "................",
  "...........XH...",
  ".....HXXV.XVH...",
  ".....XXXN.VX....",
  ".....XXXN.N.....",
  ".HXXXXXXNNNN....",
  ".XXXXXXXXXXN....",
  ".XXXXXXXXXXN....",
  ".NNNNNXXNNNN....",
  ".....XXXN.......",
  ".....XXXN.......",
  ".....XNNN.......",
  "................",
  "................",
  "................",
  "................",
]);

// ---- others

function mend() {
  const img = new Img(S, S);
  img.rect(6, 1, 4, 2, K("7")); img.rect(6, 1, 2, 1, K("6"));                // cork
  img.rect(6, 3, 4, 3, K("_")); img.px(6, 3, K("1")); img.px(6, 4, K("1")); img.px(9, 3, K("2")); img.px(9, 4, K("2")); // neck
  disc(img, 7.5, 10, 4.6, (dx, dy) => (dy < -0.35 ? (dx < -0.4 ? "1" : "_") : Math.hypot(dx + 0.45, dy + 0.1) < 0.28 ? "L" : lit(["l", "u", "U", "D"], dx, dy)));
  pts(img, [[5, 9], [5, 10]], "L");
  return img;
}

function goldCoins() {
  const img = new Img(S, S);
  for (const y of [13, 11, 9]) {                                          // a stack
    for (let x = 1; x <= 8; x++) { img.px(x, y, K(x < 3 ? "y" : x > 6 ? "O" : "o")); img.px(x, y + 1, K("n")); }
  }
  disc(img, 10, 6.5, 4.3, (dx, dy) => { const d = Math.hypot(dx, dy); return d > 0.8 ? lit(["y", "o", "O", "n"], dx, dy) : d > 0.6 ? "O" : lit(["Y", "y", "o"], dx, dy); });
  pts(img, [[10, 5], [10, 6], [10, 7], [10, 8], [9, 5], [11, 8]], "O");     // a mark struck in the face
  pts(img, [[8, 4]], "W");
  return img;
}

const chest = () => map("Chest", [
  "................",
  "................",
  "................",
  "...6666666666...",
  "..o6666666666o..",
  "..o7777777777o..",
  "..o7777777777o..",
  "..oooooyyooooo..",
  "..o888okoo888o..",
  "..o888oooo888o..",
  "..o7777777777o..",
  "..o8888888888o..",
  "..oooooooooooo..",
  "................",
  "................",
  "................",
]);

const skull = () => map("Skull", [
  "................",
  "................",
  ".....wwwwww.....",
  "....wwwwwwwq....",
  "...wWwwwwwwqq...",
  "...wwwwwwwwqq...",
  "...wkkkwwkkkq...",
  "...wkkkwwkkkq...",
  "...qwwwkkwwwqQ..",
  "....qqwwwwqqQ...",
  ".....wkwkwkQ....",
  ".....qwqwqQ.....",
  "................",
  "................",
  "................",
  "................",
]);

const lock = () => map("Lock", [
  "................",
  "................",
  ".....A1112......",
  "....A1....12....",
  "....12....12....",
  "....12....12....",
  "....12....12....",
  "...yyyyyyyyyy...",
  "...yooooooooO...",
  "...yoookkoooO...",
  "...yoookkoooO...",
  "...yooookoooO...",
  "...yooooooooO...",
  "...OnnnnnnnnO...",
  "................",
  "................",
]);

function clock() {
  const img = new Img(S, S), c = 7.5;
  disc(img, c, c, 6.4, (dx, dy) => (Math.hypot(dx, dy) > 0.78 ? lit(["1", "2", "3", "4"], dx, dy) : lit(["w", "w", "q"], dx, dy)));
  for (let k = 0; k < 12; k += 3) { const a = (k / 12) * Math.PI * 2; img.px(c + Math.cos(a) * 3.9, c + Math.sin(a) * 3.9, K("Q")); }
  seg(img, c, c, c, c - 3.6, 0.5, "k");   // minute hand, to 12
  seg(img, c, c, c + 2.6, c + 0.6, 0.5, "k"); // hour hand, to 3
  disc(img, c, c, 0.7, "u");
  return img;
}


// ---- the shop and the level-up's charges (0.0.5)

const shield = () => map("Shield", [
  "................",
  "................",
  "...yyyyyyyyyy...",
  "...yA111111 2O...".replace(" ", ""),
  "...yA1111122O...",
  "...yA1111222O...",
  "...yA1112223O...",
  "...yA1122233O...",
  "....y122233O....",
  "....yA22333O....",
  ".....y2334O.....",
  ".....yA344O.....",
  "......y34O......",
  ".......yO.......",
  "................",
  "................",
]);

/** A teal arrow running round a circle: draw new cards. */
function reroll() {
  const img = new Img(S, S), c = 7.5;
  ring(img, c, c, 4.8, 2.2, (dx, dy) => {
    const a = Math.atan2(dy, dx) * 180 / Math.PI;
    return a > -75 && a < -5 ? null : lit(["T", "t", "s", "z"], dx / 5, dy / 5);
  });
  pts(img, [[8, 0], [8, 1], [8, 2], [8, 3], [8, 4], [8, 5], [9, 1], [9, 2], [9, 3], [9, 4], [10, 2], [10, 3], [11, 3]], "t");
  pts(img, [[9, 2], [10, 3]], "T");
  return img;
}

/** Two gold chevrons pointing on: skip the cards. */
function skipArrows() {
  const img = new Img(S, S);
  for (const x0 of [2, 8]) {
    seg(img, x0, 3.5, x0 + 4.5, 7.5, 1.1, (u, v) => (v < 0 ? "Y" : "o"));
    seg(img, x0 + 4.5, 7.5, x0, 11.5, 1.1, (u, v) => (v > 0 ? "o" : "O"));
  }
  return img;
}

/** A card struck through with a red cross: banish it. */
function banishCard() {
  const img = new Img(S, S);
  img.rect(4, 2, 8, 12, K("q"));
  img.rect(5, 3, 6, 10, K("w"));
  img.rect(6, 5, 4, 3, K("p"));
  seg(img, 2.5, 3.5, 13.5, 12.5, 0.9, (u, v) => (v < 0 ? "l" : "u"));
  seg(img, 13.5, 3.5, 2.5, 12.5, 0.9, (u, v) => (v < 0 ? "l" : "u"));
  return img;
}

/** A heart with pale wings: rise again once. */
const secondWind = () => map("SecondWind", [
  "................",
  "................",
  "................",
  "Ww...........Ww.",
  "wWw.LL..LL..wWw.",
  "qwwLlllLlllLwwq.",
  ".qwLlllllllLwq..",
  "..qwulllllluwq..",
  "...qullllluq....",
  "....Duuuuu D....".replace(" ", "u"),
  ".....DuuuD......",
  "......DuD.......",
  ".......D........",
  "................",
  "................",
  "................",
]);

// ---- 0.0.7: the weather's HUD icons (GDD: Weather system, HUD)

/** Fog: low grey banks drifting across. */
const weatherFog = () => map("weatherFog", [
  "................",
  "................",
  "................",
  "...AAAAAAAAA....",
  "..A1111111112...",
  "................",
  ".....AAAAAAAAAA.",
  "....A1111111112.",
  "................",
  ".AAAAAAAAA......",
  "A111111111222...",
  "................",
  "....AAAAAAAA....",
  "...A11111112....",
  "................",
  "................",
]);

/** Rain: a grey cloud over slanting blue drops. */
const weatherRain = () => map("weatherRain", [
  "................",
  ".....AAAAA......",
  "...AAA1111A.....",
  "..A111111111A...",
  ".A11111111111A..",
  ".A22222222222A..",
  "..3333333333....",
  "................",
  "...c...c...c....",
  "..c...c...c.....",
  "................",
  "....c...c...c...",
  "...b...b...b....",
  "................",
  "..c...c...c.....",
  ".b...b...b......",
]);

/** Wind: three grey gust swirls. */
const weatherWind = () => map("weatherWind", [
  "................",
  "...........AA...",
  "............1A..",
  "AAAAAAAAAAAAA1..",
  "................",
  "................",
  "..AAAAAAAAAAAA..",
  "..............1.",
  "..........AA..1.",
  "..........1AAA..",
  "................",
  "AAAAAAAAA.......",
  ".........1......",
  "......11.1......",
  ".......1A.......",
  "................",
]);

/** Ash storm: a dark cloud raining embers. */
const weatherAsh = () => map("weatherAsh", [
  "................",
  ".....3333.......",
  "...334444433....",
  "..34444444443...",
  ".3444444444443..",
  ".4555555555554..",
  "..55555555555...",
  "................",
  "...F.....f......",
  "..frf......F....",
  "...r...F........",
  "......frf...f...",
  "..F....r...frf..",
  ".........F..r...",
  "....f...........",
  "................",
]);

/** Blizzard: a big ice-blue snowflake. */
const weatherBlizzard = () => map("weatherBlizzard", [
  "................",
  ".......I........",
  "....i..I..i.....",
  ".....i.I.i......",
  "..i...iIi...i...",
  "...i...I...i....",
  "....iiiIiii.....",
  ".IIIIIIWIIIIIII.",
  "....iiiIiii.....",
  "...i...I...i....",
  "..i...iIi...i...",
  ".....i.I.i......",
  "....i..I..i.....",
  ".......I........",
  "................",
  "................",
]);

/** Breadth (0.0.9): a spirit ring with four bone arrows pointing out of its corners, for +area. */
function breadth() {
  const img = new Img(S, S), c = 7.5;
  ring(img, c, c, 3.3, 1.5, (dx, dy) => lit(["t", "s", "z"], dx / 3.3, dy / 3.3));
  pts(img, [[7, 7], [8, 8]], "y");
  pts(img, [[8, 7], [7, 8]], "o");
  // Each corner: an L-shaped head on the edge and a diagonal shaft back to the ring; lit from the top-left.
  for (const [sx, sy] of [[1, 1], [-1, 1], [1, -1], [-1, -1]]) {
    const X = (v) => (sx > 0 ? v : 15 - v), Y = (v) => (sy > 0 ? v : 15 - v);
    const head = sx > 0 && sy > 0 ? "W" : sx < 0 && sy < 0 ? "q" : "w", shaft = sx < 0 && sy < 0 ? "Q" : "q";
    pts(img, [[X(1), Y(1)], [X(2), Y(1)], [X(3), Y(1)], [X(4), Y(1)], [X(1), Y(2)], [X(1), Y(3)], [X(1), Y(4)]], head);
    pts(img, [[X(2), Y(2)], [X(3), Y(3)]], shaft);
  }
  return img;
}

/** Every icon, as [name, Img], in the order the contact sheet shows them. */
export function icons() {
  const list = [
    ["Icon_ArcBolt", arcBolt()], ["Icon_NovaRing", novaRing()], ["Icon_ShardFan", shardFan()], ["Icon_Fireball", fireball()],
    ["Icon_SpiritOrbs", spiritOrbs()], ["Icon_LightningStrike", lightningStrike()], ["Icon_HolyAura", holyAura()],
    ["Icon_ScytheReap", scytheReap()], ["Icon_HomingMissiles", homingMissiles()], ["Icon_PoisonCloud", poisonCloud()],
    ["Icon_StormLance", stormLance(), "gold"], ["Icon_GraveBloom", graveBloom(), "violet"], ["Icon_BoneGale", boneGale(), "violet"],
    ["Icon_MeteorFall", meteorFall(), "gold"], ["Icon_SoulLantern", soulLantern(), "violet"], ["Icon_Thunderhead", thunderhead(), "gold"],
    ["Icon_Sanctum", sanctum(), "violet"], ["Icon_ReapersWaltz", reapersWaltz(), "gold"], ["Icon_WillOWisps", willOWisps(), "violet"],
    ["Icon_BlightMire", blightMire(), "gold"],
    ["Icon_Vitality", vitality()], ["Icon_Swiftness", swiftness()], ["Icon_Magnet", magnet()], ["Icon_Power", power()],
    ["Icon_Haste", haste()], ["Icon_Multishot", multishot()], ["Icon_Piercing", piercing()], ["Icon_Velocity", velocity()],
    ["Icon_Wisdom", wisdom()], ["Icon_Regeneration", regeneration()], ["Icon_Breadth", breadth()],
    ["Icon_Mend", mend()], ["Icon_Gold", goldCoins()], ["Icon_Chest", chest()], ["Icon_Skull", skull()], ["Icon_Lock", lock()],
    ["Icon_Clock", clock()],
    ["Icon_Shield", shield()], ["Icon_Reroll", reroll()], ["Icon_Skip", skipArrows()], ["Icon_Banish", banishCard()],
    ["Icon_SecondWind", secondWind()],
    ["Icon_Weather_Fog", weatherFog()], ["Icon_Weather_Rain", weatherRain()], ["Icon_Weather_Wind", weatherWind()],
    ["Icon_Weather_Ash", weatherAsh()], ["Icon_Weather_Blizzard", weatherBlizzard()],
  ];
  return list.map(([name, img, glow]) => [name, finish(img, glow)]);
}
