// The floor's part of the effects drawn standing up (0.0.7). pixelfx draws an effect side-on, its floor squashed into
// a thin band at the bottom of the canvas; standing up to Hordebreak's camera, that band reads as a card facing it.
// build.mjs cuts the band off those sheets (floorCut) and these sheets put the floor back, drawn top-down (true
// circles) to lie flat on the ground, where the camera foreshortens them like any other ground mark. Each runs on its
// standing sheet's clock: the same effect seconds, the same speed, frame for frame, at the same pixel scale.
// Each function returns { frames: [Img], pivot: [x, y] (y down), fps, loop }.

import { Img, bayer, col, rng, tileNoise } from "./img.mjs";

const TAU = Math.PI * 2;
const clamp01 = (v) => Math.max(0, Math.min(1, v));
const smooth = (a, b, v) => { const t = clamp01((v - a) / (b - a)); return t * t * (3 - 2 * t); };
const outCubic = (t) => 1 - Math.pow(1 - clamp01(t), 3);
/** A colour at an alpha in 0..1, stepped with ordered dither so it stays hard-edged pixel art. */
const soft = (c, a, x, y, steps = 6) => {
  const v = clamp01(a) * steps, i = Math.floor(v), k = v - i > bayer(x, y) ? i + 1 : i;
  return k <= 0 ? null : col(c, Math.round((k / steps) * 255));
};
/** Frames for an effect of `duration` effect-seconds played `speed` times faster at `fps`: f -> effect time. */
const clock = (duration, speed, fps) => Array.from({ length: Math.round((duration * fps) / speed) + 1 }, (_, f) => (f / fps) * speed);

const HEAT = ["#ffffff", "#fff3a6", "#ffe26b", "#ffc23d", "#ff8a2a", "#f2561d", "#c9281f", "#4a1712"]; // white-hot .. ember
const SOOT = ["#0d0a12", "#17121d", "#241c2a"];
const heat = (T) => HEAT[Math.min(HEAT.length - 1, Math.max(0, Math.floor((1 - clamp01(T)) * (HEAT.length - 1))))];

/** Lichtenberg cracks from the centre: branches of points [x, y, distance along]. */
function cracks(r, count, reach) {
  const out = [];
  const grow = (x, y, a, len, w, d, depth) => {
    const pts = [[x, y, d]];
    for (let s = 0; s < len; s += 1.2) {
      a += r.range(-0.32, 0.32);
      x += Math.cos(a) * 1.2;
      y += Math.sin(a) * 1.2;
      d += 1.2;
      pts.push([x, y, d]);
      if (depth < 2 && s > 4 && r.chance(0.07)) grow(x, y, a + (r.chance(0.5) ? 1 : -1) * r.range(0.5, 1.1), (len - s) * r.range(0.3, 0.6), w * 0.6, d, depth + 1);
    }
    out.push({ pts, w });
  };
  for (let i = 0; i < count; i++) grow(0, 0, (i / count) * TAU + r.range(-0.3, 0.3), reach * r.range(0.6, 1), 1, 0, 0);
  return out;
}

/** A scorch: soot with a ragged edge, white-hot at first, cooling through the fire ramp. */
function scorch(img, c, R, t, cool, fade, seed) {
  if (fade <= 0) return;
  for (let y = -R - 2; y <= R + 2; y++) for (let x = -R - 2; x <= R + 2; x++) {
    const d = Math.hypot(x, y) / R, n = ((Math.sin(x * 12.9898 + y * 78.233 + seed) * 43758.5453) % 1 + 1) % 1;
    if (d > 1 - n * 0.18) continue;
    const T = Math.pow(clamp01(1 - t / cool), 1.4) * (1.25 - d) - n * 0.35;
    const px = T > 0.06 ? soft(heat(T), fade, c + x, c + y) : soft(d < 0.55 ? SOOT[0] : SOOT[1], fade * (d < 0.85 ? 0.9 : 0.9 * (1 - d) / 0.15), c + x, c + y);
    if (px) img.px(c + x, c + y, px);
  }
}

