// Gameplay cues drawn in code: the elite's ground ring, the boss's attack warnings, the fog banks, the chest's beam of
// light and the boss slam's shockwave. Flat ones are drawn top-down (true circles): the camera foreshortens them.
// Soft shapes use stepped, dithered alpha (like graveyard.mjs lightPool) so they stay pixel art under blending.
// Each function returns { frames: [Img], pivot: [x, y] (y down), fps, loop }.

import { Img, bayer, col, rng, tileNoise } from "./img.mjs";
import { CUE_ELITE, CUE_WARN, FOG, GOLD, BEAM } from "./palette.mjs";

const TAU = Math.PI * 2;
const clamp01 = (v) => Math.max(0, Math.min(1, v));
const smooth = (a, b, v) => { const t = clamp01((v - a) / (b - a)); return t * t * (3 - 2 * t); };
/** A colour at an alpha in 0..1, the alpha stepped to `steps` levels with ordered dither so it stays hard-edged. */
const soft = (c, a, x, y, steps = 6) => {
  const v = clamp01(a) * steps, i = Math.floor(v), k = v - i > bayer(x, y) ? i + 1 : i;
  return k <= 0 ? null : col(c, Math.round((k / steps) * 255));
};

/**
 * The ring under an elite monster: a gold band with a crimson rim, a faint gold wash inside, four sparks riding the
 * band. Pulses gently. 48 px, flat, blend, a seamless 16-frame loop.
 */
export function eliteAura(size = 48, frames = 16) {
  const out = [], c = (size - 1) / 2, R = size / 2 - 1.5;
  for (let f = 0; f < frames; f++) {
    const ph = f / frames, pulse = 0.5 + 0.5 * Math.cos(ph * TAU), img = new Img(size, size);
    for (let y = 0; y < size; y++) for (let x = 0; x < size; x++) {
      const dx = x - c, dy = y - c, r = Math.hypot(dx, dy), e = R - r; // e: pixels inside the rim
      if (e < -0.5) continue;
      let px = null;
      if (e < 1) px = col(CUE_ELITE.rim[0], 230);                                   // crimson rim
      else if (e < 2) px = col(CUE_ELITE.rim[1], 210);                              // crimson into gold
      else if (e < 3.2) px = col(pulse > 0.55 ? CUE_ELITE.gold[0] : CUE_ELITE.gold[1], 235); // the bright band
      else if (e < 4.5) px = col(CUE_ELITE.gold[2], Math.round(150 + 60 * pulse));
      else px = soft(CUE_ELITE.gold[2], (0.1 + 0.12 * pulse) * smooth(R * 0.45, R - 4.5, r), x, y, 8); // a glow inside the band, clear at the heart
      if (px) img.px(x, y, px);
    }
    // Four sparks ride the band a quarter turn per loop, so the loop closes.
    for (let k = 0; k < 4; k++) {
      const a = (k / 4 + ph / 4) * TAU, sx = c + Math.cos(a) * (R - 2.6), sy = c + Math.sin(a) * (R - 2.6);
      img.px(sx, sy, "#ffffff");
      for (const [ox, oy] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) img.px(sx + ox, sy + oy, col(GOLD[0], 220));
    }
    out.push(img);
  }
  return { frames: out, pivot: [size / 2, size / 2], fps: 12, loop: true };
}

/** Shared look of a warning: dashes of red-orange round the edge, a translucent fill that pulses, brighter near the rim. */
function warnFill(img, x, y, edge, pulse) {
  // edge: pixels in from the nearest rim. The fill is strongest by the rim, thin in the middle.
  const a = (0.16 + 0.22 * pulse) * (0.45 + 0.55 * smooth(10, 1, edge));
  const px = soft(edge < 4 ? CUE_WARN.fill[0] : CUE_WARN.fill[1], a, x, y, 8);
  if (px) img.px(x, y, px);
}

/**
 * A ground warning circle for a boss attack: a dashed red-orange rim crawling round, a soft fill that pulses.
 * 64 px, flat, blend, a seamless 12-frame loop.
 */
