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
