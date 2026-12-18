#!/usr/bin/env node
// Builds Hordebreak's pixel art into Assets/_Project/Art/Pixel/: sprite sheets (PNG) and their frame data (.sheet.json).
//
//   node tools/pixelart/build.mjs            everything
//   node tools/pixelart/build.mjs Vfx Map    only these groups (Actors, Hero, Weapons, Hostile, Vfx, Zones, Pickups, Map,
//                                            Stages, Icons, Ui)
//
// Effects, enemies and pickups come from pixelfx (https://github.com/patch-gg/pixelfx, MIT), pinned below and cloned
// into tools/pixelart/.pixelfx on first run. The hero is pixelfx's rigged character, recolored. The graveyard (ground,
// props, decals) is drawn in lib/graveyard.mjs. Preview strips go to tools/pixelart/preview/ (gitignored): look at them.
// Then in Unity: Tools > Hordebreak > Build Survivor Content turns every .sheet.json into a SpriteSheet asset.

import { existsSync } from "node:fs";
import { spawnSync } from "node:child_process";
import { dirname, join } from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";
import { clipFrames, cropFrames, fromPixelfx, rotateFramesCCW, stackFrames, writeContact, writePlain, writeSheet } from "./lib/sheet.mjs";
import { renderHero } from "./lib/hero.mjs";
import * as G from "./lib/graveyard.mjs";
import * as S from "./lib/stages.mjs";
import * as C from "./lib/cues.mjs";
import * as P from "./lib/projectiles.mjs";
import * as GR from "./lib/ground.mjs";
import * as GT from "./lib/gate.mjs";
import * as I from "./lib/icons.mjs";
import * as U from "./lib/ui.mjs";
import * as M from "./lib/palette.mjs";

const HERE = dirname(fileURLToPath(import.meta.url));
const PROJECT = join(HERE, "..", "..");
const OUT = join(PROJECT, "Assets", "_Project", "Art", "Pixel");
const PREVIEW = join(HERE, "preview");
const PIXELFX = join(HERE, ".pixelfx");
const PIXELFX_REPO = "https://github.com/patch-gg/pixelfx";
const PIXELFX_COMMIT = "5294518ce7c72e48b6100a744596e0acf57f2826";

