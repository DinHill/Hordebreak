// The player: pixelfx's rigged character (a real skeleton drawn down to pixels), posed through an idle and a run
// cycle, and recolored as a hooded graveyard hunter. Every pixel of a pose knows which pixel of the standing body it
// came from (`src`), so the colors follow the body: hood, cloak sleeves, leather vest, trousers, boots. A cloak is drawn
// behind the body (it flares and ripples when he runs), and the whole figure gets a 1-pixel ink outline. He stays a
// warm figure (crimson, leather, gold) on purpose: the Moonlit world is cold, so he is the first thing the eye finds.

import { Img } from "./img.mjs";
import { INK as OUTLINE } from "./palette.mjs";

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
// The cloak, lit to dark: a rim of light on its back edge (light comes from the top-left), then deep crimson.
const CLOAK = ["#e0574a", "#a8303c", "#7a2034", "#541629", "#36101e"];
const CLOAK_LENGTH = 17; // shoulders to just below the knees
const CLOAK_MARGIN = 12; // room behind him for the cloak to flare into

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
 * Draws the cloak behind a posed body: hung from the back of the shoulders, flaring back with the hem, rippling by
 * `phase` (0..1 round the loop). He faces right, so his back is on the left. Returns a new Img with the outline.
 */
function addCloak(body, phase, running) {
  let top = -1;
  for (let y = 0; y < body.h && top < 0; y++) for (let x = 0; x < body.w; x++) if (body.alpha(x, y) > 128) { top = y; break; }
  const sy = top + 8; // the shoulders: the hood is about 7 px
  let sx = 0;
  for (let x = 0; x < body.w; x++) if (body.alpha(x, sy) > 128) { sx = x; break; }

  const flare = running ? 9 : 4, ripple = running ? 2.2 : 0.7, out = new Img(body.w, body.h);
  for (let t = 0; t <= CLOAK_LENGTH; t++) {
    const k = t / CLOAK_LENGTH;
    const back = Math.round(sx + 1 - flare * Math.pow(k, 1.3) - ripple * k * Math.sin((phase + k * 0.6) * Math.PI * 2));
    const front = sx + 5;
    for (let x = back; x <= front; x++) {
      if (t === CLOAK_LENGTH && (x + Math.round(phase * 4)) % 2) continue; // a ragged hem
      const depth = Math.min(3, 1 + Math.floor(k * 2.5) + ((x + t) % 2 && k > 0.4 ? 1 : 0)); // darker toward the hem
      out.px(x, sy - 1 + t, x === back ? CLOAK[0] : CLOAK[depth]);
    }
  }
  out.paste(body, 0, 0);
  return out.outline(OUTLINE);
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
  const w = x1 - x0 + 3 + CLOAK_MARGIN, h = y1 - y0 + 3, ox = 1 - x0 + CLOAK_MARGIN, oy = 1 - y0;
  return {
    idle: { frames: idle.map((p, i) => addCloak(drawPose(rig, p, w, h, ox, oy), i / idle.length, false)), fps: 4 },
    run: { frames: run.map((p, i) => addCloak(drawPose(rig, p, w, h, ox, oy), i / run.length, true)), fps: 10 },
    pivot: [ox, oy],
  };
}