/** A flat ring of radius `r` and width `w` (pixels), soft at its edges. */
function ring(img, c, r, w, colour, alpha) {
  if (alpha <= 0.01 || r <= 0) return;
  const R = Math.ceil(r + w + 1);
  for (let y = -R; y <= R; y++) for (let x = -R; x <= R; x++) {
    const e = Math.abs(Math.hypot(x, y) - r) / Math.max(0.5, w);
    if (e > 1) continue;
    const px = soft(colour, alpha * (1 - e * e), c + x, c + y);
    if (px) img.px(c + x, c + y, px);
  }
}

/**
 * Lightning strike's floor (pixelfx lightning/lightning-strike at speed 1.6): a sigil charges on the ground (a turning
 * ring of dashes at 28 px, crosshair ticks, an inner ring at 14, a beating heart); the bolt lands at 0.76 s of effect
 * time, white-hot; cracks race out to 52 px along Lichtenberg branches, glow and cool to soot; a scorch of 12 px; all
 * gone by 2.95 s. `skip` drops effect time from the start: the game skips to the landing (0.8 s), and with the charge
 * skipped the sigil is not drawn at all; the floor is the touch, the cracks and the scorch.
 */
export function strikeGround({ speed = 1.6, fps = 30, skip = 0 } = {}) {
  const C = ["#141040", "#24287a", "#3448c0", "#4a78e8", "#6aa8ff", "#9ad4ff", "#d8f2ff", "#ffffff"];
  const S1 = 0.76, RX = 28, REACH = 52, size = 2 * REACH + 12, c = (size - 1) / 2, r = rng(0x5a17);
  const tree = cracks(r, 6, REACH);
  // skip: effect time dropped from the start, the same as the bolt's sheet, so the two stay on one clock
  const frames = clock(3, speed, fps).filter((t) => t >= skip - 1e-6).map((t) => {
    const img = new Img(size, size), k = Math.pow(clamp01(t / S1), 1.5), burnt = t > S1 ? t - S1 : -1;
    // the sigil: drawn in from the front, charging brighter; white on the strike, then burnt away. Left out when the
    // charge is skipped: it would read as a warning circle that comes after the hit
    if (burnt < 0.45 && skip <= S1) {
      const a0 = burnt < 0.07 ? 1 : 1 - (burnt - 0.07) / 0.38, hot = burnt >= 0 && burnt < 0.07, reveal = clamp01(t / 0.22), spin = t * 0.8;
      for (let i = 0; i < 22; i++) {
        const a = (i / 22) * TAU + spin;
        if ((i + 0.5) / 22 > reveal) continue;
        for (const da of [0, 0.06, 0.12]) {
          const x = c + Math.cos(a + da) * RX, y = c + Math.sin(a + da) * RX;
          const px = soft(hot ? C[7] : k > 0.7 ? C[6] : C[5], a0, x, y, 4);
          if (px) img.px(x, y, px);
        }
      }
      if (reveal >= 1) for (let j = 0; j < 4; j++) {
        const a = -spin * 0.5 + (j * TAU) / 4 + Math.PI / 4;
        for (let s = RX - 5; s <= RX + 5; s += 0.5) {
          const px = soft(hot ? C[7] : C[6], a0, c + Math.cos(a) * s, c + Math.sin(a) * s, 4);
          if (px) img.px(c + Math.cos(a) * s, c + Math.sin(a) * s, px);
        }
      }
      if (t > 0.3) ring(img, c, 14, 0.7, hot ? C[7] : C[4], a0 * clamp01((t - 0.3) / 0.12));
      if (burnt < 0) {
        const pulse = 0.6 + 0.4 * Math.sin(t * (10 + 30 * k));
        for (let y = -4; y <= 4; y++) for (let x = -4; x <= 4; x++) {
          const d = Math.hypot(x, y) / 4;
          if (d > 1) continue;
          const px = soft(d < 0.35 ? C[7] : C[5], (0.3 + 0.6 * k * pulse) * (1 - d * 0.6), c + x, c + y, 4);
          if (px) img.px(c + x, c + y, px);
        }
      }
    }
    if (burnt >= 0) {
      const fade = 1 - smooth(2.3, 2.95, t), front = REACH * outCubic(burnt / 0.35), T0 = Math.pow(clamp01(1 - burnt / 1.6), 1.4);
      scorch(img, c, 12, burnt, 1.6, fade, 3);
      for (const br of tree) for (const [x, y, d] of br.pts) {
        if (d > front) break;
        const q = d / REACH, fresh = d > front - 6 && front < REACH;
        const T = T0 * (1.15 - q) * (br.w < 1 ? 0.8 : 1);
        const colour = fresh || burnt < 0.08 ? (q < 0.5 ? C[7] : C[6]) : T > 0.12 ? heat(T) : SOOT[1];
        img.px(c + x + 0.6, c + y + 0.6, col(SOOT[0], Math.round(200 * fade)));
        const px = soft(colour, fade, c + x, c + y, 4);
        if (px) img.px(c + x, c + y, px);
      }
      if (burnt < 0.06) for (let y = -10; y <= 10; y++) for (let x = -10; x <= 10; x++) { // the bolt's white-hot touch
        const d = Math.hypot(x, y);
        if (d <= 10) img.px(c + x, c + y, d < 5 ? C[7] : d < 8 ? C[6] : col(C[5], 200));
      }
    }
    return img;
  });
  return { frames, pivot: [size / 2, size / 2], fps, loop: false };
}

