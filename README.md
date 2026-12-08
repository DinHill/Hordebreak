# Hordebreak

A survivor-like roguelite made in Unity 6.6. You only move; your weapons fire on their own. Kill the horde,
collect XP gems, level up, pick upgrades, and survive ten minutes.

**Status:** v0.0.1, the playable foundation: the full run loop in one arena with placeholder art.

## Play it

1. Install **Unity 6000.6.6f1** (Unity 6.6) with Unity Hub, [Git for Windows](https://git-scm.com/downloads/win)
   (with Git LFS) and [Python 3](https://www.python.org/) (the Claude Code studio tooling needs it).
2. Clone the repo and run the one-time [Git setup](docs/unity-guide.md#git-setup).
3. In Unity Hub, choose **Add > Add project from disk** and pick the folder. The first import takes a few minutes.
4. Press **Play**. Play always starts `Assets/_Project/Scenes/Game.unity`.

| Action | Keyboard | Gamepad |
|---|---|---|
| Move | WASD or arrow keys | Left stick |
| Pick an upgrade | Click, or 1, 2, 3 | West, North, East |
| Pause | Esc | Start |
| Restart after a run | Enter or Space | South |

## What is in v0.0.1

- **The run:** a 10-minute timer, a win when it runs out, a loss at zero health, and an end screen with a restart.
- **The horde:** four enemy types (Shambler, Runner, Brute and the Warden boss) on a wave table that ramps
  up over the run, with up to 600 enemies at once.
- **Weapons:** Arc Bolt (aims at the nearest enemy), Nova Ring (a ring burst) and Shard Fan (a spread where
  you move).
- **Progression:** XP gems with a pickup magnet, an XP curve, and level-ups that offer 3 weighted upgrades
  from a pool of 13.
- **HUD:** XP bar, level, timer, kills, weapons, health, and the level-up, pause and end screens (UI Toolkit).
- **Performance by design:** enemies, projectiles and gems are plain objects in pools, moved in one loop each,
  found through a spatial hash grid and drawn with GPU instancing. Nothing is instantiated mid-run.

The design is in [design/game-brief.md](design/game-brief.md).

## Tuning

Every gameplay number lives in a ScriptableObject under `Assets/_Project/ScriptableObjects/`:

| Asset | What it holds |
|---|---|
| `Run/RunConfig` | Run length, arena size, random seed, starting weapon, upgrade pool; links the rest |
| `Run/PlayerConfig` | Health, speed, pickup radius, invulnerability |
| `Run/WaveConfig` | The wave table, horde cap, spawn distance, separation |
| `Run/ProgressionConfig` | The XP curve and choices per level-up |
| `Run/PickupConfig` | Gem cap, magnet speed, look |
| `Enemies/*`, `Weapons/*`, `Upgrades/*` | One asset per enemy, weapon and upgrade |

**Tools > Hordebreak > Build Survivor Content** creates any missing assets and rewires `Game.unity` (the player,
ground, camera, HUD and services). It leaves your tuning alone. The **(Reset Tuning)** entry puts the starter
values back.

## Project layout

```
Assets/_Project/
  Scenes/Game.unity              the one scene
  Scripts/Runtime/
    Bootstrap/                   service framework (GameBootstrapper, ServiceRunner, ServicePriorities)
    Core/                        GameSession, GameInput
    Core/Rules/                  plain C# rules: XP curve, spawn schedule, upgrade roll, stats, health, phases
    Data/                        ScriptableObject types
    Gameplay/                    player, enemies, spawner, weapons, projectiles, pickups, progression, camera
    UI/                          HudView
  Scripts/Editor/                SurvivorContentBuilder, GameSceneAutoOpen
  Tests/EditMode/                unit tests, plus a smoke test that simulates a minute of the real scene
  ScriptableObjects/  Art/  UI/  tuning assets, materials, HUD (UXML, USS)
design/                          game brief
docs/                            Unity guide, architecture, engine reference
.claude/                         Claude Code Game Studios (agents, skills, rules)
```

Systems are services started and updated by one `GameBootstrapper`, in an order set in `ServicePriorities`.
Game code has no `Awake`, `Start` or `Update`. The full guide: [docs/unity-guide.md](docs/unity-guide.md).

## Tests

In Unity: **Window > General > Test Runner > EditMode > Run All**. Headless, with the Editor closed:

```sh
"C:/Program Files/Unity/Hub/Editor/6000.6.6f1/Editor/Unity.exe" -batchmode -runTests -projectPath . -testPlatform EditMode -testResults test-results/editmode.xml
```

## Working on it

- `main` is the stable, playable build. Each version is built on its own branch (`Version_0.0.1`, …) and merged
  into `main` when done.
- Commit as DinHill with the noreply email; one short subject line per commit.
- With Claude Code, open it in this folder and run `/start`, then `/help` or `/next-step` when unsure.
- Changes per version: [CHANGELOG.md](CHANGELOG.md).

## License

[MIT](LICENSE) © 2026 DinHill. The `.claude/` tooling is MIT © 2026 Donchitos; see
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
