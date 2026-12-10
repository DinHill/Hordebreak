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
 * straight: copy the frames' pixels as they are. Without it they are alpha-blended onto the empty sheet, which darkens
 * every soft pixel by its own alpha (a second time once the blend material draws it). The sheets made before 0.0.4's cues
 * were tuned in the game that way and keep it; the soft cues (fog, warnings, auras) need their colours as drawn.
 */
export function writeSheet(encodePNG, dir, name, frames, { fps, loop, pivot, source, render = "cutout", animate = false, previewDir, straight = false }) {
  const n = frames.length, { w, h } = frames[0];
  const columns = Math.max(1, Math.min(n, Math.ceil(Math.sqrt((n * h) / w)))), rows = Math.ceil(n / columns);
  const sheet = new Img(columns * w, rows * h);
  frames.forEach((f, i) => {
    const x = (i % columns) * w, y = Math.floor(i / columns) * h;
    if (!straight) return sheet.paste(f, x, y);
    for (let j = 0; j < h; j++) sheet.data.set(f.data.subarray(j * w * 4, (j + 1) * w * 4), ((y + j) * sheet.w + x) * 4);
  });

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

/** Writes one image as `<dir>/<name>.png`, with no sheet data: HUD icons and 9-slice frames, which UI Toolkit loads as is. */
export function writePlain(encodePNG, dir, name, img) {
  mkdirSync(dir, { recursive: true });
  writeFileSync(join(dir, `${name}.png`), encodePNG(img.w, img.h, img.data));
}

/**
 * A contact sheet of plain images, `scale` times bigger, over the HUD's dark panel colour and a lighter one beside it
 * (so both ink outlines and dark bodies show): for looking at, not shipping.
 */
export function writeContact(encodePNG, file, items, scale = 4, maxWidth = 200) {
  // Shelf layout: left to right, wrapping at maxWidth; each image twice, over dark and over light.
  const gap = 3, places = [];
  let x = gap, y = gap, rowH = 0, width = 0;
  for (const [, img] of items) {
    if (x + img.w + gap > maxWidth && x > gap) { x = gap; y += rowH * 2 + gap * 2; rowH = 0; }
    places.push([img, x, y]);
    x += img.w + gap; rowH = Math.max(rowH, img.h); width = Math.max(width, x);
  }
  const sheet = new Img(width, y + rowH * 2 + gap * 2);
  sheet.rect(0, 0, sheet.w, sheet.h, "#141c1c");
  for (const [img, px, py] of places) {
    const below = py + img.h + gap;
    sheet.rect(px - 1, below - 1, img.w + 2, img.h + 2, "#5a6274");
    sheet.paste(img, px, py);
    sheet.paste(img, px, below);
  }
  const big = sheet.scaled(scale);
  mkdirSync(dirname(file), { recursive: true });
  writeFileSync(file, encodePNG(big.w, big.h, big.data));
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

/**
 * Layers two animations into one: `under` is drawn first, `over` on top, their origins `at` apart (under's origin
 * at over's origin + at). Frame i of each is used while it lasts. Returns { frames, pivot } with pivot at over's origin.
 */
export function stackFrames(under, underOrigin, over, overOrigin, at = [0, 0]) {
  const ux = overOrigin[0] + at[0] - underOrigin[0], uy = overOrigin[1] + at[1] - underOrigin[1]; // under's top-left in over's space
  const x0 = Math.min(0, ux), y0 = Math.min(0, uy);
  const x1 = Math.max(over[0].w, ux + under[0].w), y1 = Math.max(over[0].h, uy + under[0].h);
  const n = Math.max(under.length, over.length);
  const frames = Array.from({ length: n }, (_, i) => {
    const img = new Img(x1 - x0, y1 - y0);
    if (i < under.length) img.paste(under[i], ux - x0, uy - y0);
    if (i < over.length) img.paste(over[i], -x0, -y0);
    return img;
  });
  return { frames, pivot: [overOrigin[0] - x0, overOrigin[1] - y0] };
}

/** pixelfx frames ({ clear: RGBA } at the effect's size) as Img objects. */
export function fromPixelfx(r) {
  return r.frames.map((f) => {
    const img = new Img(r.w, r.h);
    img.data.set(f.clear);
    return img;
  });
}
