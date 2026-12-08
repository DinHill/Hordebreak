// The graveyard forest, drawn in code: a seamless night-ground tile, upright props (graves, trees, ruins, rocks), flat
// ground details, a few small loops (fireflies, glowing mushrooms), and the soft shapes the renderer layers under
// things (blob shadow, torch light pool). Light comes from the top-left; every upright prop has a dark ink outline.
// Each function returns { frames: [Img], pivot: [x, y] (feet, y down), fps?, loop? }.

import { Img, rng, tileFbm, rampAt, bayer, col } from "./img.mjs";

export const INK = "#0a0a12";
const GRASS = ["#0c1517", "#101d1e", "#142624", "#19302b", "#203b32", "#2a4a3b"];
const BLADE = ["#22402f", "#2b5040", "#38644c"];
const DIRT = ["#151214", "#1d181b", "#262024", "#30292d", "#3b3237"];
const STONE = ["#b4bac8", "#8a91a5", "#666d82", "#4a5064", "#33374a", "#20222e"];
const MOSS = ["#7aa860", "#4f7f48", "#335a38"];
const BARK = ["#6e5a58", "#4f3f40", "#382c2f", "#241c20"];
const PINE = ["#3f7a62", "#2b5c4c", "#1d4339", "#132e28"];
const LEAF = ["#4a7f4c", "#335f3c", "#22442e", "#152c20"];
const BONE = ["#f2ead8", "#c9bfa6", "#958a74"];

const one = (img, pivot) => ({ frames: [img], pivot });
const lit = (ramp, dx, dy, x, y, bias = 0) => rampAt(ramp, (dx * 0.55 + dy * 0.45) * 0.5 + 0.5 + bias, x, y);

/** The ground: a seamless tile of night grass with dirt patches, blades and pebbles. */
export function groundTile(size = 384, seed = 11) {
  const img = new Img(size, size), r = rng(seed);
  const base = tileFbm(seed, size, 6, 3), dirt = tileFbm(seed + 7, size, 4, 3), fine = tileFbm(seed + 3, size, 24, 2);
  for (let y = 0; y < size; y++) {
    for (let x = 0; x < size; x++) {
      const d = dirt(x, y);
      if (d > 0.68) {
        img.px(x, y, rampAt(DIRT, 0.25 + (d - 0.68) * 1.6 + (fine(x, y) - 0.5) * 0.5, x, y));
      } else {
        const t = base(x, y) * 0.75 + fine(x, y) * 0.25 - (d > 0.58 ? (d - 0.58) * 4 : 0);
        img.px(x, y, rampAt(GRASS.slice(0, 5), (t - 0.3) * 1.7, x, y));
      }
    }
  }
  // Blades: short strokes, bright tip, never on the dirt.
  for (let i = 0; i < size * 3; i++) {
    const x = r.int(0, size - 1), y = r.int(0, size - 1);
    if (dirt(x, y) > 0.6) continue;
    const len = r.int(1, 3), lean = r.pick([-1, 0, 0, 1]);
    for (let k = 0; k < len; k++) img.wrap(x + (k === len - 1 ? lean : 0), y - k, BLADE[Math.min(BLADE.length - 1, k + (r.chance(0.3) ? 1 : 0))]);
  }
  // Pebbles, mostly on the dirt.
  for (let i = 0; i < size / 2; i++) {
    const x = r.int(0, size - 1), y = r.int(0, size - 1);
    if (dirt(x, y) < 0.55 && r.chance(0.7)) continue;
    img.wrap(x, y, STONE[4]);
    img.wrap(x + 1, y, STONE[3]);
    img.wrap(x, y + 1, STONE[5]);
  }
  return one(img, [0, size]);
}

