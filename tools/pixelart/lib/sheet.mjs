// Packs animation frames into a sprite sheet PNG plus a small JSON that the Unity builder reads
// (Tools > Hordebreak > Build Survivor Content turns each pair into a SpriteSheet asset).

import { mkdirSync, writeFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { Img } from "./img.mjs";

/** Frames that share a size, trimmed to the pixels any of them use (alpha >= minAlpha). Pivot is in frame pixels, y down. */
/**
 * Keeps only the rect [x0, y0, x1, y1] of each frame (x1, y1 exclusive), fading alpha to 0 over `feather` px inside
 * each edge that cuts into the canvas. Frames are changed in place and returned.
 */
export function clipFrames(frames, [x0, y0, x1, y1], feather = 10) {
  for (const f of frames) {
    for (let y = 0; y < f.h; y++) {
      for (let x = 0; x < f.w; x++) {
        const i = (y * f.w + x) * 4 + 3;
        if (x < x0 || y < y0 || x >= x1 || y >= y1) { f.data[i] = 0; continue; }
        let k = 1;
        if (x0 > 0) k = Math.min(k, (x - x0 + 1) / feather);
        if (y0 > 0) k = Math.min(k, (y - y0 + 1) / feather);
        if (x1 < f.w) k = Math.min(k, (x1 - x) / feather);
        if (y1 < f.h) k = Math.min(k, (y1 - y) / feather);
        if (k < 1) f.data[i] = Math.round(f.data[i] * k);
      }
    }
  }
  return frames;
}

/**
 * Turns every frame a quarter turn counter-clockwise (lossless), and the pivot with it: for art whose swing points
 * down the canvas, so it points right like every other sheet the game turns to a direction. Returns { frames, pivot }.
 */
export function rotateFramesCCW(frames, [px, py]) {
  const out = frames.map((f) => {
    const img = new Img(f.h, f.w);
    for (let y = 0; y < img.h; y++) {
      for (let x = 0; x < img.w; x++) {
        const s = (x * f.w + (f.w - 1 - y)) * 4, d = (y * img.w + x) * 4;
        for (let c = 0; c < 4; c++) img.data[d + c] = f.data[s + c];
      }
    }
    return img;
  });
  return { frames: out, pivot: [py, frames[0].w - 1 - px] };
}

export function cropFrames(frames, pivot, { minAlpha = 10, pad = 1 } = {}) {
  const { w, h } = frames[0];
  let x0 = w, y0 = h, x1 = -1, y1 = -1;
  for (const f of frames) {
    for (let y = 0; y < h; y++) {
      for (let x = 0; x < w; x++) {
        if (f.data[(y * w + x) * 4 + 3] < minAlpha) continue;
        if (x < x0) x0 = x;
        if (y < y0) y0 = y;
        if (x > x1) x1 = x;
        if (y > y1) y1 = y;
      }
    }
  }
  if (x1 < 0) throw new Error("every frame is empty");
  x0 = Math.max(0, x0 - pad); y0 = Math.max(0, y0 - pad);
  x1 = Math.min(w - 1, x1 + pad); y1 = Math.min(h - 1, y1 + pad);
  const cw = x1 - x0 + 1, ch = y1 - y0 + 1;
  const out = frames.map((f) => {
    const img = new Img(cw, ch);
    for (let y = 0; y < ch; y++) {
      for (let x = 0; x < cw; x++) {
        const s = ((y + y0) * w + (x + x0)) * 4, d = (y * cw + x) * 4;
        // Faint glow below minAlpha is dropped, so a cutout material and a crop agree on the edge.
        if (f.data[s + 3] < minAlpha) continue;
        for (let c = 0; c < 4; c++) img.data[d + c] = f.data[s + c];
      }
    }
    return img;
  });
  return { frames: out, w: cw, h: ch, pivot: [pivot[0] - x0, pivot[1] - y0] };
}

/**
 * Writes `<dir>/<name>.png` (frames in a grid, top-left first) and `<dir>/<name>.sheet.json`, and a 3x preview strip
 * to `previewDir`. pivot: [x, y] in frame pixels from the top-left; the JSON stores it from the bottom-left, Unity's way.
 */
export function writeSheet(encodePNG, dir, name, frames, { fps, loop, pivot, source, render = "cutout", animate = false, previewDir }) {
  const n = frames.length, { w, h } = frames[0];
  const columns = Math.max(1, Math.min(n, Math.ceil(Math.sqrt((n * h) / w)))), rows = Math.ceil(n / columns);
  const sheet = new Img(columns * w, rows * h);
  frames.forEach((f, i) => sheet.paste(f, (i % columns) * w, Math.floor(i / columns) * h));

  const json = {
    name, source, frameWidth: w, frameHeight: h, columns, rows, frameCount: n, fps, loop,
    pivotX: pivot[0], pivotY: h - pivot[1], render, animate,
  };
  mkdirSync(dir, { recursive: true });
  writeFileSync(join(dir, `${name}.png`), encodePNG(sheet.w, sheet.h, sheet.data));
  writeFileSync(join(dir, `${name}.sheet.json`), JSON.stringify(json, null, 2) + "\n");

  if (previewDir) writePreview(encodePNG, join(previewDir, `${name}.png`), frames, pivot);
  return json;
}

/** Up to 12 frames side by side over a night-ground color, 3x, with the pivot marked: for looking at, not shipping. */
function writePreview(encodePNG, file, frames, pivot) {
  const k = 3, step = Math.max(1, Math.ceil(frames.length / 12)), picked = frames.filter((_, i) => i % step === 0);
  const { w, h } = frames[0], gap = 4;
  const strip = new Img(picked.length * (w + gap) + gap, h + gap * 2);
  strip.rect(0, 0, strip.w, strip.h, "#141c1c");
  picked.forEach((f, i) => {
    const x = gap + i * (w + gap);
    strip.paste(f, x, gap);
    strip.px(x + pivot[0], gap + pivot[1], "#ff2bd6");
  });
  const big = strip.scaled(k);
  mkdirSync(dirname(file), { recursive: true });
  writeFileSync(file, encodePNG(big.w, big.h, big.data));
}

/** pixelfx frames ({ clear: RGBA } at the effect's size) as Img objects. */
export function fromPixelfx(r) {
  return r.frames.map((f) => {
    const img = new Img(r.w, r.h);
    img.data.set(f.clear);
    return img;
  });
}
