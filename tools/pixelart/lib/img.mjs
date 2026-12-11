// A tiny RGBA canvas for drawing pixel art in code: hard pixels, palette ramps, outlines, ordered dither.
// Colors are "#rrggbb" or "#rrggbbaa" strings or [r, g, b, a] arrays. Nothing here uses Math.random: pass an rng.

/** Seeded random numbers in [0, 1): the same seed draws the same art every build. */
export function rng(seed) {
  let a = seed >>> 0;
  const next = () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
  next.range = (lo, hi) => lo + next() * (hi - lo);
  next.int = (lo, hi) => Math.floor(lo + next() * (hi - lo + 1));
  next.pick = (list) => list[Math.floor(next() * list.length)];
  next.chance = (p) => next() < p;
  return next;
}

/** "#rgb", "#rrggbb" or "#rrggbbaa" to [r, g, b, a]. Arrays pass through. */
export function col(c, alpha) {
  if (Array.isArray(c)) return alpha === undefined ? c : [c[0], c[1], c[2], alpha];
  let s = c.replace("#", "");
  if (s.length === 3) s = s[0] + s[0] + s[1] + s[1] + s[2] + s[2];
  const v = [parseInt(s.slice(0, 2), 16), parseInt(s.slice(2, 4), 16), parseInt(s.slice(4, 6), 16), s.length >= 8 ? parseInt(s.slice(6, 8), 16) : 255];
  if (alpha !== undefined) v[3] = alpha;
  return v;
}

const BAYER = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5];
/** The 4x4 ordered-dither threshold at a pixel, in (0, 1). */
export const bayer = (x, y) => (BAYER[(y & 3) * 4 + (x & 3)] + 0.5) / 16;

/** Picks a ramp step for t in [0, 1], dithering between neighbouring steps so gradients stay hard-edged pixels. */
export function rampAt(ramp, t, x, y) {
  const f = Math.max(0, Math.min(0.9999, t)) * (ramp.length - 1);
  const i = Math.floor(f);
  return ramp[Math.min(ramp.length - 1, f - i > bayer(x, y) ? i + 1 : i)];
}

export class Img {
  constructor(w, h) {
    this.w = w;
    this.h = h;
    this.data = new Uint8ClampedArray(w * h * 4);
  }

  inside(x, y) {
    return x >= 0 && y >= 0 && x < this.w && y < this.h;
  }

  alpha(x, y) {
    return this.inside(x, y) ? this.data[(y * this.w + x) * 4 + 3] : 0;
  }

  get(x, y) {
    const i = (y * this.w + x) * 4, d = this.data;
    return [d[i], d[i + 1], d[i + 2], d[i + 3]];
  }

  /** Sets one pixel (replaces, no blending). Out of bounds is ignored. */
  px(x, y, c) {
    x = Math.round(x);
    y = Math.round(y);
    if (!this.inside(x, y) || !c) return;
    const v = col(c), i = (y * this.w + x) * 4;
    this.data[i] = v[0];
    this.data[i + 1] = v[1];
    this.data[i + 2] = v[2];
    this.data[i + 3] = v[3];
  }

  /** Sets one pixel, wrapping round the edges: for seamless tiles. */
  wrap(x, y, c) {
    this.px(((Math.round(x) % this.w) + this.w) % this.w, ((Math.round(y) % this.h) + this.h) % this.h, c);
  }

  rect(x, y, w, h, c) {
    for (let j = 0; j < h; j++) for (let i = 0; i < w; i++) this.px(x + i, y + j, c);
  }

  /** A filled ellipse; `shade(dx, dy, x, y)` (dx, dy in -1..1) may return the color per pixel. */
  ellipse(cx, cy, rx, ry, c) {
    for (let y = Math.floor(cy - ry); y <= Math.ceil(cy + ry); y++) {
      for (let x = Math.floor(cx - rx); x <= Math.ceil(cx + rx); x++) {
        const dx = (x - cx) / rx, dy = (y - cy) / ry;
        if (dx * dx + dy * dy > 1) continue;
        this.px(x, y, typeof c === "function" ? c(dx, dy, x, y) : c);
      }
    }
  }

