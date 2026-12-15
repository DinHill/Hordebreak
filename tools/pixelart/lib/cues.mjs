// Gameplay cues drawn in code: the elite's ground ring, the boss's attack warnings, the fog banks, the chest's beam of
// light and the boss slam's shockwave. Flat ones are drawn top-down (true circles): the camera foreshortens them.
// Soft shapes use stepped, dithered alpha (like graveyard.mjs lightPool) so they stay pixel art under blending.
// Each function returns { frames: [Img], pivot: [x, y] (y down), fps, loop }.

import { Img, bayer, col, rng } from "./img.mjs";
import { CUE_ELITE, CUE_WARN, CUE_EMBER, CUE_KEEPER, GOLD, BEAM } from "./palette.mjs";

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
 * An ash storm's ember mark (0.0.7, GDD: Weather system): where an ember will land. Unlike a boss warning it has a
 * solid pale amber rim (no dashes), a cross at its heart, and an ash-dark fill with glowing specks that flicker, so
 * it never reads as a boss attack. 48 px, flat, blend, a seamless 8-frame loop.
 */
export function emberMark(size = 48, frames = 8) {
  const out = [], c = (size - 1) / 2, R = size / 2 - 1;
  const r0 = rng(0xe3b3);
  const specks = Array.from({ length: 14 }, () => {
    const a = r0() * TAU, d = Math.sqrt(r0()) * (R - 5);
    return [Math.round(c + Math.cos(a) * d), Math.round(c + Math.sin(a) * d), Math.floor(r0() * frames)];
  });
  for (let f = 0; f < frames; f++) {
    const ph = f / frames, pulse = 0.5 - 0.5 * Math.cos(ph * TAU), img = new Img(size, size);
    for (let y = 0; y < size; y++) for (let x = 0; x < size; x++) {
      const dx = x - c, dy = y - c, r = Math.hypot(dx, dy), e = R - r;
      if (e < -0.5) continue;
      if (e < 1) img.px(x, y, CUE_EMBER.rim[0]);
      else if (e < 2.2) img.px(x, y, CUE_EMBER.rim[1]);
      else if (e < 3.2) img.px(x, y, col(CUE_EMBER.rim[2], 160));
      else if ((Math.abs(dx) < 0.6 || Math.abs(dy) < 0.6) && r < R * 0.32) img.px(x, y, col(CUE_EMBER.rim[1], Math.round(150 + 80 * pulse)));
      else {
        const a = (0.2 + 0.18 * pulse) * (0.5 + 0.5 * smooth(R * 0.8, 3, e));
        const px = soft(e < 7 ? CUE_EMBER.fill[0] : CUE_EMBER.fill[1], a, x, y, 8);
        if (px) img.px(x, y, px);
      }
    }
    // Each speck glows for two frames of the loop, at its own moment.
    for (const [sx, sy, at] of specks) {
      const k = (f - at + frames) % frames;
      if (k === 0) img.px(sx, sy, CUE_EMBER.speck[0]);
      else if (k === 1) img.px(sx, sy, col(CUE_EMBER.speck[1], 200));
    }
    out.push(img);
  }
  return { frames: out, pivot: [size / 2, size / 2], fps: 10, loop: true };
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

/**
 * An ash storm ember landing (0.0.7), lying on the ground: a white-hot splash, then a ring of fire licking outward to
 * the ember's reach while flaming droplets scatter past it, cooling from gold through orange to a dull red glow that
 * fades. Gold and orange like the ember's mark, never the boss's red warning. 64 px (1.33 units across the radius at
 * scale 1), flat, blend, 12 frames played once at 20 fps.
 */
export function emberImpact(size = 64, frames = 12) {
  const out = [], c = (size - 1) / 2, R = size / 2 - 3, r = rng(0xe3b7);
  const HOT = ["#ffffff", "#fff4c8", "#ffd27a", "#ffa040", "#f06a28", "#c03a1c", "#7a2414"];
  const licks = Array.from({ length: 11 }, (_, i) => ({ a: (i / 11) * TAU + r.range(-0.2, 0.2), len: r.range(0.18, 0.4) }));
  const drops = Array.from({ length: 16 }, () => ({ a: r.range(0, TAU), v: r.range(0.7, 1.15), big: r() < 0.35 }));
  for (let f = 0; f < frames; f++) {
    const t = f / (frames - 1), img = new Img(size, size), life = 1 - t;
    const ringR = 4 + (R * 0.82 - 4) * (1 - Math.pow(1 - t, 2.6));
    const heat = Math.min(6, Math.floor(t * 7.5));                   // 0 white .. 6 deep red, as the ring cools
    for (let y = 0; y < size; y++) for (let x = 0; x < size; x++) {
      const dx = x - c, dy = y - c, d = Math.hypot(dx, dy);
      if (f === 0) {                                                 // the splash: one white-hot frame
        if (d < 11) img.px(x, y, d < 5 ? HOT[0] : d < 8 ? HOT[1] : col(HOT[2], 200));
        continue;
      }
      // Flames lick out from the ring in tongues, longest early.
      const a = Math.atan2(dy, dx);
      let reach = ringR;
      for (const l of licks) {
        const da = Math.abs(((a - l.a + Math.PI * 3) % TAU) - Math.PI);
        if (da < 0.22) reach = Math.max(reach, ringR + R * l.len * (1 - da / 0.22) * Math.min(1, life * 1.6));
      }
      const band = Math.max(1.5, 5.5 * life);
      if (d <= reach && d >= ringR - band) {
        const k = clamp01((d - (ringR - band)) / Math.max(1, reach - (ringR - band)));
        const tone = HOT[Math.min(6, heat + Math.round(k * 2))];
        const px = soft(tone, (0.95 - k * 0.35) * (0.3 + 0.7 * life), x, y, 6);
        if (px) img.px(x, y, px);
      } else if (d < ringR - band) {                                 // burnt ground inside, still glowing faintly
        const px = soft(HOT[Math.min(6, heat + 2)], 0.35 * life * (0.3 + 0.7 * d / ringR), x, y, 5);
        if (px) img.px(x, y, px);
      }
    }
    if (f > 0) for (const dr of drops) {                             // burning droplets thrown past the ring
      const dd = ringR * dr.v + 3 * t;
      if (dd > R + 2 || life < 0.12) continue;
      const x = c + Math.cos(dr.a) * dd, y = c + Math.sin(dr.a) * dd, tone = HOT[Math.min(6, heat + 1)];
      img.px(x, y, col(tone, 240));
      if (dr.big) { img.px(x + 1, y, col(tone, 200)); img.px(x, y + 1, col(HOT[Math.min(6, heat + 2)], 180)); }
    }
    out.push(img);
  }
  return { frames: out, pivot: [size / 2, size / 2], fps: 20, loop: false };
}

/**
 * A keeper's trial ring (0.0.8, GDD: Graveyard keepers): the ground the hero must hold. A bright violet rim that drains
 * clockwise from the top like a clock, the spent part dim, eight rune ticks round it and a faint violet wash inside,
 * clearer at the heart. Not an animation: frame i is the ring with i / (frames - 1) of the trial spent, so the game picks
 * the frame from the trial's progress. 96 px, flat, blend.
 */
export function keeperRing(size = 96, frames = 32) {
  const out = [], c = (size - 1) / 2, R = size / 2 - 1.5, ticks = 8;
  for (let f = 0; f < frames; f++) {
    const spent = f / (frames - 1), img = new Img(size, size);
    for (let y = 0; y < size; y++) for (let x = 0; x < size; x++) {
      const dx = x - c, dy = y - c, r = Math.hypot(dx, dy), e = R - r;
      if (e < -0.5) continue;
      // u: 0 at the top, growing clockwise round to 1 (y down in the image, the camera's far side up).
      const u = ((Math.atan2(dx, -dy) / TAU) + 1) % 1;
      const live = u >= spent;
      const tick = Math.abs(((u * ticks) % 1) - 0.5) > 0.47;
      if (e < 1.2) img.px(x, y, live ? CUE_KEEPER.rim[0] : col(CUE_KEEPER.spent[0], 200));
      else if (e < 2.6) img.px(x, y, live ? CUE_KEEPER.rim[1] : col(CUE_KEEPER.spent[1], 170));
      else if (e < 3.6) img.px(x, y, col(live ? CUE_KEEPER.rim[2] : CUE_KEEPER.spent[1], live ? 170 : 90));
      else if (tick && e < 7) img.px(x, y, col(CUE_KEEPER.rim[2], live ? 200 : 90));
      else {
        const px = soft(e < 9 ? CUE_KEEPER.fill[0] : CUE_KEEPER.fill[1], 0.16 * smooth(R * 0.3, R - 4, r), x, y, 8);
        if (px) img.px(x, y, px);
      }
    }
    out.push(img);
  }
  return { frames: out, pivot: [size / 2, size / 2], fps: 1, loop: false };
}