/** A rounded headstone with an engraved cross, moss at its foot and a low mound. */
export function headstone(seed) {
  const r = rng(seed), w = 18, h = 24, img = new Img(w, h), cx = 8.5, top = 4, bottom = 19;
  for (let y = top; y <= bottom; y++) {
    for (let x = 3; x <= 14; x++) {
      if (y < top + 5) {
        const dx = (x - cx) / 6, dy = (y - (top + 5)) / 5.5;
        if (dx * dx + dy * dy > 1) continue;
      }
      const dx = (x - cx) / 6, dy = (y - 11) / 9;
      img.px(x, y, lit(STONE.slice(1), dx, dy, x, y, 0.05));
    }
  }
  // Left edge catches the moon, right edge falls away.
  for (let y = top + 2; y <= bottom; y++) img.px(3, y, img.alpha(3, y) ? STONE[1] : null);
  for (let y = top + 2; y <= bottom; y++) img.px(14, y, img.alpha(14, y) ? STONE[4] : null);
  // The cross.
  img.rect(8, 7, 2, 7, STONE[4]);
  img.rect(6, 9, 6, 2, STONE[4]);
  img.px(8, 7, STONE[5]); img.px(6, 9, STONE[5]);
  // A crack and moss.
  let x = r.int(10, 12);
  for (let y = 12; y < 18; y++) { img.px(x, y, STONE[5]); if (r.chance(0.4)) x += r.pick([-1, 1]); }
  for (let i = 0; i < 6; i++) img.px(r.int(4, 13), r.int(16, 19), r.pick(MOSS));
  // The mound.
  img.ellipse(cx, 21, 8, 2.4, (dx, dy, px, py) => rampAt(DIRT.slice(1), 0.8 - dy * 0.4 - dx * 0.2, px, py));
  img.outline(INK);
  return one(img, [9, 22]);
}

/** A stone cross on a plinth, leaning a little. */
export function crossGrave(seed) {
  const r = rng(seed), w = 16, h = 28, img = new Img(w, h), lean = r.pick([-1, 0, 1]);
  const shaft = (x, y, wid, hgt) => {
    for (let j = 0; j < hgt; j++) for (let i = 0; i < wid; i++) {
      const dx = (i / (wid - 1)) * 2 - 1, dy = (j / hgt) * 2 - 1;
      img.px(x + i + (j < hgt / 2 ? lean : 0), y + j, lit(STONE.slice(1), dx, dy, x + i, y + j));
    }
  };
  shaft(6, 2, 4, 18);
  shaft(2, 6, 12, 3);
  img.rect(4, 20, 8, 3, STONE[3]);
  img.rect(4, 20, 8, 1, STONE[2]);
  for (let i = 0; i < 4; i++) img.px(r.int(4, 11), r.int(19, 22), r.pick(MOSS));
  img.ellipse(8, 24, 7, 2, (dx, dy, px, py) => rampAt(DIRT.slice(1), 0.7 - dy * 0.4, px, py));
  img.outline(INK);
  return one(img, [8, 25]);
}

/** A sunken, broken slab lying in the grass. */
export function brokenSlab(seed) {
  const r = rng(seed), img = new Img(22, 14);
  for (let y = 4; y <= 10; y++) for (let x = 2; x <= 19; x++) {
    if (x > 13 && y < 4 + (x - 13)) continue; // the broken corner
    img.px(x, y, lit(STONE.slice(1), (x - 10) / 9, (y - 7) / 4, x, y, 0.1));
  }
  img.line(2, 10, 19, 10, STONE[4]);
  for (let i = 0; i < 5; i++) img.px(r.int(3, 18), r.int(5, 10), r.pick(MOSS));
  img.px(16, 3, STONE[2]); img.px(18, 4, STONE[3]); // a chip that broke off
  img.outline(INK);
  return one(img, [11, 11]);
}

/** A stone sarcophagus with a carved lid: a landmark piece. */
export function sarcophagus() {
  const w = 40, h = 30, img = new Img(w, h);
  // Body.
  for (let y = 12; y <= 25; y++) for (let x = 3; x <= 36; x++) img.px(x, y, lit(STONE.slice(1), (x - 20) / 17, (y - 18) / 7, x, y, 0.15));
  // Lid, a step lighter, overhanging.
  for (let y = 6; y <= 12; y++) for (let x = 1; x <= 38; x++) {
    if ((x < 3 || x > 36) && y < 8) continue;
    img.px(x, y, lit(STONE, (x - 20) / 19, (y - 9) / 4, x, y, 0.1));
  }
  img.line(2, 12, 37, 12, STONE[4]);
  // Carving: a sword on the lid, panels on the side.
  img.line(8, 9, 31, 9, STONE[3]); img.line(10, 8, 10, 10, STONE[3]);
  for (const x of [8, 19, 30]) { img.rect(x, 15, 3, 8, STONE[4]); img.px(x, 15, STONE[5]); }
  img.line(3, 25, 36, 25, STONE[5]);
  const r = rng(5);
  for (let i = 0; i < 14; i++) img.px(r.int(3, 36), r.int(20, 25), r.pick(MOSS));
  img.outline(INK);
  return one(img, [20, 26]);
}

