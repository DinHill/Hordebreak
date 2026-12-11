# Changelog

All notable changes to Hordebreak. Versions follow `MAJOR.MINOR.PATCH`.

## 0.0.1: The survivor-like foundation (2026-12-08)

- Created from the BaseGameUnity template: Unity 6.6, URP, Input System, UI Toolkit, the service bootstrap,
  EditMode tests and Claude Code Game Studios.
- The run: `GameSession` owns the run phases (Playing, LevelUp, Won, Lost), the run clock, kills and the run's
  random numbers; time freezes during level-ups, pause and the end screen. Enter restarts.
- Player: movement on the ground plane, health, invulnerability after hits, stat upgrades.
- Horde: four enemies (Shambler, Runner, Brute, Warden) on a ramping wave table, up to 600 at once, with
  separation and contact damage; pooled and drawn with GPU instancing.
- Weapons: Arc Bolt (nearest enemy), Nova Ring (radial) and Shard Fan (facing), with pooled projectiles that
  pierce.
- XP gems with a pickup magnet, an XP curve, and level-ups offering 3 weighted upgrades from 13.
- HUD in UI Toolkit: XP bar, level, timer, kills, weapons, health, and the level-up, pause and end screens.
- All tuning in ScriptableObjects; **Tools > Hordebreak > Build Survivor Content** builds the starter content and
  wires `Game.unity`.
- Rules in plain C# with EditMode tests (XP curve, spawn schedule, weighted picks, stats, health, phases), and a
  smoke test that runs a simulated minute of the real scene.

## 0.0.2 to 0.0.4

Weapons and evolutions, the Moonlit look, the voxel world, the lobby and five stages: see the GDD's version history
and the git log.

## 0.0.5: Meta shop, a second hero, options and the web (2026-12-11)

- Meta shop in the lobby: twelve permanent upgrades bought with gold banked from runs (picked-up gold, plus gold
  per kills, per minute and for a win, with Greed on top), each with ranks and rising prices; Refund all.
- Reroll, skip and banish charges on the level-up cards, from the shop, the hero and boss chests; banished items
  leave the run. Second wind revives once with half health.
- Heroes: the Hunter and the Gravedigger (voxel model, Scythe Reap, +30 health, -10% speed), unlocked by
  defeating a Warden and chosen in the lobby.
- Options in the lobby and on pause: volumes, fullscreen, Low quality, pause on focus loss, screen shake, hit
  flash strength, effect opacity (a dithered fade of the player's effects), damage numbers, 75% slow mode, and
  rebindable keys saved with the options.
- Web build: Tools > Hordebreak > Build Web, a Hordebreak page template, and the save kept in browser storage.
- Save file version 2 (shop, hero, boss kills); version 1 files still load. 260 EditMode tests.

## 0.0.6 (in progress)

- Cheat panel (F1, Editor and development builds) in every scene, the lobby included: banked gold, open every
  stage, unlock every hero, a full shop for free, and a fresh save that keeps the options; in a stage, also +3
  reroll, skip and banish charges.
- Removed the drifting ambient layer: falling leaves, ash and snow, and the fog banks blown across by the wind
  (`AmbientService`). The thin leaves flickered at the game's low render resolution, and the layer added draw work
  for little gain. The scene's distance fog and the map's fireflies, wisps and embers stay.
- Cheat speed buttons (x0.5 to x4) now hold through pauses and level-ups, and stack with slow mode: the session
  keeps the cheat speed instead of the panel writing the time scale directly.
