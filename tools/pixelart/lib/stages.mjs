// The lobby and the four 0.0.4 stages, drawn in code like lib/graveyard.mjs: a seamless ground tile per stage, the
// lobby's flagstone plaza, and the small sprites each stage scatters (reeds, lily pads, dry grass, embers, frost).
// Each stage takes the Moonlit palette (lib/palette.mjs) plus one accent ramp (GDD, Stages).
// Each function returns { frames: [Img], pivot: [x, y] (feet, y down), fps?, loop? }.

import { Img, rng, tileFbm, rampAt, bayer } from "./img.mjs";
import { INK, STONE, MOSS, BONE, STAGE_GROUNDS } from "./palette.mjs";

const one = (img, pivot) => ({ frames: [img], pivot });

/**
 * A seamless ground tile from a stage's ramps (palette.mjs STAGE_GROUNDS): base cover, bare patches, blades and
 * pebbles. Drawn the same way as the graveyard's ground so every stage shares one texture scale.
 */
export function stageGround(key, size = 384) {
  const g = STAGE_GROUNDS[key], seed = g.seed;
  const img = new Img(size, size), r = rng(seed);
  const base = tileFbm(seed, size, 6, 3), patch = tileFbm(seed + 7, size, 4, 3), fine = tileFbm(seed + 3, size, 24, 2);
  const cut = g.patchLevel ?? 0.68;
  for (let y = 0; y < size; y++) {
    for (let x = 0; x < size; x++) {
      const d = patch(x, y);
      if (d > cut) {
        img.px(x, y, rampAt(g.patch, 0.25 + (d - cut) * 1.6 + (fine(x, y) - 0.5) * 0.5, x, y));
      } else {
        const t = base(x, y) * 0.75 + fine(x, y) * 0.25 - (d > cut - 0.1 ? (d - cut + 0.1) * 4 : 0);
        img.px(x, y, rampAt(g.base, (t - 0.3) * 1.7, x, y));
      }
    }
  }
  for (let i = 0; i < size * (g.bladeDensity ?? 3); i++) {
    const x = r.int(0, size - 1), y = r.int(0, size - 1);
    if (patch(x, y) > cut - 0.08) continue;
    const len = r.int(1, 3), lean = r.pick([-1, 0, 0, 1]);
    for (let k = 0; k < len; k++) img.wrap(x + (k === len - 1 ? lean : 0), y - k, g.blade[Math.min(g.blade.length - 1, k + (r.chance(0.3) ? 1 : 0))]);
  }
  for (let i = 0; i < size / 2; i++) {
    const x = r.int(0, size - 1), y = r.int(0, size - 1);
    if (patch(x, y) < cut - 0.13 && r.chance(0.7)) continue;
    img.wrap(x, y, g.pebble[0]);
    img.wrap(x + 1, y, g.pebble[1]);
    img.wrap(x, y + 1, g.pebble[2]);
  }
  for (let i = 0; i < (g.sparks ?? 0); i++) {
    const x = r.int(0, size - 1), y = r.int(0, size - 1);
    img.wrap(x, y, r.pick(g.sparkColours));
  }
  return one(img, [0, size]);
}

/** The lobby's plaza: a round floor of worn flagstones, dithered into the grass at its rim. Flat. */
export function plaza(radiusUnits = 9.5, seed = 61) {
  const rad = Math.round(radiusUnits * 24), size = rad * 2, img = new Img(size, size), r = rng(seed);
  const n = tileFbm(seed, 256, 8, 2);
  const cell = 18;
  for (let y = 0; y < size; y++) {
    for (let x = 0; x < size; x++) {
      const dx = (x - rad + 0.5) / rad, dy = (y - rad + 0.5) / rad, d = Math.sqrt(dx * dx + dy * dy) + (n(x, y) - 0.5) * 0.08;
      if (d > 1 || (d > 0.9 && bayer(x, y) < (d - 0.9) / 0.1)) continue;
      // Flagstones on a running-bond grid, each its own shade; dark joints between them.
      const row = Math.floor(y / cell), off = (row % 2) * (cell / 2), colIx = Math.floor((x + off) / cell);
      const jx = (x + off) % cell, jy = y % cell;
      if (jx === 0 || jy === 0) { img.px(x, y, STONE[5]); continue; }
      const shade = ((colIx * 73 + row * 151) % 17) / 17;
      img.px(x, y, rampAt(STONE.slice(2, 5), 0.25 + shade * 0.5 + (n(x * 2, y * 2) - 0.5) * 0.4 + d * 0.2, x, y));
    }
  }
  for (let i = 0; i < size * 2; i++) {
    const x = r.int(0, size - 1), y = r.int(0, size - 1);
    if (img.alpha(x, y) && r.chance(0.5)) img.px(x, y, r.pick(MOSS.slice(1)));
  }
  return one(img, [rad, rad]);
}

/** A tuft of blades in any colours: a stage's grass (mire, dry, ash or frost). Stands up in the grass. */
export function tuftOf(seed, blades) {
  const r = rng(seed), img = new Img(10, 8);
  for (let i = 0; i < 7; i++) {
    const x = r.int(1, 8), len = r.int(2, 5), lean = r.pick([-1, 0, 1]);
    for (let k = 0; k < len; k++) img.px(x + (k > len / 2 ? lean : 0), 7 - k, blades[Math.min(blades.length - 1, Math.floor((k / len) * blades.length))]);
  }
  return one(img, [5, 7]);
}