/** A small mausoleum: pediment roof, two columns, a dark doorway. The centrepiece of the clearing. */
export function mausoleum() {
  const w = 64, h = 64, img = new Img(w, h), r = rng(9);
  // Steps.
  for (let s = 0; s < 3; s++) img.rect(6 + s * 2, 56 - s * 3, 52 - s * 4, 3, STONE[2 + (s % 2)]);
  // Walls.
  for (let y = 22; y <= 50; y++) for (let x = 10; x <= 53; x++) img.px(x, y, lit(STONE.slice(1), (x - 32) / 22, (y - 36) / 14, x, y, 0.2));
  // Brick lines.
  for (let y = 25; y <= 50; y += 4) img.line(10, y, 53, y, STONE[3]);
  for (let y = 22; y <= 50; y += 4) for (let x = 12 + ((y / 4) % 2) * 4; x <= 53; x += 8) img.line(x, y, x, y + 3, STONE[3]);
  // Doorway: dark, arched, with a faint green glow from inside.
  for (let y = 30; y <= 50; y++) for (let x = 25; x <= 38; x++) {
    if (y < 36) { const dx = (x - 31.5) / 7, dy = (y - 36) / 6; if (dx * dx + dy * dy > 1) continue; }
    img.px(x, y, y > 46 && bayer(x, y) < 0.5 ? "#16352c" : "#07080c");
  }
  // Columns either side of the door.
  for (const cx of [17, 44]) {
    for (let y = 24; y <= 51; y++) for (let x = cx - 3; x <= cx + 3; x++) img.px(x, y, lit(STONE, (x - cx) / 3, 0, x, y, 0.05));
    img.rect(cx - 4, 22, 9, 2, STONE[1]); img.rect(cx - 4, 51, 9, 2, STONE[3]);
  }
  // Pediment roof.
  for (let y = 6; y <= 21; y++) {
    const half = ((y - 6) / 15) * 28;
    for (let x = Math.round(32 - half); x <= Math.round(32 + half); x++) img.px(x, y, lit(STONE, (x - 32) / 28, (y - 14) / 8, x, y, -0.1));
  }
  img.rect(6, 20, 52, 3, STONE[2]); img.line(6, 20, 57, 20, STONE[0]);
  // A carved skull in the pediment.
  img.ellipse(32, 14, 3, 2.6, BONE[1]); img.px(31, 14, INK); img.px(33, 14, INK); img.rect(31, 16, 3, 1, BONE[2]);
  // Moss and cracks.
  for (let i = 0; i < 40; i++) img.px(r.int(10, 53), r.int(40, 58), r.pick(MOSS));
  for (let i = 0; i < 3; i++) { let x = r.int(12, 52), y = r.int(24, 30); for (let k = 0; k < 8; k++) { img.px(x, y, STONE[5]); y++; x += r.pick([-1, 0, 1]); } }
  img.outline(INK);
  return one(img, [32, 58]);
}

/** A broken pillar: whole or snapped off. */
export function pillar(seed, broken) {
  const r = rng(seed), h = broken ? 26 : 40, img = new Img(16, h), topY = broken ? 6 : 4;
  for (let y = topY; y <= h - 4; y++) for (let x = 4; x <= 11; x++) img.px(x, y, lit(STONE.slice(1), (x - 7.5) / 4, 0, x, y, 0.05));
  for (let x = 5; x <= 10; x += 2) img.line(x, topY + 2, x, h - 6, STONE[4]); // flutes
  img.rect(2, h - 4, 12, 3, STONE[2]); img.line(2, h - 4, 13, h - 4, STONE[1]);
  if (broken) {
    for (let x = 4; x <= 11; x++) { const y = topY + ((x * 7 + seed) % 3); for (let k = topY; k < y; k++) img.data[(k * 16 + x) * 4 + 3] = 0; }
  } else {
    img.rect(2, 2, 12, 3, STONE[1]); img.line(2, 4, 13, 4, STONE[3]);
  }
  for (let i = 0; i < 6; i++) img.px(r.int(3, 12), r.int(h - 10, h - 3), r.pick(MOSS));
  img.outline(INK);
  return one(img, [8, h - 2]);
}