export function telegraph(size = 64, frames = 12) {
  const out = [], c = (size - 1) / 2, R = size / 2 - 1, dashes = 16;
  for (let f = 0; f < frames; f++) {
    const ph = f / frames, pulse = 0.5 - 0.5 * Math.cos(ph * TAU), img = new Img(size, size);
    for (let y = 0; y < size; y++) for (let x = 0; x < size; x++) {
      const dx = x - c, dy = y - c, r = Math.hypot(dx, dy), e = R - r;
      if (e < -0.5) continue;
      // The dashes advance one dash per loop.
      const u = ((Math.atan2(dy, dx) / TAU + 1) * dashes + ph) % 1;
      if (e < 2.2 && u < 0.62) img.px(x, y, e < 1 ? CUE_WARN.rim[1] : CUE_WARN.rim[0]);
      else if (e < 2.2) img.px(x, y, col(CUE_WARN.rim[2], 120));
      else if (Math.abs(r - R * 0.55) < 0.6) img.px(x, y, col(CUE_WARN.rim[2], Math.round(70 + 70 * pulse))); // inner guide ring
      else warnFill(img, x, y, e - 2, pulse);
    }
    out.push(img);
  }
  return { frames: out, pivot: [size / 2, size / 2], fps: 12, loop: true };
}

/**
 * The same warning as a strip, 64 px along +x and 16 px wide, for a charge: dashed long edges crawling toward +x,
 * faint chevrons pointing the way, the pivot at its left-centre so the game stretches it from the boss.
 * Flat, blend, a seamless 12-frame loop.
 */
export function telegraphLine(len = 64, wid = 16, frames = 12) {
  const out = [], period = 8, chev = 16;
  for (let f = 0; f < frames; f++) {
    const ph = f / frames, pulse = 0.5 - 0.5 * Math.cos(ph * TAU), img = new Img(len, wid);
    for (let y = 0; y < wid; y++) for (let x = 0; x < len; x++) {
      const ey = Math.min(y, wid - 1 - y), ex = len - 1 - x, e = Math.min(ey, ex);
      const u = (((x - ph * period) % period) + period) % period / period;
      if (ey < 2 && ex >= 2) {
        if (u < 0.62) img.px(x, y, ey < 1 ? CUE_WARN.rim[1] : CUE_WARN.rim[0]);
        else img.px(x, y, col(CUE_WARN.rim[2], 120));
        continue;
      }
      if (ex < 2) { img.px(x, y, ex < 1 ? CUE_WARN.rim[1] : CUE_WARN.rim[0]); continue; } // the far end, solid: where it stops
      // Chevrons ">" every 16 px, crawling forward one chevron per loop.
      const cx = ((((x - ph * chev) % chev) + chev) % chev), cy = Math.abs(y - (wid - 1) / 2);
      if (Math.abs(cx - (10 - cy)) < 0.75 && cy < 5 && x > 3 && ex > 5) { img.px(x, y, col(CUE_WARN.rim[0], Math.round(90 + 80 * pulse))); continue; }
      warnFill(img, x, y, e - 2, pulse);
    }
    out.push(img);
  }
  return { frames: out, pivot: [0, wid / 2], fps: 12, loop: true };
}

/**
 * A low, wide bank of fog that billows in place: two layers of noise turning round small circles in opposite
 * directions, so 8 frames close the loop. Cold fog greys only (no near-white, so it never blooms), at most ~0.45
 * alpha, fading out at every edge. Upright, blend.
 */