/** Effect time (s) at which pixelfx's lightning strike touches the ground: both its sheets start there (0.0.8). */
const STRIKE_LANDS = 0.8;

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

  // 0.0.4 hybrid look: solid things (bodies, props, the gem) are voxels (tools/voxelart/build.py);
  // energy (bolts, flame, light, smoke, hits) stays pixelfx art, drawn in the 3D world as camera-facing sprites that glow.
  // Projectiles: loops that fly with the bullet. They face right; the game rolls them to the flight direction on screen.
  { group: "Weapons", name: "ArcBolt", id: "projectiles/plasma-shot", render: "blend", opts: { palette: PAL.electric, size: 4 } },
  { group: "Weapons", name: "NovaDisc", id: "projectiles/energy-disc", render: "blend", opts: { palette: GOLD.slice(0, 7), size: 6, teeth: 6 } },
  { group: "Weapons", name: "IceShard", id: "ice/ice-lance", render: "blend", opts: { length: 16 } },
  { group: "Weapons", name: "Fireball", id: "fire/fireball", render: "blend", opts: { radius: 4 } },
  { group: "Weapons", name: "SpiritOrb", id: "arcane/arcane-orb", render: "blend", opts: { palette: CYAN }, clip: [20, 16, 116, 86], pivot: [68, 51] },
  // The Seeker Skull's ghostfire and its evolution's wisp are drawn in code (lib/projectiles.mjs, 0.1), below.

  // One-shot effects.
  { group: "Vfx", name: "ZapHit", id: "lightning/zap-hit", render: "blend", speed: 1.6 },
  { group: "Vfx", name: "SparkGold", id: "impacts/hit-spark", render: "blend", opts: { palette: GOLD.slice(1, 8) } },
  { group: "Vfx", name: "SparkIce", id: "impacts/hit-spark", render: "blend", opts: { palette: ICE.slice(1, 8) } },
  { group: "Vfx", name: "ManaBurst", id: "arcane/mana-burst", render: "blend", speed: 1.6, opts: { palette: GOLD } },
  { group: "Vfx", name: "Poof", id: "spawn/poof", render: "blend", speed: 1.8 },
  { group: "Vfx", name: "BossDeath", id: "shadow/dark-explosion", render: "blend", speed: 1.2, floorCut: 14 },
  // floorCut: its rift is an ellipse drawn side-on, a sliver once laid flat; the rift lies flat as PortalGround (0.1)
  { group: "Vfx", name: "BossPortal", id: "spawn/spawn-portal", render: "blend", speed: 1.2, floorCut: 9 },
  { group: "Vfx", name: "HurtFlash", id: "impacts/hit-flash", render: "blend" },
  { group: "Vfx", name: "LevelUp", id: "ui/level-up", render: "blend", floorCut: 10 },
  { group: "Vfx", name: "FireBlast", id: "explosions/small-explosion", render: "blend", speed: 2.4, opts: { size: 0.8 }, floorCut: 4 },
  // skip: opens on the bolt touching down, so the sheet lands with the strike's damage (no fall, no charging sigil)
  { group: "Vfx", name: "LightningStrike", id: "lightning/lightning-strike", render: "blend", speed: 1.6, skip: STRIKE_LANDS, floorCut: 9 },
  { group: "Vfx", name: "ScytheReap", id: "melee/scythe-reap", render: "blend", speed: 1.5, turn: true, pivot: [91, 46] }, // pivot: inside the crescent, so the blade sweeps ahead
  { group: "Vfx", name: "SkullHit", id: "impacts/hit-spark", render: "blend", opts: { palette: PAL.arcane.slice(1, 8) } },
  { group: "Vfx", name: "OrbHit", id: "impacts/hit-spark", render: "blend", opts: { palette: CYAN.slice(1, 8) } },
  { group: "Vfx", name: "CollectBurst", id: "pickups/collect-burst", render: "blend", speed: 1.6, opts: { palette: CYAN } },

  // Zones: ground loops a weapon leaves (aura, clouds). The game sizes and times them.
  { group: "Zones", name: "HolyAura", id: "arcane/rune-circle", render: "blend", opts: { palette: GOLD }, clip: [0, 58, 136, 100] },
  // floorCut: its floor band stood up as a card; the floor lies flat as CloudGround (lib/ground.mjs, 0.1)
  { group: "Zones", name: "PoisonCloud", id: "nature/poison-cloud", render: "blend", opts: { spread: 0.5 }, floorCut: 3 },

  // Hostile: the enemies' projectiles. Loops that face right, like the Weapons, in colours the player's never use.
  { group: "Hostile", name: "EnemyOrb", id: "arcane/arcane-orb", render: "blend", opts: { palette: M.HOSTILE_ORB }, clip: [20, 16, 116, 86], pivot: [68, 51] },
  { group: "Hostile", name: "EnemyFire", id: "fire/fireball", render: "blend", opts: { palette: M.HOSTILE_FIRE, radius: 4 } },
  { group: "Hostile", name: "EnemyIce", id: "ice/ice-lance", render: "blend", opts: { palette: M.HOSTILE_ICE, length: 12 } },
  { group: "Hostile", name: "EnemyToll", id: "projectiles/energy-disc", render: "blend", opts: { palette: M.HOSTILE_TOLL, size: 7, teeth: 10 } },

  // One-shots for evolutions, chests and elites. skip: seconds of the effect dropped from its start (the firework's
  // climbing shell). under: a second effect drawn beneath, its origin `at` from this one's.
  // Break the horde's blast at the hero (0.1): the plasma explosion in ice and white.
  { group: "Vfx", name: "BreakCore", id: "explosions/plasma-explosion", render: "blend", speed: 1.3, until: 1.1, opts: { palette: ICE.slice(1), accent: ["#162c5c", "#58b4ec", "#9bdcff", "#d8f4ff", "#ffffff"] } },
  { group: "Vfx", name: "EvolutionBurst", id: "explosions/plasma-explosion", render: "blend", speed: 1.2, until: 1.25, opts: { palette: M.GOLD_UP, accent: M.VIOLET_UP } },
  { group: "Vfx", name: "ChestOpen", id: "explosions/firework-burst", render: "blend", speed: 1.6, skip: 0.42, until: 2.5, opts: { palette: M.GOLD_UP.slice(1), core: M.GOLD_UP } },
  { group: "Vfx", name: "EliteDeath", id: "spawn/poof", render: "blend", speed: 1.3, opts: { palette: M.ELITE_SMOKE, stars: ["#d42a30", "#ffe066", "#ffffff"] },
    under: { id: "explosions/firework-burst", speed: 1.8, skip: 0.42, until: 2.4, at: [0, -17], opts: { palette: M.ELITE_SPARKS, core: M.GOLD_UP } } },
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
/**
 * An effect's frames at `fps` playback, `speed` times faster, its first `skip` seconds (of effect time) dropped and,
 * with `until`, everything after that many seconds cut, the last frames fading out so the cut never pops.
 */