/** A ruined wall stub of rough bricks. */
export function wallRuin(seed) {
  const r = rng(seed), w = 46, h = 30, img = new Img(w, h);
  // Broken top: whole bricks missing, a column of 7 px at a time, higher in the middle.
  const cols = Array.from({ length: Math.ceil(w / 7) }, (_, i) => 6 + 4 * r.int(0, 3) - (i > 1 && i < 5 ? 4 : 0));
  const tops = Array.from({ length: w }, (_, x) => Math.max(4, cols[Math.floor(x / 7)]));
  for (let x = 2; x < w - 2; x++) for (let y = tops[x]; y <= h - 4; y++) img.px(x, y, lit(STONE.slice(1), (x - 23) / 22, (y - 18) / 10, x, y, 0.15));
  for (let y = 8; y <= h - 4; y += 4) for (let x = 2; x < w - 2; x++) if (img.alpha(x, y)) img.px(x, y, STONE[4]);
  for (let y = 8; y <= h - 4; y += 4) for (let x = 4 + ((y / 4) % 2) * 3; x < w - 2; x += 7) for (let k = 0; k < 4; k++) if (img.alpha(x, y + k)) img.px(x, y + k, STONE[4]);
  for (let x = 2; x < w - 2; x++) img.px(x, tops[x], STONE[1]);
  for (let i = 0; i < 18; i++) { const x = r.int(2, w - 3); img.px(x, tops[x], r.pick(MOSS)); img.px(x, tops[x] + 1, MOSS[2]); }
  img.outline(INK);
  return one(img, [23, h - 3]);
}

/** A dead tree: a twisted trunk and bare branches, grown recursively. */
export function deadTree(seed) {
  const r = rng(seed), w = 48, h = 64, img = new Img(w, h);
  const branch = (x, y, ang, len, thick, depth) => {
    for (let i = 0; i < len; i++) {
      const t = i / len, th = Math.max(1, Math.round(thick * (1 - t * 0.5)));
      for (let k = -Math.floor(th / 2); k <= Math.floor((th - 1) / 2); k++) {
        const px = x + Math.cos(ang + Math.PI / 2) * k, py = y + Math.sin(ang + Math.PI / 2) * k;
        img.px(px, py, k < 0 ? BARK[1] : k > 0 ? BARK[3] : BARK[2]);
      }
      if (thick > 2) img.px(x + Math.cos(ang + Math.PI / 2) * -Math.floor(th / 2), y + Math.sin(ang + Math.PI / 2) * -Math.floor(th / 2), BARK[0]);
      x += Math.cos(ang);
      y += Math.sin(ang);
      ang += r.range(-0.12, 0.12);
    }
    if (depth <= 0) return;
    const kids = depth > 2 ? 2 : r.int(1, 2);
    for (let k = 0; k < kids; k++) branch(x, y, ang + r.range(0.35, 0.8) * (k % 2 ? 1 : -1), len * r.range(0.55, 0.75), Math.max(1, thick - 1.4), depth - 1);
  };
  branch(24, 60, -Math.PI / 2 + r.range(-0.08, 0.08), 22, 6, 4);
  // Roots.
  for (const s of [-1, 1]) img.line(24, 59, 24 + s * r.int(4, 7), 62, BARK[2]);
  img.outline(INK);
  return one(img, [24, 61]);
}

/** A dark pine: stacked, shaded tiers. */
export function pine(seed, height = 52) {
  const r = rng(seed), w = 34, h = height + 6, img = new Img(w, h), cx = 17;
  img.rect(cx - 2, h - 10, 4, 8, BARK[2]); img.line(cx - 2, h - 10, cx - 2, h - 3, BARK[1]);
  const tiers = 4;
  for (let t = 0; t < tiers; t++) {
    const topY = 2 + t * ((height - 10) / tiers) * 0.8, bottomY = topY + (height - 10) / tiers + 6, half = 5 + t * 3.2;
    for (let y = Math.round(topY); y <= Math.round(bottomY); y++) {
      const k = (y - topY) / (bottomY - topY), wid = half * k + 1;
      for (let x = Math.round(cx - wid); x <= Math.round(cx + wid); x++) {
        const dx = (x - cx) / (wid + 0.01), edge = y > bottomY - 2 && r.chance(0.35);
        if (edge) continue;
        img.px(x, y, rampAt(PINE, dx * 0.45 + k * 0.45 + 0.15, x, y));
      }
    }
  }
  for (let i = 0; i < 10; i++) { const x = r.int(cx - 8, cx - 2), y = r.int(8, height - 8); if (img.alpha(x, y)) img.px(x, y, PINE[0]); }
  img.outline(INK);
  return one(img, [cx, h - 3]);
}