/**
 * The fire blast's floor (pixelfx explosions/small-explosion, size 0.8, speed 2.4): a white-hot splash, a shock ring
 * racing out to 39 px in 0.34 s of effect time, a ring of dust rolling out and thinning, a scorch of 18 px that cools
 * over 2.2 s, and burning brands landing round it that smoulder out; gone by 5.2 s.
 */
export function blastGround({ speed = 2.4, fps = 30, size: S = 0.8 } = {}) {
  const RAD = 18 * S, R = Math.round(22 * S), reach = RAD * 2.7, size = Math.ceil(2 * (reach + 6)), c = (size - 1) / 2, r = rng(0xb1a5);
  const DUST = ["#8a7e94", "#6c6276", "#4e4658"];
  const brands = Array.from({ length: 9 }, () => {
    const a = r.range(0, TAU), d = r.range(R * 0.9, reach * 0.85);
    return { x: Math.cos(a) * d, y: Math.sin(a) * d, land: r.range(0.35, 0.9), life: r.range(1.2, 2.2), big: r.chance(0.4) };
  });
  const frames = clock(5.4, speed, fps).map((t) => {
    const img = new Img(size, size), fade = 1 - smooth(4.2, 5.2, t);
    // dust rolling out along the floor
    const dr = reach * 0.95 * outCubic(t / 1.4), da = 0.45 * (1 - smooth(0.3, 2.2, t));
    ring(img, c, dr, 4 + 3 * clamp01(t / 1.4), DUST[1], da);
    scorch(img, c, R, t, 1.2 + RAD / 14, fade, 7);
    // the shock ring and the smaller, quicker one inside it
    if (t < 0.34) ring(img, c, RAD * 0.45 + (reach - RAD * 0.45) * outCubic(t / 0.34), 3 * (1 - t / 0.34) + 0.6, HEAT[2], Math.min(1, (1 - t / 0.34) * 1.6));
    if (t < 0.22) ring(img, c, RAD * 0.3 + (RAD * 1.6 - RAD * 0.3) * outCubic(t / 0.22), 1.8 * (1 - t / 0.22) + 0.5, HEAT[4], Math.min(1, (1 - t / 0.22) * 1.6));
    for (const b of brands) {                                    // brands that land and smoulder
      const age = t - b.land;
      if (age < 0 || age > b.life) continue;
      const T = 1 - age / b.life, colour = heat(0.35 + 0.6 * T), x = c + b.x, y = c + b.y;
      img.px(x, y, col(colour, 240));
      if (b.big) { img.px(x + 1, y, col(heat(0.25 + 0.5 * T), 220)); img.px(x, y + 1, col(SOOT[1], 200)); }
    }
    if (t < 0.06) for (let y = -RAD; y <= RAD; y++) for (let x = -RAD; x <= RAD; x++) { // the splash
      const d = Math.hypot(x, y) / RAD;
      if (d <= 1) img.px(c + x, c + y, d < 0.45 ? HEAT[0] : d < 0.75 ? HEAT[1] : col(HEAT[2], 200));
    }
    return img;
  });
  return { frames, pivot: [size / 2, size / 2], fps, loop: false };
}