const renderFx = async ({ id, opts, speed = 1, skip = 0, until }, fps) => {
  const fx = await fxlib.loadEffect(id, join(PIXELFX, "src", "fx"));
  const r = fxlib.renderFrames(fx, { fps: fps / speed, options: opts, actor: false, bg: "none" });
  let frames = fromPixelfx(r);
  if (until !== undefined) {
    frames = frames.slice(0, Math.round((until * fps) / speed) + 1);
    const fade = Math.min(5, frames.length - 1);
    frames.slice(-fade).forEach((f, i) => { const k = (fade - i) / (fade + 1); for (let p = 3; p < f.data.length; p += 4) f.data[p] = Math.round(f.data[p] * k); });
  }
  return { fx, frames: frames.slice(Math.round((skip * fps) / speed)) };
};
for (const e of EFFECTS) {
  if (!wanted(e.group)) continue;
  const fx = await fxlib.loadEffect(e.id, join(PIXELFX, "src", "fx"));
  const fps = e.fps ?? fx.meta.fps;
  let { frames } = await renderFx(e, fps);
  let pivot = e.pivot ?? fx.meta.origin;
  const render = e.render ?? "cutout";
  if (e.clip) clipFrames(frames, e.clip);
  // floorCut: the floor band is cut off a standing sheet (its floor squashed side-on would stand up as a card); the
  // floor is drawn again top-down, lying flat, by its ground sheet (lib/ground.mjs, paired in SpriteSheetLibrary)
  if (e.floorCut !== undefined) clipFrames(frames, [0, 0, frames[0].w, Math.round(pivot[1] - e.floorCut)], 4);
  if (e.under) {
    const u = await renderFx(e.under, fps);
    ({ frames, pivot } = stackFrames(u.frames, u.fx.meta.origin, frames, pivot, e.under.at));
  }
  if (e.turn) ({ frames, pivot } = rotateFramesCCW(frames, pivot));
  if (e.outline) for (const f of frames) f.outline(M.INK);
  const cropped = cropFrames(frames, pivot, { minAlpha: render === "cutout" ? 90 : 10 });
  emit(e.group, e.name, cropped.frames, {
    fps, loop: !!fx.meta.loop, pivot: cropped.pivot, source: `pixelfx:${e.id}`, render, animate: !!e.animate,
  });
}

// ---- projectiles drawn in code (lib/projectiles.mjs): the Seeker Skull's ghostfire and the Will-o'-Wisp (0.1)
if (wanted("Weapons")) {
  const shot = (name, art) =>
    emit("Weapons", name, art.frames, { fps: art.fps, loop: art.loop, pivot: art.pivot, source: "hordebreak:projectiles", render: "blend", straight: true });
  shot("SkullFire", P.skullFire()); // the voxel skull (Proj_SeekerSkull) flies at its head
  shot("Wisp", P.wisp());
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

// ---- cues drawn in code (lib/cues.mjs): the elite's ring, boss warnings, the chest's beam, the slam's shockwave
const cue = (group, name, art, { animate = false } = {}) =>
  emit(group, name, art.frames, { fps: art.fps, loop: art.loop, pivot: art.pivot, source: "hordebreak:cues", render: "blend", animate, straight: true });
if (wanted("Zones")) {
  cue("Zones", "EliteAura", C.eliteAura());
  cue("Zones", "Telegraph", C.telegraph());
  cue("Zones", "TelegraphLine", C.telegraphLine());
  cue("Zones", "EmberMark", C.emberMark());
  cue("Zones", "KeeperRing", C.keeperRing());
  cue("Zones", "HeroRing", C.heroRing()); // the ring under the hero (0.1 readability)
  cue("Zones", "GemGlow", C.gemGlow()); // the light pools under collectibles (0.1 readability)
  cue("Zones", "DropGlow", C.dropGlow());
  cue("Zones", "ChestGlow", C.chestGlow());
  cue("Zones", "CloudGround", GR.cloudGround()); // the poison cloud's floor, flat under it (0.1)
}
if (wanted("Vfx")) {
  cue("Vfx", "SlamImpact", C.slamImpact());
  cue("Vfx", "EmberImpact", C.emberImpact());
  cue("Vfx", "BreakWave", C.breakWave()); // Break the horde's shockwave front (0.1)
  // the floors of the standing effects, flat on the ground (0.0.7)
  cue("Vfx", "StrikeGround", GR.strikeGround({ skip: STRIKE_LANDS }));
  cue("Vfx", "BlastGround", GR.blastGround());
  cue("Vfx", "VoidGround", GR.voidGround());
  cue("Vfx", "LevelUpGround", GR.levelUpGround());
  cue("Vfx", "PortalGround", GR.portalGround()); // the boss portal's rift, flat under its smoke and sparks (0.1)
}
// ---- the lobby's stage gates (lib/gate.mjs, 0.1): greys and whites, tinted per stage in the game
if (wanted("Map")) {
  cue("Map", "GateVeil", GT.gateVeil());
  cue("Map", "GateSwirl", GT.gateSwirl());
}

// ---- plain images, no sheet: the HUD's icons (lib/icons.mjs) and its 9-slice frames (lib/ui.mjs)
const plain = (group, items, scale) => {
  for (const [name, img] of items) writePlain(encodePNG, join(OUT, group), name, img);
  writeContact(encodePNG, join(PREVIEW, `${group}.png`), items, scale);
  results.push(`${group}  ${items.length} images`);
};
if (wanted("Icons")) plain("Icons", I.icons(), 4);
if (wanted("Hud")) plain("Hud", [["ImpactLines", C.impactLines()]], 2); // Break the horde's impact frame (0.1)
if (wanted("Ui")) {
  const ui = U.frames();
  plain("Ui", ui, 4);
  writeContact(encodePNG, join(PREVIEW, "Ui-9slice.png"), [["demo", U.sliceDemo(ui)]], 3, 400);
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