/** A mossy rock. */
export function rock(seed, rx = 8, ry = 5.5) {
  const r = rng(seed), w = Math.ceil(rx * 2 + 4), h = Math.ceil(ry * 2 + 4), img = new Img(w, h), cx = w / 2 - 0.5, cy = h / 2;
  img.ellipse(cx, cy, rx, ry, (dx, dy, x, y) => rampAt(STONE.slice(1), (dx * 0.5 + dy * 0.6) * 0.5 + 0.45, x, y));
  for (let i = 0; i < rx * 1.5; i++) { const x = r.int(Math.floor(cx - rx + 1), Math.floor(cx + rx - 1)), y = r.int(Math.floor(cy - ry + 1), Math.floor(cy)); if (img.alpha(x, y)) img.px(x, y, r.pick(MOSS)); }
  img.outline(INK);
  return one(img, [Math.round(cx), Math.round(cy + ry)]);
}

/** A round bush of dark leaves. */
export function bush(seed) {
  const r = rng(seed), img = new Img(26, 18);
  const blobs = Array.from({ length: 6 }, () => [r.range(7, 19), r.range(7, 11), r.range(3.5, 5.5)]);
  for (const [x, y, rad] of blobs) img.ellipse(x, y, rad, rad * 0.85, (dx, dy, px, py) => rampAt(LEAF, (dx * 0.5 + dy * 0.6) * 0.5 + 0.45, px, py));
  for (let i = 0; i < 10; i++) { const x = r.int(4, 21), y = r.int(3, 10); if (img.alpha(x, y)) img.px(x, y, LEAF[0]); }
  img.outline(INK);
  return one(img, [13, 15]);
}

/** Flat ground details: grass tufts, flowers, bones, a puddle, leaf litter. Drawn without outlines, they lie in the grass. */
export function tuft(seed) {
  const r = rng(seed), img = new Img(10, 8);
  for (let i = 0; i < 7; i++) {
    const x = r.int(1, 8), len = r.int(2, 5), lean = r.pick([-1, 0, 1]);
    for (let k = 0; k < len; k++) img.px(x + (k > len / 2 ? lean : 0), 7 - k, BLADE[Math.min(2, Math.floor((k / len) * 3))]);
  }
  return one(img, [5, 7]);
}

export function flowers(seed, petal) {
  const r = rng(seed), img = new Img(12, 9);
  for (let i = 0; i < 3; i++) {
    const x = r.int(2, 9), y = r.int(3, 7);
    img.line(x, y + 1, x, 8, BLADE[0]);
    img.px(x - 1, y, petal[1]); img.px(x + 1, y, petal[1]); img.px(x, y - 1, petal[0]); img.px(x, y + 1, petal[1]);
    img.px(x, y, "#ffe9a0");
  }
  return one(img, [6, 8]);
}

export function bones() {
  const img = new Img(14, 9);
  img.ellipse(4, 4, 2.6, 2.2, (dx, dy, x, y) => rampAt(BONE, dx * 0.3 + dy * 0.5 + 0.4, x, y));
  img.px(3, 4, INK); img.px(5, 4, INK); img.rect(3, 6, 3, 1, BONE[2]);
  img.line(7, 6, 12, 4, BONE[1]); img.px(12, 3, BONE[0]); img.px(13, 4, BONE[0]); img.px(7, 7, BONE[2]); img.px(6, 6, BONE[0]);
  img.outline("#0a0a12a0");
  return one(img, [7, 7]);
}

export function puddle(seed) {
  const r = rng(seed), img = new Img(28, 12);
  img.ellipse(14, 6, 12, 4.2, (dx, dy, x, y) => (dy < -0.4 && bayer(x, y) < 0.4 ? "#3a5a7a" : rampAt(["#0e1a28", "#122438", "#18304a"], 0.5 - dy * 0.4, x, y)));
  for (let i = 0; i < 3; i++) img.line(r.int(6, 18), r.int(4, 7), r.int(8, 22), r.int(4, 7), "#5a86a8");
  img.outline("#0a0f14");
  return one(img, [14, 10]);
}