export function fogBank(w = 120, h = 40, frames = 8) {
  const out = [], ridge = tileNoise(61, 128, 6), body = tileNoise(67, 128, 9), fine = tileNoise(71, 128, 20);
  const ramp = FOG.slice(2, 7); // #1e2a3a .. #6e7f94: no near-white, so it never blooms
  for (let f = 0; f < frames; f++) {
    const th = (f / frames) * TAU, img = new Img(w, h);
    // Each layer turns round a small circle, so the loop closes after 8 frames.
    const ox = Math.cos(th) * 9, oy = Math.sin(th) * 9, ox2 = -Math.cos(th) * 5, oy2 = -Math.sin(th) * 3;
    for (let x = 0; x < w; x++) {
      const nx = (x - (w - 1) / 2) / (w / 2), ends = smooth(1, 0.55, Math.abs(nx)), thin = smooth(1, 0.35, Math.abs(nx));
      // The ridge: the bank's lumpy top, highest in the middle, sinking to nothing at either end.
      const top = (h - 2) * (0.25 + 0.75 * ends) * (0.45 + 0.5 * (ridge(x * 2.4 + ox, 20 + oy) * 0.65 + fine(x * 1.2 - ox, 60 + oy) * 0.35));
      for (let y = 0; y < h; y++) {
        const depth = top - (h - 1 - y); // pixels below the ridge
        if (depth <= 0) continue;
        const n = body(x + ox2, y * 1.6 + oy2) * 0.7 + fine(x - ox2 * 2, y * 2 + oy) * 0.3;
        const d = smooth(0, 10, depth) * smooth(-1, 9, h - 1 - y) * thin * (0.5 + 0.65 * n);
        const k = Math.floor(clamp01(d) * 6 + bayer(x, y) * 0.999);
        if (k <= 0) continue;
        const shade = clamp01(0.3 + n * 0.6 + (1 - depth / Math.max(1, top)) * 0.45); // moonlit upper billows
        const c = ramp[Math.min(ramp.length - 1, Math.floor(shade * ramp.length + (bayer(x + 2, y + 1) - 0.5) * 0.8))];
        img.px(x, y, col(c, Math.round((Math.min(6, k) / 6) * 0.45 * 255)));
      }
    }
    out.push(img);
  }
  return { frames: out, pivot: [w / 2, h - 2], fps: 3, loop: true };
}

/**
 * A pillar of soft golden light over a chest: a hot core, a gold sheath fading out sideways and toward the top, bright
 * bands and motes rising through it. Upright, blend, 16 x 64, a seamless 8-frame loop. Pivot: its foot.
 */
export function chestBeam(w = 16, h = 64, frames = 8) {
  const out = [], period = 16, r = rng(83), c = (w - 1) / 2;
  const motes = Array.from({ length: 4 }, (_, i) => ({ x: r.int(5, 10), y0: i * (period / 1) + r.int(0, 6) }));
  for (let f = 0; f < frames; f++) {
    const ph = f / frames, img = new Img(w, h);
    for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
      const dx = Math.abs(x - c), up = (h - 1 - y) / (h - 1); // up: 0 at the foot, 1 at the top
      const fade = smooth(1, 0.45, up) * (0.8 + 0.2 * smooth(0, 0.1, up));
      const band = 0.5 + 0.5 * Math.sin(((y + ph * period) / period) * TAU); // rising bands
      const core = dx < 1 ? 1 : dx < 2.5 ? 0.75 : dx < 4.5 ? 0.42 : dx < 6.5 ? 0.18 : 0;
      const a = core * fade * (0.75 + 0.25 * band);
      if (a <= 0.02) continue;
      const tone = dx < 1 ? BEAM[0] : dx < 2.5 ? BEAM[1] : dx < 4.5 ? BEAM[2] : BEAM[3];
      const px = soft(tone, a, x, y, 6);
      if (px) img.px(x, y, px);
    }
    // Motes rise one period per loop and wrap round the pillar's height.
    for (const m of motes) for (let k = 0; k < h; k += 32) {
      const y = h - 1 - ((m.y0 + k + ph * period * 2) % h);
      if (y < 6) continue;
      img.px(m.x, y, col(GOLD[0], 230));
    }
    // A small flare where it meets the ground.
    for (let x = 2; x < w - 2; x++) { const a = 1 - Math.abs(x - c) / (c - 1); const px = soft(BEAM[1], a * 0.8, x, h - 1, 4); if (px) img.px(x, h - 1, px); }
    out.push(img);
  }
  return { frames: out, pivot: [w / 2, h - 1], fps: 10, loop: true };
}