/**
 * The boss death's floor (pixelfx shadow/dark-explosion, speed 1.2): the blast hangs 54 px up, so its shock meets the
 * floor as a flat violet ring once it is wider than that, racing out to 89 px; smoke rolls out under it; a void stain
 * spreads where it burst and shards land round it and dissolve into wisps; gone by 3.6 s.
 */
export function voidGround({ speed = 1.2, fps = 30 } = {}) {
  const C = ["#0a0612", "#1e0f33", "#3a1a5e", "#5c2a8a", "#8a4ac0", "#b88ae8", "#e8d8ff", "#ffffff"];
  const SMOKE = "#5d5468", Y = 54, REL = 0.52, reach = Math.sqrt(104 * 104 - Y * Y), size = Math.ceil(2 * (reach + 8)), c = (size - 1) / 2;
  const r = rng(0xd0e7);
  const shards = Array.from({ length: 14 }, () => {
    const a = r.range(0, TAU), d = r.range(18, reach * 0.8);
    return { x: Math.cos(a) * d, y: Math.sin(a) * d, a: r.range(0, TAU), land: REL + r.range(0.3, 0.9), life: r.range(1.1, 1.9), len: r.int(2, 4) };
  });
  const shock = (t, delay, r1, life, th) => {
    const age = t - REL - delay;
    if (age < 0 || age > life) return null;
    const q = 1 - age / life, rr = 16 + (r1 - 16) * (1 - q * q * q);
    return rr > Y ? { rf: Math.sqrt(rr * rr - Y * Y), th: Math.max(1, th * q), a: Math.min(1, q * 1.5) } : null;
  };
  const frames = clock(3.8, speed, fps).map((t) => {
    const img = new Img(size, size), age = t - REL;
    if (age > 0) {
      // the void stain where it burst, and smoke rolling out under the ring
      const stain = 26 * outCubic(age / 0.5), sa = 0.7 * (1 - smooth(1.6, 3.4, t));
      for (let y = -stain; y <= stain; y++) for (let x = -stain; x <= stain; x++) {
        const d = Math.hypot(x, y) / stain;
        if (d > 1) continue;
        const px = soft(d < 0.5 ? C[0] : C[1], sa * (1 - d * d), c + x, c + y, 5);
        if (px) img.px(c + x, c + y, px);
      }
      ring(img, c, reach * 0.95 * outCubic(age / 1.3), 5 + 4 * clamp01(age / 1.3), SMOKE, 0.5 * (1 - smooth(0.4, 2.2, age)));
      for (const [delay, r1, life, th] of [[0, 104, 0.46, 3.6], [0.02, 62, 0.3, 1.6]]) {
        const s = shock(t, delay, r1, life, th);
        if (s) { ring(img, c, s.rf, s.th + 1.5, C[4], s.a * 0.6); ring(img, c, s.rf, s.th * 0.6, C[6], s.a); }
      }
      for (const sh of shards) {                                 // shards lying flat, then thinning to nothing
        const sa2 = t - sh.land;
        if (sa2 < 0 || sa2 > sh.life) continue;
        const k = 1 - sa2 / sh.life;
        for (let i = 0; i < sh.len; i++) {
          const px = soft(i === 0 ? C[5] : C[3], k, c + sh.x + Math.cos(sh.a) * i, c + sh.y + Math.sin(sh.a) * i, 4);
          if (px) img.px(c + sh.x + Math.cos(sh.a) * i, c + sh.y + Math.sin(sh.a) * i, px);
        }
      }
    }
    return img;
  });
  return { frames, pivot: [size / 2, size / 2], fps, loop: false };
}

/**
 * The level-up's floor (pixelfx ui/level-up): gold streaks pour in along the ground to the hero's feet, a plate of
 * light opens under them as the pillar bursts up at 0.28 s, a ring of light races out, and the plate fades as the
 * pillar lifts off (1.02 to 1.54 s).
 */