export function leafLitter(seed) {
  const r = rng(seed), img = new Img(16, 10), autumn = ["#8a4a2a", "#a8642a", "#6a3a26", "#4a6a3a"];
  for (let i = 0; i < 9; i++) { const x = r.int(1, 14), y = r.int(1, 8), c = r.pick(autumn); img.px(x, y, c); img.px(x + 1, y, c); }
  return one(img, [8, 8]);
}

/** Glowing mushrooms: a slow pulse, 8 frames. Upright, small. */
export function mushrooms(seed) {
  const r = rng(seed), caps = Array.from({ length: 3 }, () => [r.int(3, 10), r.int(5, 8), r.range(2, 3.2)]);
  const frames = [];
  for (let f = 0; f < 8; f++) {
    const glow = 0.5 + 0.5 * Math.sin((f / 8) * Math.PI * 2), img = new Img(14, 12);
    for (const [x, y, rad] of caps) {
      img.line(x, y, x, 10, "#cfd8c8");
      img.ellipse(x, y - 1, rad, rad * 0.7, (dx, dy, px, py) => rampAt(["#bafff0", "#4fe0c8", "#1fa8a8", "#14707e"], dy * 0.5 + 0.45 - glow * 0.25, px, py));
      if (glow > 0.6) img.px(x - 1, y - 2, "#ffffff");
    }
    img.outline(INK);
    frames.push(img);
  }
  return { frames, pivot: [7, 10], fps: 6, loop: true };
}

/** A firefly: a dot that drifts and blinks, 16 frames. Flat, it floats over everything on the vfx layer. */
export function firefly(seed) {
  const r = rng(seed), frames = [], phase = r.range(0, Math.PI * 2);
  for (let f = 0; f < 16; f++) {
    const t = (f / 16) * Math.PI * 2, img = new Img(9, 9);
    const x = 4 + Math.round(Math.sin(t + phase) * 2), y = 4 + Math.round(Math.cos(t * 2 + phase));
    const on = Math.sin(t * 2 + phase) > -0.2;
    if (on) {
      img.px(x, y, "#fbffb0");
      for (const [dx, dy] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) img.px(x + dx, y + dy, "#c8f06090");
    } else img.px(x, y, "#5a7a3080");
    frames.push(img);
  }
  return { frames, pivot: [4, 4], fps: 8, loop: true };
}

/** The soft shape under every actor. Rendered with alpha blending. */
export function blobShadow() {
  const img = new Img(26, 10);
  img.ellipse(12.5, 4.5, 12, 4, (dx, dy) => (dx * dx + dy * dy < 0.45 ? "#05060a90" : "#05060a58"));
  return one(img, [13, 5]);
}

/** A warm pool of light on the ground round a torch or fire: stepped, dithered rings. Rendered with alpha blending. */
export function lightPool(color = "#ffb050") {
  const w = 120, h = 72, img = new Img(w, h), c = col(color);
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
    const dx = (x - w / 2 + 0.5) / (w / 2), dy = (y - h / 2 + 0.5) / (h / 2), d = Math.sqrt(dx * dx + dy * dy);
    if (d >= 1) continue;
    const steps = [0.18, 0.4, 0.65, 0.88], ring = steps.findIndex((s) => d < s + (bayer(x, y) - 0.5) * 0.06);
    const a = [70, 48, 30, 16][ring === -1 ? 3 : ring];
    img.px(x, y, [c[0], c[1], c[2], a]);
  }
  return one(img, [w / 2, h / 2]);
}

/** The bare earth of the clearing at the map's centre: dithered at the edge so it melts into the grass. */
export function clearing(size = 224) {
  const w = size, h = Math.round(size * 0.7), img = new Img(w, h), n = tileFbm(31, 256, 8, 2), r = rng(31);
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
    const dx = (x - w / 2) / (w / 2), dy = (y - h / 2) / (h / 2), d = Math.sqrt(dx * dx + dy * dy) + (n(x, y) - 0.5) * 0.35;
    if (d > 1 || (d > 0.78 && bayer(x, y) < (d - 0.78) / 0.22)) continue;
    img.px(x, y, rampAt(DIRT.slice(1), 0.55 - d * 0.35 + (n(x * 3, y * 3) - 0.5) * 0.5, x, y));
  }
  for (let i = 0; i < 160; i++) {
    const x = r.int(0, w - 1), y = r.int(0, h - 1);
    if (img.alpha(x, y)) img.px(x, y, r.chance(0.5) ? STONE[4] : DIRT[4]);
  }
  return one(img, [w / 2, h / 2]);
}
