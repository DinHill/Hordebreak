// Projectile sprites drawn in code (0.1): the Seeker Skull's ghostfire (the skull itself is a voxel model,
// tools/voxelart/build.py Proj_SeekerSkull) and its evolution's wisp. They face right; the game rolls them to the
// flight direction on screen. Flame uses stepped, dithered alpha like lib/cues.mjs, so it stays pixel art under blending.
// Each function returns { frames: [Img], pivot: [x, y] (y down), fps, loop }.

import { Img, bayer, col } from "./img.mjs";

const TAU = Math.PI * 2;
const clamp01 = (v) => Math.max(0, Math.min(1, v));
/** A colour at an alpha in 0..1, the alpha stepped to `steps` levels with ordered dither so it stays hard-edged. */
const soft = (c, a, x, y, steps = 6) => {
  const v = clamp01(a) * steps, i = Math.floor(v), k = v - i > bayer(x, y) ? i + 1 : i;
  return k <= 0 ? null : col(c, Math.round((k / steps) * 255));
};

/**
 * A tongue of flame streaming left from (hx, cy): `len` long, `width` half-wide at the head, licking in waves that
 * travel down it once per loop (ph 0..1), so the loop closes. ramp runs hottest to coolest.
 */
function flame(target, { hx, cy, len, width, ph, ramp, seed = 0 }) {
  const img = new Img(target.w, target.h); // drawn on its own layer, then laid over what is there
  for (let y = 0; y < img.h; y++) for (let x = 0; x < img.w; x++) {
    const ahead = hx - x < 0, u = Math.max(0, (hx - x) / len); // u: 0 at the head, 1 at the tip
    if (u > 1) continue;
    const lick = Math.sin(TAU * (u * 1.7 - ph) + seed) * 0.9 + Math.sin(TAU * (u * 3.1 - 2 * ph) + seed * 2) * 0.5;
    const mid = cy + lick * u * 1.6;                 // the tongue sways more towards its tip
    const half = width * Math.pow(1 - u, 0.75) * (1 + 0.18 * Math.sin(TAU * (u * 2.3 - ph) + seed));
    // 0 on the axis, 1 at the edge; ahead of the head the flame ends in a round cap
    const v = ahead ? Math.hypot(x - hx, y - cy) / width : Math.abs(y - mid) / Math.max(0.6, half);
    if (v > 1.15) continue;
    const heat = clamp01((1 - v) * 1.1 - u * 0.75 + 0.25); // hottest on the axis near the head
    const step = Math.min(ramp.length - 1, Math.floor((1 - heat) * ramp.length));
    const a = clamp01(1.25 - v) * (1 - u * u * 0.85);
    const px = soft(ramp[step], a, x, y, 6);
    if (px) img.px(x, y, px);
  }
  target.paste(img, 0, 0);
}

/** Sparks that drift off a flame's tail; each crosses `len` once per loop. */
function embers(img, { hx, cy, len, ph, count, colors }) {
  for (let k = 0; k < count; k++) {
    const t = (k / count + ph) % 1, side = k % 2 ? 1 : -1;
    const x = Math.round(hx - 4 - t * len), y = Math.round(cy + side * (1.5 + t * (2 + (k % 3))) + Math.sin(TAU * (t * 2 + k * 0.37)) * 1.2);
    if (img.inside(x, y)) img.px(x, y, col(colors[k % colors.length], Math.round(255 * (1 - t * 0.8))));
  }
}

// The ghostfire: lavender-white at the heart into violet, cool at the edges; pale green sparks fly off it.
const GHOSTFIRE = ["#e8dcff", "#cdb4ff", "#ae86f2", "#8c5cdc", "#6a3cb4", "#48247e", "#2c1450"];

/**
 * The Seeker Skull's ghostfire: violet flame streaming back from just behind the skull (the pivot is the skull's
 * heart), sparks drifting off its tail. 54 x 23 px, blend, a seamless 12-frame loop at 20 fps.
 */
export function skullFire(frames = 12) {
  const W = 54, H = 23, cx = 44, cy = 11, out = [];
  for (let f = 0; f < frames; f++) {
    const ph = f / frames, img = new Img(W, H);
    flame(img, { hx: cx - 7, cy, len: 38, width: 6, ph, ramp: GHOSTFIRE });
    embers(img, { hx: cx - 9, cy, len: 28, ph, count: 5, colors: ["#d6c4ff", "#c8ffd8", "#b48cf0"] });
    out.push(img);
  }
  return { frames: out, pivot: [cx, cy], fps: 20, loop: true };
}

// The wisp's light: white heart into pale ice blue, deep blue at the edges.
const WISPFIRE = ["#ffffff", "#eef9ff", "#c8ecff", "#9bdcff", "#58b4ec", "#2f7fcc", "#1f4f94"];

/**
 * A Will-o'-Wisp: a ball of pale blue-white spirit fire with a long licking tail and a halo, bigger and brighter
 * than the Seeker Skull it evolves from. 60 x 29 px, blend, a seamless 12-frame loop at 20 fps; the pivot is its heart.
 */
export function wisp(frames = 12) {
  const W = 60, H = 29, cx = 46, cy = 14, out = [];
  for (let f = 0; f < frames; f++) {
    const ph = f / frames, img = new Img(W, H), pulse = 0.5 + 0.5 * Math.cos(ph * TAU * 2);
    // the halo
    for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
      const r = Math.hypot(x - cx, y - cy);
      if (r > 12) continue;
      const px = soft(WISPFIRE[4], (0.32 + 0.1 * pulse) * (1 - r / 12), x, y, 6);
      if (px) img.px(x, y, px);
    }
    flame(img, { hx: cx + 3, cy, len: 44, width: 7.5, ph, ramp: WISPFIRE.slice(1), seed: 1.3 });
    flame(img, { hx: cx, cy, len: 30, width: 3.5, ph: (ph + 0.5) % 1, ramp: WISPFIRE.slice(0, 3), seed: 2.6 }); // a hotter inner tongue
    embers(img, { hx: cx - 4, cy, len: 34, ph, count: 6, colors: ["#ffffff", "#c8ecff", "#9bdcff"] });
    // the heart: a round core, white in the middle
    const R = 4.6 + 0.5 * pulse;
    for (let y = Math.floor(cy - R - 1); y <= Math.ceil(cy + R + 1); y++) for (let x = Math.floor(cx - R - 1); x <= Math.ceil(cx + R + 1); x++) {
      const r = Math.hypot(x - cx, y - cy);
      if (r > R) continue;
      img.px(x, y, WISPFIRE[r < R * 0.45 ? 0 : r < R * 0.75 ? 1 : 2]);
    }
    out.push(img);
  }
  return { frames: out, pivot: [cx, cy], fps: 20, loop: true };
}
