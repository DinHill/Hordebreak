// The lobby's stage gates (0.1): a portal veil hanging in each arch and a rune ring on its doorstep, drawn in greys and
// whites so the game tints them in the stage's accent colour (SurvivorContentBuilder.PortalMaterial), and dims them
// when the stage is locked or brightens them when the hero stands on the doorstep (LobbyService). Both loop in 4 s.
// Each function returns { frames: [Img], pivot: [x, y] (y down), fps, loop }.

import { Img, bayer, col, rng } from "./img.mjs";

const TAU = Math.PI * 2;
const clamp01 = (v) => Math.max(0, Math.min(1, v));
/** Greys to white: multiplied by the stage's accent in the game. */
const G = ["#101014", "#262630", "#40404e", "#62627a", "#8e8ea6", "#babace", "#e2e2ee", "#ffffff"];
const soft = (c, a, x, y, steps = 6) => {
  const v = clamp01(a) * steps, i = Math.floor(v), k = v - i > bayer(x, y) ? i + 1 : i;
  return k <= 0 ? null : col(c, Math.round((k / steps) * 255));
};

/**
 * The opening of the StageGate voxel model (tools/voxelart, stage_gate: 2 art pixels a voxel), as half-widths per row up
 * from the threshold: straight jambs 22 px apart from each side for 66 px, then a pointed arch closing 19 px higher.
 */
const W = 44, H = 86, JAMB = 66;
const halfAt = (up) => {
  if (up < JAMB) return W / 2;
  const k = (up - JAMB) / 26;
  return k * 1.35 >= 1 ? 0 : (W / 2) * Math.sqrt(1 - (k * 1.35) ** 2);
};

/**
 * The veil in the arch: a sheet of light filling the opening, a slow swirl turning about its middle with ripples
 * running out from it, brightest along the stone where it meets the arch, motes drifting up through it. See-through in
 * the middle, so the stage's emblem behind the gate still shows.
 */
export function gateVeil({ fps = 30, duration = 4 } = {}) {
  const r = rng(0x9a7e), cx = (W - 1) / 2, cy = H - 1 - 40;
  const motes = Array.from({ length: 14 }, () => ({ x: r.range(-18, 18), born: r.range(0, duration), life: r.range(1.6, 3), up: r.range(14, 26) }));
  const frames = Array.from({ length: Math.round(duration * fps) }, (_, f) => {
    const t = f / fps, ph = t / duration, img = new Img(W, H);
    for (let y = 0; y < H; y++) {
      const up = H - 1 - y, half = halfAt(up) - 0.5;
      if (half <= 0) continue;
      for (let x = 0; x < W; x++) {
        const dx = x - cx;
        if (Math.abs(dx) > half) continue;
        const edge = half - Math.abs(dx), top = up >= JAMB ? (halfAt(up + 1) - Math.abs(dx)) : 99, rim = Math.min(edge, top, up + 1);
        const ex = dx, ey = (y - cy) * 0.7, d = Math.hypot(ex, ey), th = Math.atan2(ey, ex);
        const swirl = 0.5 + 0.5 * Math.cos(2 * (th - TAU * ph / 2) + d * 0.22);          // two arms, half a turn a loop
        const ripple = 0.5 + 0.5 * Math.sin(d * 0.45 - TAU * ph * 3);
        const v = 0.35 + 0.3 * swirl + 0.15 * ripple - 0.25 * clamp01(1 - d / 10) + (rim < 2 ? 0.45 : rim < 4 ? 0.2 : 0);
        const colour = v > 0.95 ? G[7] : v > 0.8 ? G[6] : v > 0.66 ? G[5] : v > 0.52 ? G[4] : G[3];
        const a = rim < 2 ? 0.95 : 0.3 + 0.35 * swirl + 0.15 * ripple;
        const px = soft(colour, a, x, y);
        if (px) img.px(x, y, px);
      }
    }
    for (const m of motes) {                                     // motes drifting up through the veil
      const age = ((t - m.born) % duration + duration) % duration;
      if (age > m.life) continue;
      const k = age / m.life, up = 4 + m.up * age, x = cx + m.x + Math.sin(age * 2 + m.x) * 1.5;
      if (Math.abs(x - cx) > halfAt(up) - 2) continue;
      const a = Math.sin(Math.PI * k);
      img.px(x, H - 1 - up, col(a > 0.6 ? G[7] : G[6], Math.round(255 * a)));
    }
    return img;
  });
  return { frames, pivot: [W / 2, H], fps, loop: true };
}

/**
 * The doorstep: where to stand to pick the stage, drawn top-down. A ring of light with a dashed ring inside it turning
 * the other way, six rune ticks between them, and a soft glow in the middle that breathes.
 */
export function gateSwirl({ fps = 30, duration = 4 } = {}) {
  const size = 60, c = (size - 1) / 2, R1 = 26, R2 = 19;
  const frames = Array.from({ length: Math.round(duration * fps) }, (_, f) => {
    const t = f / fps, ph = t / duration, img = new Img(size, size), breath = 0.75 + 0.25 * Math.sin(TAU * ph * 2);
    for (let y = 0; y < size; y++) for (let x = 0; x < size; x++) {
      const dx = x - c, dy = y - c, d = Math.hypot(dx, dy), th = Math.atan2(dy, dx);
      let px = null;
      if (Math.abs(d - R1) < 1) px = col(G[7], 240);                                       // the outer ring
      else if (Math.abs(d - R1) < 2.2) px = soft(G[5], 0.5, x, y);
      else if (Math.abs(d - R2) < 0.8) {                                                    // the inner ring, dashed
        const dash = ((th / TAU - ph / 6) * 24 % 1 + 1) % 1;
        if (dash < 0.6) px = col(G[6], 230);
      } else if (d > R2 + 1.5 && d < R1 - 1.5) {                                            // six rune ticks between
        const a = ((th / TAU + ph / 12) * 6 % 1 + 1) % 1;
        if (Math.abs(a - 0.5) < 0.04 || (Math.abs(a - 0.5) < 0.1 && Math.abs(d - (R1 + R2) / 2) < 1)) px = col(G[6], 220);
      } else if (d < R2 - 1) px = soft(d < 6 ? G[6] : G[4], breath * 0.45 * (1 - d / R2), x, y); // the glow inside
      if (px) img.px(x, y, px);
    }
    return img;
  });
  return { frames, pivot: [size / 2, size / 2], fps, loop: true };
}
