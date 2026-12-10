#!/usr/bin/env node
// Builds Hordebreak's pixel art into Assets/_Project/Art/Pixel/: sprite sheets (PNG) and their frame data (.sheet.json).
//
//   node tools/pixelart/build.mjs            everything
//   node tools/pixelart/build.mjs Vfx Map    only these groups (Actors, Hero, Weapons, Vfx, Zones, Pickups, Map, Stages)
//
// Effects, enemies and pickups come from pixelfx (https://github.com/patch-gg/pixelfx, MIT), pinned below and cloned
// into tools/pixelart/.pixelfx on first run. The hero is pixelfx's rigged character, recolored. The graveyard (ground,
// props, decals) is drawn in lib/graveyard.mjs. Preview strips go to tools/pixelart/preview/ (gitignored): look at them.
// Then in Unity: Tools > Hordebreak > Build Survivor Content turns every .sheet.json into a SpriteSheet asset.

import { existsSync } from "node:fs";
import { spawnSync } from "node:child_process";
import { dirname, join } from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";
import { clipFrames, cropFrames, fromPixelfx, rotateFramesCCW, writeSheet } from "./lib/sheet.mjs";
import { renderHero } from "./lib/hero.mjs";
import * as G from "./lib/graveyard.mjs";
import * as S from "./lib/stages.mjs";
import * as M from "./lib/palette.mjs";

const HERE = dirname(fileURLToPath(import.meta.url));
const PROJECT = join(HERE, "..", "..");
const OUT = join(PROJECT, "Assets", "_Project", "Art", "Pixel");
const PREVIEW = join(HERE, "preview");
const PIXELFX = join(HERE, ".pixelfx");
const PIXELFX_REPO = "https://github.com/patch-gg/pixelfx";
const PIXELFX_COMMIT = "5294518ce7c72e48b6100a744596e0acf57f2826";

// ---- the pinned pixelfx checkout
if (!existsSync(join(PIXELFX, "tools", "lib", "fxlib.mjs"))) {
  console.log(`cloning pixelfx ${PIXELFX_COMMIT.slice(0, 7)} into ${PIXELFX}`);
  const run = (...args) => {
    const r = spawnSync("git", args, { stdio: "inherit" });
    if (r.status !== 0) throw new Error(`git ${args.join(" ")} failed`);
  };
  run("clone", "--quiet", PIXELFX_REPO, PIXELFX);
  run("-C", PIXELFX, "checkout", "--quiet", PIXELFX_COMMIT);
}
const fxlib = await import(pathToFileURL(join(PIXELFX, "tools", "lib", "fxlib.mjs")).href);
const { encodePNG } = await import(pathToFileURL(join(PIXELFX, "tools", "lib", "png.mjs")).href);
const rig = await import(pathToFileURL(join(PIXELFX, "src", "core", "rig.js")).href);

// ---- what to export from pixelfx
// fps: playback rate (loops drop to 15 fps, like hand-drawn sprites). speed: plays the effect this many times faster (renders fewer frames at the same fps): one-shots in a horde game
// must be quick. render: "cutout" (hard alpha, depth-sorted: bodies) or "blend" (soft alpha on top: glow and smoke).
// pivot: overrides the effect's origin, in its canvas pixels (y down). clip: [x0, y0, x1, y1] keeps only that part of the
// canvas (y down), its edges faded over 10 px: drops a floor glow under a floating orb, or most of a long smoke trail.
// outline: a 1-pixel ink outline round the silhouette (bodies). turn: a quarter turn counter-clockwise, for art that swings down the canvas where the game expects it to point right.
const EFFECTS = [
  // Enemies: loops, at 15 fps like hand-drawn sprites.
  // Recoloured to the Moonlit palette (lib/palette.mjs) and outlined in ink, so they read on the dark ground.
  { group: "Actors", name: "Slime", id: "critters/slime", fps: 15, outline: true, opts: { palette: M.SLIME } },
  { group: "Actors", name: "Bat", id: "critters/bat", fps: 15, pivot: [56, 58], outline: true, opts: { palette: M.BAT } },
  { group: "Actors", name: "Eyeball", id: "critters/eyeball", fps: 15, pivot: [48, 88], outline: true, opts: { iris: M.IRIS } },
  { group: "Actors", name: "FlameSkull", id: "critters/flying-skull", fps: 15, pivot: [48, 104], outline: true, opts: { palette: M.SPIRIT_FLAME } },

  // 0.0.4 phase D: projectiles, zones, hit effects, the gem and the animated map pieces are voxels now
  // (tools/voxelart/build.py, ScriptableObjects/Vfx). Only the lobby portal's swirl is still a sheet.
  { group: "Vfx", name: "BossPortal", id: "spawn/spawn-portal", render: "blend", speed: 1.2 },
];