  /** A 1-pixel line (Bresenham). */
  line(x0, y0, x1, y1, c) {
    x0 = Math.round(x0); y0 = Math.round(y0); x1 = Math.round(x1); y1 = Math.round(y1);
    const dx = Math.abs(x1 - x0), dy = -Math.abs(y1 - y0), sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1;
    let err = dx + dy;
    for (;;) {
      this.px(x0, y0, typeof c === "function" ? c(x0, y0) : c);
      if (x0 === x1 && y0 === y1) break;
      const e2 = 2 * err;
      if (e2 >= dy) { err += dy; x0 += sx; }
      if (e2 <= dx) { err += dx; y0 += sy; }
    }
  }

  /** Redraws every opaque pixel through `fn(x, y, [r, g, b, a])`, which returns a new color or null to keep it. */
  recolor(fn) {
    for (let y = 0; y < this.h; y++) {
      for (let x = 0; x < this.w; x++) {
        if (!this.alpha(x, y)) continue;
        const next = fn(x, y, this.get(x, y));
        if (next) this.px(x, y, next);
      }
    }
  }

  /** A 1-pixel ink line round the silhouette (4-neighbours), drawn on the transparent side. */
  outline(ink, { diagonal = false } = {}) {
    const marks = [];
    const n = diagonal ? [[1, 0], [-1, 0], [0, 1], [0, -1], [1, 1], [-1, 1], [1, -1], [-1, -1]] : [[1, 0], [-1, 0], [0, 1], [0, -1]];
    for (let y = 0; y < this.h; y++) {
      for (let x = 0; x < this.w; x++) {
        if (this.alpha(x, y)) continue;
        if (n.some(([dx, dy]) => this.alpha(x + dx, y + dy) > 128)) marks.push([x, y]);
      }
    }
    for (const [x, y] of marks) this.px(x, y, ink);
    return this;
  }

  /** Draws another image on top (alpha over), at x, y. */
  paste(src, x, y, { flip = false } = {}) {
    for (let j = 0; j < src.h; j++) {
      for (let i = 0; i < src.w; i++) {
        const si = (j * src.w + (flip ? src.w - 1 - i : i)) * 4, a = src.data[si + 3];
        if (!a) continue;
        const tx = x + i, ty = y + j;
        if (!this.inside(tx, ty)) continue;
        const di = (ty * this.w + tx) * 4, k = a / 255, d = this.data;
        d[di] = src.data[si] * k + d[di] * (1 - k);
        d[di + 1] = src.data[si + 1] * k + d[di + 1] * (1 - k);
        d[di + 2] = src.data[si + 2] * k + d[di + 2] * (1 - k);
        d[di + 3] = Math.max(d[di + 3], a);
      }
    }
  }

  /** A nearest-neighbour copy k times bigger. */
  scaled(k) {
    const out = new Img(this.w * k, this.h * k);
    for (let y = 0; y < out.h; y++) {
      for (let x = 0; x < out.w; x++) {
        const s = (Math.floor(y / k) * this.w + Math.floor(x / k)) * 4, d = (y * out.w + x) * 4;
        for (let c = 0; c < 4; c++) out.data[d + c] = this.data[s + c];
      }
    }
    return out;
  }
}

/** Seamless value noise on a `period` x `period` lattice: tile(x, y) in [0, 1] wraps every `size` pixels. */
export function tileNoise(seed, size, period) {
  const r = rng(seed), grid = new Float32Array(period * period).map(() => r());
  const at = (i, j) => grid[(((j % period) + period) % period) * period + (((i % period) + period) % period)];
  const smooth = (t) => t * t * (3 - 2 * t);
  return (x, y) => {
    const fx = (x / size) * period, fy = (y / size) * period, i = Math.floor(fx), j = Math.floor(fy);
    const u = smooth(fx - i), v = smooth(fy - j);
    const a = at(i, j) + (at(i + 1, j) - at(i, j)) * u, b = at(i, j + 1) + (at(i + 1, j + 1) - at(i, j + 1)) * u;
    return a + (b - a) * v;
  };
}

/** Several octaves of tileNoise, still seamless at `size`. */
export function tileFbm(seed, size, period, octaves = 3) {
  const layers = Array.from({ length: octaves }, (_, o) => tileNoise(seed + o * 101, size, period << o));
  return (x, y) => {
    let sum = 0, amp = 1, norm = 0;
    for (const n of layers) {
      sum += n(x, y) * amp;
      norm += amp;
      amp *= 0.5;
    }
    return sum / norm;
  };
}