export function levelUpGround({ speed = 1, fps = 30 } = {}) {
  const C = ["#2a1405", "#5c3008", "#9a5a0e", "#d48e18", "#f5b92c", "#ffde5e", "#fff4bc", "#ffffff"];
  const REL = 0.28, RET = 1.02, GONE = 1.34, size = 104, c = (size - 1) / 2, r = rng(0x1e7e);
  const streaks = Array.from({ length: 10 }, (_, i) => ({ a: (i / 10) * TAU + r.range(-0.2, 0.2), from: r.range(36, 48), at: r.range(0, 0.12) }));
  const frames = clock(3.2, speed, fps).map((t) => {
    const img = new Img(size, size);
    for (const s of streaks) {                                   // the gathering, along the floor
      const u = (t - s.at) / (REL - s.at);
      if (u < 0 || u > 1) continue;
      const head = s.from * (1 - u * u);
      for (let k = 0; k < 7; k++) {
        const d = head + k * 1.2;
        if (d > s.from) break;
        const x = c + Math.cos(s.a) * d, y = c + Math.sin(s.a) * d;
        img.px(x, y, col(k === 0 ? C[7] : k < 3 ? C[6] : C[5], Math.round(255 * (1 - k / 7))));
      }
    }
    const k = t < REL ? 0.55 * smooth(0.05, REL, t) : 1 - smooth(RET - 0.1, GONE + 0.2, t);
    if (k > 0.02) {                                              // the plate of light the pillar stands on
      const rx = 9 + 9 * k + Math.sin(t * 9);
      for (let y = -rx; y <= rx; y++) for (let x = -rx; x <= rx; x++) {
        const d = Math.hypot(x, y) / rx;
        if (d > 1) continue;
        const u = d / Math.max(0.05, k), colour = u < 0.3 ? C[7] : u < 0.55 ? C[6] : u < 0.8 ? C[5] : C[4];
        const px = soft(colour, d < 0.6 * k ? 1 : k * (1 - d) * 2.2, c + x, c + y);
        if (px) img.px(c + x, c + y, px);
      }
    }
    const age = t - REL;                                         // a ring of light racing out on the release
    if (age >= 0 && age < 0.5) ring(img, c, 10 + 38 * outCubic(age / 0.5), 2.2 * (1 - age / 0.5) + 0.6, C[5], 1 - age / 0.5);
    return img;
  });
  return { frames, pivot: [size / 2, size / 2], fps, loop: false };
}

/**
 * The poison cloud's floor (0.1): the miasma lying on the ground, drawn top-down as a true circle under the standing
 * cloud (pixelfx nature/poison-cloud, spread 0.5, its floor band cut off). A pool of gas lit yellow-green from within,
 * thinning to violet at a ragged edge that breathes in and out; three arms of brighter gas turn a third of a circle each
 * loop, waves of it roll outward, and bubbles dome and pop on it. Loops on the standing cloud's clock (4 s at 30 fps).
 * The frame is wider than the standing sheet (140 px to its 113), so at one pixel scale the cloud stands inside the pool;
 * the game sizes the frame to the zone's diameter, so the pool's edge (about 62 px) sits just inside the damage area.
 */
