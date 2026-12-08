# Changelog

Changes to the BaseGameUnity template. Versions follow `MAJOR.MINOR.PATCH`.

## 1.0.0 (2026-12-08)

First version, extracted from Hordebreak 0.0.1.

- Unity 6000.6.6f1 setup: URP, Input System only, UI Toolkit, Test Framework, Force Text, visible meta files
- Service framework: `GameBootstrapper`, `ServiceRunner`, `ServiceRegistry`, `ServicePriorities` (core, world,
  gameplay and presentation bands), `IGameService` / `ITickService` / `ILateTickService`
- Starter code: `GameSession`, `GameInput`, `PoolPrewarm`, `SpatialHashGrid`, `GameSceneAutoOpen`
- `Game.unity` with `Systems/Game`, `Environment/Sun`, `UI`, `Main Camera`
- EditMode tests for the bootstrap, the scene, `GameSession` and `SpatialHashGrid`
- Claude Code Game Studios v1.3.0, configured for Unity
- `tools/new-game.sh` to name a new game; the unified workflow in `docs/unity-guide.md`
