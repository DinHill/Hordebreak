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
const { PAL } = await import(pathToFileURL(join(PIXELFX, "src", "core", "color.js")).href);

// ---- what to export from pixelfx
// fps: playback rate (loops drop to 15 fps, like hand-drawn sprites). speed: plays the effect this many times faster (renders fewer frames at the same fps): one-shots in a horde game
// must be quick. render: "cutout" (hard alpha, depth-sorted: bodies) or "blend" (soft alpha on top: glow and smoke).
// pivot: overrides the effect's origin, in its canvas pixels (y down). clip: [x0, y0, x1, y1] keeps only that part of the
// canvas (y down), its edges faded over 10 px: drops a floor glow under a floating orb, or most of a long smoke trail.
// outline: a 1-pixel ink outline round the silhouette (bodies). turn: a quarter turn counter-clockwise, for art that swings down the canvas where the game expects it to point right.
const GOLD = PAL.gold, ICE = PAL.ice, CYAN = PAL.cyber;
const EFFECTS = [
  // Enemies: loops, at 15 fps like hand-drawn sprites.
  // Recoloured to the Moonlit palette (lib/palette.mjs) and outlined in ink, so they read on the dark ground.
  { group: "Actors", name: "Slime", id: "critters/slime", fps: 15, outline: true, opts: { palette: M.SLIME } },
  { group: "Actors", name: "Bat", id: "critters/bat", fps: 15, pivot: [56, 58], outline: true, opts: { palette: M.BAT } },
  { group: "Actors", name: "Eyeball", id: "critters/eyeball", fps: 15, pivot: [48, 88], outline: true, opts: { iris: M.IRIS } },
  { group: "Actors", name: "FlameSkull", id: "critters/flying-skull", fps: 15, pivot: [48, 104], outline: true, opts: { palette: M.SPIRIT_FLAME } },

  // Projectiles: loops that fly with the bullet. They face right; the game turns them.
  { group: "Weapons", name: "ArcBolt", id: "projectiles/plasma-shot", render: "blend", opts: { palette: PAL.electric, size: 4 } },
  { group: "Weapons", name: "NovaDisc", id: "projectiles/energy-disc", render: "blend", opts: { palette: GOLD.slice(0, 7), size: 6, teeth: 6 } },
  { group: "Weapons", name: "IceShard", id: "ice/ice-lance", render: "blend", opts: { length: 16 } },
  { group: "Weapons", name: "Fireball", id: "fire/fireball", render: "blend", opts: { radius: 4 } },
  { group: "Weapons", name: "SpiritOrb", id: "arcane/arcane-orb", render: "blend", opts: { palette: CYAN }, clip: [20, 16, 116, 86], pivot: [68, 51] },
  { group: "Weapons", name: "Missile", id: "projectiles/rocket", render: "blend", opts: { speed: 60 }, clip: [170, 0, 288, 76], pivot: [252, 40] },

  // One-shot effects.
  { group: "Vfx", name: "ZapHit", id: "lightning/zap-hit", render: "blend", speed: 1.6 },
  { group: "Vfx", name: "SparkGold", id: "impacts/hit-spark", render: "blend", opts: { palette: GOLD.slice(1, 8) } },
  { group: "Vfx", name: "SparkIce", id: "impacts/hit-spark", render: "blend", opts: { palette: ICE.slice(1, 8) } },
  { group: "Vfx", name: "ManaBurst", id: "arcane/mana-burst", render: "blend", speed: 1.6, opts: { palette: GOLD } },
  { group: "Vfx", name: "Poof", id: "spawn/poof", render: "blend", speed: 1.8 },
  { group: "Vfx", name: "BossDeath", id: "shadow/dark-explosion", render: "blend", speed: 1.2 },
  { group: "Vfx", name: "BossPortal", id: "spawn/spawn-portal", render: "blend", speed: 1.2 },
  { group: "Vfx", name: "HurtFlash", id: "impacts/hit-flash", render: "blend" },
  { group: "Vfx", name: "LevelUp", id: "ui/level-up", render: "blend" },
  { group: "Vfx", name: "FireBlast", id: "explosions/small-explosion", render: "blend", speed: 2.4, opts: { size: 0.8 } },
  { group: "Vfx", name: "LightningStrike", id: "lightning/lightning-strike", render: "blend", speed: 1.6 },
  { group: "Vfx", name: "ScytheReap", id: "melee/scythe-reap", render: "blend", speed: 1.5, turn: true, pivot: [91, 46] }, // pivot: inside the crescent, so the blade sweeps ahead
  { group: "Vfx", name: "MissileHit", id: "impacts/hit-spark", render: "blend", opts: { palette: PAL.fire.slice(1, 8) } },
  { group: "Vfx", name: "OrbHit", id: "impacts/hit-spark", render: "blend", opts: { palette: CYAN.slice(1, 8) } },
  { group: "Vfx", name: "CollectBurst", id: "pickups/collect-burst", render: "blend", speed: 1.6, opts: { palette: CYAN } },

  // Zones: ground loops a weapon leaves (aura, clouds). The game sizes and times them.
  { group: "Zones", name: "HolyAura", id: "arcane/rune-circle", render: "blend", opts: { palette: GOLD }, clip: [0, 58, 136, 100] },
  { group: "Zones", name: "PoisonCloud", id: "nature/poison-cloud", render: "blend", opts: { spread: 0.5 } },

  // Pickups.
  { group: "Pickups", name: "XpGem", id: "pickups/gem-spin", fps: 15, opts: { palette: CYAN } },

  // Animated map pieces: they play by themselves in the shader (animate).
  { group: "Map", name: "Torch", id: "fire/torch", render: "blend", fps: 15, animate: true },
  { group: "Map", name: "Brazier", id: "fire/brazier", render: "blend", fps: 15, animate: true },
  { group: "Map", name: "Campfire", id: "fire/campfire", render: "blend", fps: 15, animate: true },
  { group: "Map", name: "Candle", id: "fire/candle", render: "blend", fps: 15, animate: true },
  { group: "Map", name: "Wisp", id: "critters/wisp", render: "blend", fps: 15, animate: true },
  // Weather patches scattered over the map: drifting ground fog and falling leaves.
  { group: "Map", name: "Fog", id: "weather/fog", render: "blend", fps: 15, animate: true, opts: { palette: M.FOG } },
  { group: "Map", name: "Leaves", id: "weather/falling-leaves", render: "blend", fps: 15, animate: true, opts: { palette: M.LEAVES, reds: M.LEAVES_RED, golds: M.LEAVES_GOLD } },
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
  map("GroundTile", G.groundTile());
  map("Clearing", G.clearing());
  map("Headstone1", G.headstone(1));
  map("Headstone2", G.headstone(2));
  map("Headstone3", G.headstone(3));
  map("CrossGrave1", G.crossGrave(4));
  map("CrossGrave2", G.crossGrave(5));
  map("BrokenSlab", G.brokenSlab(6));
  map("Sarcophagus", G.sarcophagus());
  map("Mausoleum", G.mausoleum());
  map("Pillar", G.pillar(7, false));
  map("PillarBroken", G.pillar(8, true));
  map("WallRuin1", G.wallRuin(9));
  map("WallRuin2", G.wallRuin(10));
  map("DeadTree1", G.deadTree(11));
  map("DeadTree2", G.deadTree(12));
  map("Pine1", G.pine(13, 52));
  map("Pine2", G.pine(14, 44));
  map("Rock1", G.rock(15));
  map("Rock2", G.rock(16, 11, 7));
  map("Bush1", G.bush(17));
  map("Bush2", G.bush(18));
  map("Tuft1", G.tuft(19));
  map("Tuft2", G.tuft(20));
  map("FlowersViolet", G.flowers(21, ["#e8c8ff", "#a070d8"]));
  map("FlowersPale", G.flowers(22, ["#ffffff", "#a8c8e8"]));
  map("Bones", G.bones());
  map("Puddle", G.puddle(23));
  map("LeafLitter", G.leafLitter(24));
  map("Mushrooms", G.mushrooms(25));
  map("Firefly", G.firefly(26), { render: "blend" });
  map("Shadow", G.blobShadow(), { render: "blend" });
  map("LightPool", G.lightPool(), { render: "blend" });
}

// ---- the lobby and the four 0.0.4 stages (lib/stages.mjs)
if (wanted("Stages")) {
  const stage = (name, art, { render = "cutout", animate } = {}) =>
    emit("Stages", name, art.frames, { fps: art.fps ?? 1, loop: art.loop ?? false, pivot: art.pivot, source: "hordebreak:stages", render, animate: animate ?? !!art.loop });
  Object.entries(M.STAGE_SUFFIX).forEach(([key, sfx], i) => {
    stage(`GroundTile_${sfx}`, S.stageGround(key));
    stage(`Tuft_${sfx}`, S.tuftOf(81 + i, M.STAGE_BLADES[key]));
  });
  stage("Plaza", S.plaza());
  stage("Reeds", S.reeds(71));
  stage("LilyPads", S.lilyPads(72));
  stage("Pebbles", S.pebbles(73));
  stage("Scorch", S.scorch(74));
  stage("Embers", S.embers(75), { render: "blend" });
  stage("IcePatch", S.icePatch(76));
  stage("SnowDrift", S.snowDrift(77));
}

console.log(results.join("\n"));
console.log(`\n${results.length} sheets -> ${OUT}\npreviews -> ${PREVIEW}`);