export function cloudGround({ fps = 30, duration = 4 } = {}) {
  const C = ["#0e0816", "#24123a", "#3e2056", "#5a3a62", "#6a6a3a", "#96aa30", "#cce040", "#f4ffa0"];
  const size = 140, c = (size - 1) / 2, R = 62, P = 64, r = rng(0xc10d);
  // seamless in angle (x) and in time (y): the edge breathes and loops; a still, grainy texture for the gas
  const edgeN = tileNoise(0xed9e, P, 8), grain = tileNoise(0x9a17, size, 14);
  const bubbles = Array.from({ length: 9 }, () => {
    const a = r.range(0, TAU), d = r.range(6, R * 0.72);
    return { x: Math.cos(a) * d, y: Math.sin(a) * d, born: r.range(0, duration), life: r.range(0.6, 1.1), big: r.range(1.6, 2.8) };
  });
  const frames = Array.from({ length: Math.round(duration * fps) }, (_, f) => {
    const t = f / fps, ph = t / duration, img = new Img(size, size), pulse = 0.88 + 0.12 * Math.sin(TAU * ph * 2);
    for (let y = 0; y < size; y++) for (let x = 0; x < size; x++) {
      const dx = x - c, dy = y - c, d = Math.hypot(dx, dy), th = Math.atan2(dy, dx);
      const u = ((th / TAU) % 1 + 1) % 1, rim = R * (0.84 + 0.16 * edgeN(u * P, ph * P));
      if (d > rim + 1.5) continue;
      const q = d / rim, body = 1 - smooth(0.45, 1, q), hub = smooth(4, 22, d);
      const arms = 0.5 + 0.5 * Math.cos(3 * (th - TAU * ph / 3) + d * 0.11);           // three arms, a third of a turn a loop
      const waves = 0.5 + 0.5 * Math.sin(d * 0.2 - TAU * ph * 2);                         // two waves rolling out a loop
      const dens = body * (0.42 + hub * (0.3 * arms - 0.08) + 0.12 * waves + 0.22 * (grain(x, y) - 0.5));
      if (dens < 0.06) continue;
      const L = dens * (1.05 - 0.7 * q) * pulse;                                           // lit from within, low down
      const colour = L > 0.72 ? C[7] : L > 0.56 ? C[6] : L > 0.4 ? C[5] : L > 0.28 ? C[4] : L > 0.17 ? C[3] : C[2];
      const px = soft(colour, Math.min(0.72, 0.12 + dens * 0.85), x, y);
      if (px) img.px(x, y, px);
    }
    for (const b of bubbles) {                                                             // bubbles dome, then pop
      const age = ((t - b.born) % duration + duration) % duration;
      if (age > b.life) continue;
      const k = age / b.life, bx = c + b.x, by = c + b.y;
      if (k < 0.82) {
        const rr = 0.8 + b.big * (k / 0.82);
        for (let y = -3; y <= 3; y++) for (let x = -3; x <= 3; x++) {
          const e = Math.hypot(x, y);
          if (e > rr + 0.3) continue;
          img.px(bx + x, by + y, e > rr - 0.9 ? C[6] : x < 0 && y < 0 && e < rr * 0.6 ? C[7] : C[5]);
        }
      } else popRing(img, bx, by, b.big + 2 * (k - 0.82) / 0.18, C[7], 1 - (k - 0.82) / 0.18);
    }
    return img;
  });
  return { frames, pivot: [size / 2, size / 2], fps, loop: true };
}

/** A bubble's pop: a thin ring of specks round (x, y), thinning out. */
function popRing(img, x, y, rr, colour, alpha) {
  for (let i = 0; i < 8; i++) {
    const a = (i / 8) * TAU, px = soft(colour, alpha, x + Math.cos(a) * rr, y + Math.sin(a) * rr, 4);
    if (px) img.px(x + Math.cos(a) * rr, y + Math.sin(a) * rr, px);
  }
}

const outBack = (x, s) => 1 + (s + 1) * Math.pow(x - 1, 3) + s * Math.pow(x - 1, 2);

/**
 * The boss portal's floor (0.1): pixelfx spawn/spawn-portal at speed 1.2 draws its rift side-on, an ellipse that read
 * as a sliver once laid flat, so build.mjs cuts it off the standing sheet (the smoke, sparks and wisps that rise) and
 * this draws the rift top-down, a true circle, on the same clock: it tears open past round (0.3 s of effect time),
 * swirls with three arms of light spiralling into a void, swells at the burst (1.0 s) with a shock ring racing out
 * along the floor, whips round as it shuts (1.9 s) and collapses with a pop (2.22 s), leaving a stain that fades.
 */