/** Reeds with brown cattail heads (Drowned Chapel). */
export function reeds(seed) {
  const r = rng(seed), img = new Img(14, 20);
  for (let i = 0; i < 6; i++) {
    const x = r.int(2, 11), top = r.int(2, 9), lean = r.pick([-1, 0, 1]);
    for (let y = top; y <= 19; y++) img.px(x + (y < top + 4 ? lean : 0), y, y < 12 ? "#4e7a4c" : "#2f5236");
    if (r.chance(0.6)) img.rect(x + lean, top - 2, 1, 3, r.pick(["#6a4428", "#7c5030"]));
  }
  img.outline(INK);
  return one(img, [7, 19]);
}

/** Lily pads on dark water. Flat. */
export function lilyPads(seed) {
  const r = rng(seed), img = new Img(26, 16);
  for (let i = 0; i < 4; i++) {
    const cx = r.range(5, 21), cy = r.range(4, 12), rad = r.range(2.5, 4.2), notch = r.range(0, Math.PI * 2);
    img.ellipse(cx, cy, rad, rad * 0.8, (dx, dy, px, py) => {
      const a = Math.atan2(dy, dx), diff = Math.abs(((a - notch + Math.PI * 3) % (Math.PI * 2)) - Math.PI);
      if (diff < 0.35) return null;
      return rampAt(["#5e9a5a", "#3e7446", "#2a5236"], dy * 0.4 + 0.5, px, py);
    });
    if (r.chance(0.4)) img.px(Math.round(cx), Math.round(cy) - 1, "#e8d8f0");
  }
  return one(img, [13, 8]);
}

/** Scattered pale pebbles and bone chips (Ossuary Hills). Flat. */
export function pebbles(seed) {
  const r = rng(seed), img = new Img(18, 12);
  for (let i = 0; i < 9; i++) {
    const x = r.int(1, 16), y = r.int(1, 10), c = r.pick([BONE[1], BONE[2], STONE[2], STONE[3]]);
    img.px(x, y, c);
    if (r.chance(0.5)) img.px(x + 1, y, c);
  }
  return one(img, [9, 9]);
}

/** A soot-black scorch mark (Ashen Abbey). Flat. */
export function scorch(seed) {
  const r = rng(seed), img = new Img(40, 26), n = tileFbm(seed, 64, 6, 2);
  img.ellipse(20, 13, 18, 11, (dx, dy, px, py) => {
    const d = Math.sqrt(dx * dx + dy * dy) + (n(px, py) - 0.5) * 0.5;
    if (d > 1 || (d > 0.7 && bayer(px, py) < (d - 0.7) / 0.3)) return null;
    return d < 0.3 && r.chance(0.04) ? "#c8501e" : rampAt(["#060507", "#0c0a0d", "#141116"], d, px, py);
  });
  return one(img, [20, 13]);
}

/** Embers rising and winking: 12 frames, drawn blended so they glow (Ashen Abbey). */
export function embers(seed) {
  const r = rng(seed), frames = [], sparks = Array.from({ length: 5 }, () => [r.range(1, 10), r.range(0, 1), r.range(0, Math.PI * 2)]);
  for (let f = 0; f < 12; f++) {
    const img = new Img(12, 22), t = f / 12;
    for (const [x0, p, ph] of sparks) {
      const k = (t + p) % 1, y = Math.round(20 - k * 18), x = Math.round(x0 + Math.sin(k * 6 + ph) * 1.5);
      const c = k < 0.4 ? "#ffd27a" : k < 0.75 ? "#ff8a30" : "#b8401a90";
      img.px(x, y, c);
      if (k < 0.3) img.px(x, y + 1, "#ff8a3080");
    }
    frames.push(img);
  }
  return { frames, pivot: [6, 21], fps: 10, loop: true };
}

/** A sheet of pale ice with cracks (Frostfell Barrows). Flat. */
export function icePatch(seed) {
  const r = rng(seed), img = new Img(44, 26), n = tileFbm(seed, 64, 5, 2);
  img.ellipse(22, 13, 20, 11, (dx, dy, px, py) => {
    const d = Math.sqrt(dx * dx + dy * dy) + (n(px, py) - 0.5) * 0.35;
    if (d > 1) return null;
    return rampAt(["#9ccbec", "#7aaed6", "#5e8cb8", "#48709a"], 0.2 + d * 0.6 + (dy < -0.3 && bayer(px, py) < 0.3 ? -0.3 : 0), px, py);
  });
  for (let i = 0; i < 4; i++) {
    let x = r.int(10, 34), y = r.int(6, 20);
    for (let k = 0; k < 9; k++) { if (img.alpha(x, y)) img.px(x, y, "#d4ecff"); x += r.pick([-1, 1, 1]); y += r.pick([-1, 0, 1]); }
  }
  return one(img, [22, 13]);
}

/** A low drift of snow. Flat. */
export function snowDrift(seed) {
  const img = new Img(36, 18), n = tileFbm(seed, 64, 6, 2);
  img.ellipse(18, 9, 16, 7, (dx, dy, px, py) => {
    const d = Math.sqrt(dx * dx + dy * dy) + (n(px, py) - 0.5) * 0.4;
    if (d > 1 || (d > 0.75 && bayer(px, py) < (d - 0.75) / 0.25)) return null;
    return rampAt(["#e8eef8", "#c8d4e6", "#a6b6cc"], d * 0.7 + dy * 0.3 + 0.2, px, py);
  });
  return one(img, [18, 9]);
}

