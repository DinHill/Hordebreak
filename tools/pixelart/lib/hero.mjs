// The player: pixelfx's rigged character (a real skeleton drawn down to pixels), posed through an idle and a run
// cycle, and recolored as a hooded graveyard hunter. Every pixel of a pose knows which pixel of the standing body it
// came from (`src`), so the colors follow the body: hood, cloak sleeves, leather vest, trousers, boots.

import { Img } from "./img.mjs";

// The dummy's flat tones (src/core/actor.js DUMMY_PAL), lit to dark, mapped to a tone index 0..3.
const DUMMY_TONES = {
  "e4e6ec": 0, "b6b9c3": 1, "868995": 2, "5c5e6a": 3, // shell plates
  "6e707c": 2, "4b4d58": 3, "34353f": 3, "2a2b33": 3, // joints and seams
};
const INK = "#120c16";
const MARK = "#ffd84a"; // the chest mark becomes a gold amulet

// Ramps, lit to dark. Warm and saturated, so the hero reads at once on the cold night ground.
const HOOD = ["#ff7a5c", "#d9453f", "#a02a3a", "#68192e"];
const SLEEVE = ["#e8584a", "#b8333a", "#842234", "#55152a"];
const VEST = ["#f4cf8a", "#c99552", "#8f5f34", "#5a3a22"];
const LEGS = ["#7f8bb0", "#56628a", "#3c4466", "#282d47"];
const BOOTS = ["#9a6a44", "#6e4830", "#4a301f", "#2e1d13"];
const FACE = ["#ffd9b8", "#e8a884", "#b8765c", "#7a4a3c"];

function regionOf(src) {
  if (src < 0) return VEST;
  const r = Math.floor(src / 24), c = src % 24;
  if (r <= 6) return c >= 13 && r >= 2 && r <= 5 ? FACE : HOOD; // the face shows on the side he faces
  if (r <= 21) return c <= 7 || c >= 17 ? SLEEVE : VEST;
  if (r <= 32) return LEGS;
  return BOOTS;
}

const hexOf = (u) => [u & 255, (u >>> 8) & 255, (u >>> 16) & 255].map((v) => v.toString(16).padStart(2, "0")).join("");

/** One pose as an Img with the feet at (ox, oy). */
function drawPose(rig, pose, w, h, ox, oy) {
  const r = rig.posed(pose), img = new Img(w, h);
  for (let i = 0; i < r.n; i++) {
    const x = ox + r.xs[i], y = oy + r.ys[i], hx = hexOf(r.color[i]);
    if (r.ink[i]) img.px(x, y, INK);
    else if (hx === "f53cd1") img.px(x, y, MARK);
    else if (hx in DUMMY_TONES) img.px(x, y, regionOf(r.src[i])[DUMMY_TONES[hx]]);
    else img.px(x, y, "#" + hx);
  }
  return img;
}

/**
 * The hero's animations. Returns { idle: { frames, fps }, run: { frames, fps }, pivot } with every frame the same size
 * and the feet at the pivot, so idle and run line up when the game swaps them.
 */
export function renderHero(rig) {
  const RUN = { turn: 0.25, lean: 4 };
  // The run cycle of pixelfx's status/haste act: contact, pass, contact, pass.
  const run = [
    { ...RUN, crouch: 3, ffx: 12, ffy: -5, fbx: -10, fby: -8, toeB: true, fx: -7, fy: -19, bx: 12, by: -27 },
    { ...RUN, crouch: 1, ffx: 4, ffy: -8, fbx: -1, fby: -5, fx: 3, fy: -18, bx: 5, by: -19 },
    { ...RUN, crouch: 3, ffx: -10, ffy: -8, toeF: true, fbx: 12, fby: -5, fx: 14, fy: -27, bx: -5, by: -19 },
    { ...RUN, crouch: 1, ffx: -1, ffy: -5, fbx: 4, fby: -8, fx: 5, fy: -19, bx: 3, by: -18 },
  ];
  const stand = { ...rig.STAND, turn: 0.25 };
  const idle = [stand, stand, { ...stand, crouch: 1, fy: stand.fy + 1, by: stand.by + 1 }, { ...stand, crouch: 1, fy: stand.fy + 1, by: stand.by + 1 }];

  // One canvas that holds every pose.
  let x0 = 0, y0 = 0, x1 = 0, y1 = 0;
  for (const p of [...run, ...idle]) {
    const r = rig.posed(p);
    x0 = Math.min(x0, r.x0); y0 = Math.min(y0, r.y0); x1 = Math.max(x1, r.x1); y1 = Math.max(y1, r.y1);
  }
  const w = x1 - x0 + 3, h = y1 - y0 + 3, ox = 1 - x0, oy = 1 - y0;
  return {
    idle: { frames: idle.map((p) => drawPose(rig, p, w, h, ox, oy)), fps: 4 },
    run: { frames: run.map((p) => drawPose(rig, p, w, h, ox, oy)), fps: 10 },
    pivot: [ox, oy],
  };
}