export function portalGround({ speed = 1.2, fps = 30 } = {}) {
  const C = ["#12081f", "#2a0f4d", "#481b8c", "#7330d0", "#a35cff", "#cf9bff", "#f1dcff", "#ffffff"];
  const OPEN = 0.3, BURST = 1.0, SHUT = 1.9, POP = 2.22, RX = 28, size = 2 * Math.ceil(RX * 2.6) + 4, c = (size - 1) / 2;
  const radius = (t) => {
    if (t < OPEN) return RX * outBack(clamp01(t / OPEN), 2.2);
    if (t < SHUT) return RX * (1 + 0.035 * Math.sin(t * 9) + 0.1 * Math.exp(-((t - BURST - 0.05) ** 2) / 0.006));
    const k = clamp01((t - SHUT) / (POP - SHUT));
    return RX * (k < 0.35 ? 1 + 0.1 * Math.sin((k / 0.35) * Math.PI * 0.5) : 1.1 * (1 - Math.pow((k - 0.35) / 0.65, 1.6)));
  };
  const spinAt = (t) => t * 2.4 + 1.5 * smooth(BURST - 0.1, BURST + 0.3, t) + 10 * Math.pow(clamp01((t - SHUT) / (POP - SHUT)), 2.2);
  const frames = clock(3.8, speed, fps).map((t) => {
    const img = new Img(size, size), rx = radius(t), spin = spinAt(t), heat = 1 + 0.6 * Math.exp(-((t - BURST) ** 2) / 0.01);
    // the stain it leaves, fading after the pop
    if (t > 0.1) {
      const sa = 0.55 * smooth(0.05, 0.4, t) * (1 - smooth(POP, 3.4, t)), sr = RX * 1.25;
      for (let y = -sr; y <= sr; y++) for (let x = -sr; x <= sr; x++) {
        const d = Math.hypot(x, y) / sr;
        if (d > 1) continue;
        const px = soft(d < 0.6 ? C[0] : C[1], sa * (1 - d * d), c + x, c + y, 5);
        if (px) img.px(c + x, c + y, px);
      }
    }
    portalDisc(img, c, c, rx, spin, heat, C, Math.sin(spin * 0.6));
    // the shock ring at the burst, along the floor, and a quicker white one at the pop
    const sk = (t - BURST) / 0.45;
    if (sk >= 0 && sk < 1) ring(img, c, RX * (1.05 + 1.5 * outCubic(sk)), 2.4 * (1 - sk) + 0.6, sk < 0.2 ? C[7] : C[5], 1.1 - sk);
    const pk = (t - POP) / 0.25;
    if (pk >= 0 && pk < 1) ring(img, c, 4 + 22 * outCubic(pk), 1.6 * (1 - pk) + 0.5, C[7], 1 - pk);
    return img;
  });
  return { frames, pivot: [size / 2, size / 2], fps, loop: false };
}

/**
 * A portal seen from above at (cx, cy), radius `rx`: a ragged lip of light with a dark cut outside it, the inner wall
 * lit and falling into a void, three arms of light spiralling down into it. `C` is an 8-step ramp, dark to white;
 * `wobble` in -1..1 shifts the lip's raggedness (pass a loop-periodic value for a loop).
 */
export function portalDisc(img, cx, cy, rx, spin, heat, C, wobble = 0) {
  if (rx < 1) return;
  const lipAt = (th) => 1 + 0.05 * Math.sin(th * 3 + spin * 0.6 + wobble) + 0.035 * Math.sin(th * 8 - spin * 1.3);
  const R = Math.ceil(rx * 1.2 + 3);
  for (let y = -R; y <= R; y++) for (let x = -R; x <= R; x++) {
    const d = Math.hypot(x, y), th = Math.atan2(y, x), l = rx * lipAt(th), w = d / l;
    if (w > 1.06) continue;
    const colour = w > 1 ? C[1] : w > 0.9 ? C[2] : w > 0.74 ? C[1] : w > 0.5 ? C[0] : "#06030b";
    img.px(cx + x, cy + y, colour);
  }
  const n = Math.max(40, Math.round(rx * 6));
  for (let i = 0; i < 3; i++)
    for (let j = 0; j <= n; j++) {
      const q = 0.14 + 0.82 * (j / n), th = spin + (i * TAU) / 3 - 2.3 * Math.log(q), l = rx * lipAt(th) * q;
      const colour = q > 0.8 ? (heat > 1.1 ? C[7] : C[6]) : q > 0.55 ? C[5] : q > 0.32 ? C[4] : C[3];
      img.px(cx + Math.cos(th) * l, cy + Math.sin(th) * l, col(colour, Math.round(255 * Math.min(1, q / 0.3))));
      if (q > 0.4 && j % 2 === 0) img.px(cx + Math.cos(th - 0.32) * l * 0.94, cy + Math.sin(th - 0.32) * l * 0.94, q > 0.7 ? C[4] : C[3]);
    }
  const m = Math.ceil(rx * 8);
  for (let j = 0; j < m; j++) {                                  // the lip: a ragged ring of white-hot light
    const th = (j / m) * TAU, l = rx * lipAt(th), f = Math.sin(th * 9 + spin * 3) * Math.cos(th * 5 - spin);
    img.px(cx + Math.cos(th) * l, cy + Math.sin(th) * l, f > -0.3 || heat > 1.1 ? C[7] : C[6]);
  }
}