/**
 * The boss slam's shockwave, drawn flat: a white-hot flash, a ring of dust and rock rushing out and thinning, cracks
 * in the ground that glow then fade, chips of stone flung outward. 80 px, blend, a 12-frame one-shot.
 */
export function slamImpact(size = 80, frames = 12) {
  const out = [], c = (size - 1) / 2, R = size / 2 - 2, r = rng(97);
  const cracks = Array.from({ length: 7 }, (_, i) => {
    let a = (i / 7) * TAU + r.range(-0.25, 0.25), x = 0, y = 0;
    const pts = [[0, 0]], len = r.range(R * 0.45, R * 0.75);
    while (Math.hypot(x, y) < len) { a += r.range(-0.4, 0.4); x += Math.cos(a) * 2; y += Math.sin(a) * 2; pts.push([x, y]); }
    return pts;
  });
  const chips = Array.from({ length: 22 }, () => ({ a: r.range(0, TAU), v: r.range(0.55, 1.05), c: r.pick([0, 1, 2]) }));
  const DUST = ["#d8c8b0", "#a8957e", "#7a6a5e", "#4e4450"], HOT = ["#ffffff", "#fff0b4", "#ffc764", "#e8893a"];
  for (let f = 0; f < frames; f++) {
    const t = f / (frames - 1), img = new Img(size, size);
    const ringR = 5 + (R - 5) * (1 - Math.pow(1 - t, 2.2)), thick = Math.max(1, 6 * (1 - t) + 0.6), life = 1 - t;
    // Cracks first: they glow hot for a few frames, then cool to dark lines and fade.
    if (f > 0) for (const pts of cracks) for (let i = 0; i < pts.length - 1; i++) {
      const reach = Math.hypot(pts[i][0], pts[i][1]);
      if (reach > ringR) break;
      const hue = f < 3 ? HOT[2 + (i > 4 ? 1 : 0)] : f < 6 ? HOT[3] : "#2a1e24";
      const alpha = f < 6 ? 230 : Math.round(200 * (1 - (f - 6) / (frames - 6)));
      img.line(c + pts[i][0], c + pts[i][1], c + pts[i + 1][0], c + pts[i + 1][1], col(hue, alpha));
    }
    for (let y = 0; y < size; y++) for (let x = 0; x < size; x++) {
      const d = Math.hypot(x - c, y - c), e = Math.abs(d - ringR);
      if (f === 0) { // the flash
        if (d < 9) img.px(x, y, d < 4 ? HOT[0] : d < 7 ? HOT[1] : col(HOT[2], 180));
        continue;
      }
      if (e < thick) {
        const k = e / thick, inner = d < ringR;
        const tone = t < 0.3 ? (k < 0.4 ? HOT[1] : inner ? HOT[2] : DUST[0]) : k < 0.35 ? DUST[0] : inner ? DUST[1] : DUST[2];
        const px = soft(tone, (1 - k * 0.6) * (0.35 + 0.65 * life), x, y, 6);
        if (px) img.px(x, y, px);
      } else if (d < ringR && !img.alpha(x, y)) { // dust settling inside the ring
        const px = soft(DUST[3], 0.28 * life * (0.4 + 0.6 * d / ringR), x, y, 4);
        if (px) img.px(x, y, px);
      }
    }
    if (f > 0) for (const ch of chips) {
      const d = ringR * ch.v + 2;
      if (d > R + 1 || life < 0.15) continue;
      img.px(c + Math.cos(ch.a) * d, c + Math.sin(ch.a) * d, col(["#8b92a7", "#676e84", "#c9bfa6"][ch.c], 240));
    }
    out.push(img);
  }
  return { frames: out, pivot: [size / 2, size / 2], fps: 20, loop: false };
}