// 0.0.4: each new stage's monsters, recoloured from the same pixelfx critters (palette.mjs STAGE_ENEMIES).
for (const [key, p] of Object.entries(M.STAGE_ENEMIES)) {
  const sfx = M.STAGE_SUFFIX[key];
  EFFECTS.push(
    { group: "Actors", name: `Slime_${sfx}`, id: "critters/slime", fps: 15, outline: true, opts: { palette: p.slime } },
    { group: "Actors", name: `Bat_${sfx}`, id: "critters/bat", fps: 15, pivot: [56, 58], outline: true, opts: { palette: p.bat } },
    { group: "Actors", name: `Eyeball_${sfx}`, id: "critters/eyeball", fps: 15, pivot: [48, 88], outline: true, opts: { iris: p.iris } },
    { group: "Actors", name: `FlameSkull_${sfx}`, id: "critters/flying-skull", fps: 15, pivot: [48, 104], outline: true, opts: { palette: p.flame } },
  );
}

const only = new Set(process.argv.slice(2));
const wanted = (group) => only.size === 0 || only.has(group);
const results = [];
const emit = (group, name, frames, opts) => {
  const json = writeSheet(encodePNG, join(OUT, group), name, frames, { ...opts, previewDir: join(PREVIEW, group) });
  results.push(`${group}/${name}  ${json.frameCount}f  ${json.frameWidth}x${json.frameHeight}  ${json.columns}x${json.rows}`);
};

// ---- pixelfx effects
for (const e of EFFECTS) {
  if (!wanted(e.group)) continue;
  const fx = await fxlib.loadEffect(e.id, join(PIXELFX, "src", "fx"));
  const fps = e.fps ?? fx.meta.fps, speed = e.speed ?? 1;
  const r = fxlib.renderFrames(fx, { fps: fps / speed, options: e.opts, actor: false, bg: "none" });
  let pivot = e.pivot ?? fx.meta.origin;
  const render = e.render ?? "cutout";
  let frames = e.clip ? clipFrames(fromPixelfx(r), e.clip) : fromPixelfx(r);
  if (e.turn) ({ frames, pivot } = rotateFramesCCW(frames, pivot));
  if (e.outline) for (const f of frames) f.outline(M.INK);
  const cropped = cropFrames(frames, pivot, { minAlpha: render === "cutout" ? 90 : 10 });
  emit(e.group, e.name, cropped.frames, {
    fps, loop: !!fx.meta.loop, pivot: cropped.pivot, source: `pixelfx:${e.id}`, render, animate: !!e.animate,
  });
}

// ---- the hero
if (wanted("Hero")) {
  const hero = renderHero(rig);
  emit("Hero", "HeroIdle", hero.idle.frames, { fps: hero.idle.fps, loop: true, pivot: hero.pivot, source: "pixelfx:rig (recolored)" });
  emit("Hero", "HeroRun", hero.run.frames, { fps: hero.run.fps, loop: true, pivot: hero.pivot, source: "pixelfx:rig (recolored)" });
}

// ---- the graveyard
if (wanted("Map")) {
  const map = (name, art, { render = "cutout", animate } = {}) =>
    emit("Map", name, art.frames, { fps: art.fps ?? 1, loop: art.loop ?? false, pivot: art.pivot, source: "hordebreak:graveyard", render, animate: animate ?? !!art.loop });
  // Only the ground and its soft light and shadow decals are sheets; every prop is a voxel model (0.0.4).
  map("GroundTile", G.groundTile());
  map("Clearing", G.clearing());
  map("Shadow", G.blobShadow(), { render: "blend" });
  map("LightPool", G.lightPool(), { render: "blend" });
}

// ---- the lobby and the four 0.0.4 stages (lib/stages.mjs)
if (wanted("Stages")) {
  const stage = (name, art, { render = "cutout", animate } = {}) =>
    emit("Stages", name, art.frames, { fps: art.fps ?? 1, loop: art.loop ?? false, pivot: art.pivot, source: "hordebreak:stages", render, animate: animate ?? !!art.loop });
  Object.entries(M.STAGE_SUFFIX).forEach(([key, sfx]) => {
    stage(`GroundTile_${sfx}`, S.stageGround(key));
  });
}

console.log(results.join("\n"));
console.log(`\n${results.length} sheets -> ${OUT}\npreviews -> ${PREVIEW}`);
