# BaseGameUnity

A Unity 6.6 starting point for every new game: the project setup, folder structure, service framework and
development workflow, already wired together. Click **Use this template** (or clone it), run one script to name
the game, and start building.

## What's inside

- **Unity 6000.6.6f1** with URP, the Input System (new only), UI Toolkit and the Test Framework; Force Text
  serialization and visible meta files
- **The service framework** (`Scripts/Runtime/Bootstrap/`): one `GameBootstrapper` starts and updates every system
  in an order you set per service in the Inspector; no `Awake`/`Start`/`Update` in game code; services find each
  other through a registry, not singletons
- **Starter code:** `GameSession` (the first service: pausing, and the pattern to copy), `GameInput` (all input in
  one place), `PoolPrewarm` and `SpatialHashGrid` (for crowds of enemies or bullets), and an editor tool that makes
  Play always start `Game.unity`
- **A scene** (`Game.unity`) with the bootstrapper wired up: `Systems/Game`, `Environment/Sun`, `UI`, `Main Camera`
- **EditMode tests** for the framework, including one that fails if the scene loses a service
- **The folder structure** under `Assets/_Project/` (Scenes, Scripts by layer, Tests, ScriptableObjects, Prefabs,
  Art, UI)
- **[Claude Code Game Studios](https://github.com/Donchitos/Claude-Code-Game-Studios) v1.3.0** in `.claude/`:
  49 specialist agents, skills, hooks and rules, configured for Unity in `project.yaml`
- **Git setup:** a Unity `.gitignore`, Git LFS for binaries, and Unity Smart Merge for scenes and prefabs
- **One workflow** for every game: [docs/unity-guide.md](docs/unity-guide.md)

## Make a new game

1. On GitHub, click **Use this template > Create a new repository** and name it after the game (or clone this repo
   into a new folder and point it at a new remote).
2. Clone the new repo, then from its folder, in Git Bash, with Unity closed:

   ```sh
   bash tools/new-game.sh MyGame "My Game"
   ```

   `MyGame` becomes the namespaces and assemblies (`MyGame.Runtime`, `MyGame.Core`, …); `"My Game"` is the product
   name. The script also gives the project its own Unity project ID, writes a starter README and CHANGELOG, and
   deletes itself.
3. Follow the steps it prints: the one-time Git setup, open in Unity Hub, commit, then `/start` in Claude Code.

## Requirements

- Unity 6000.6.6f1 (Unity 6.6) via Unity Hub
- [Git for Windows](https://git-scm.com/downloads/win) (Git Bash, Git LFS): the studio hooks run in Git Bash
- [Python 3](https://www.python.org/): the studio tooling reads `project.yaml` with it

## Keeping games in sync

Improvements to the framework or workflow go here first, in BaseGameUnity, then into each game by hand (copy the
changed files and rename `BaseGame` to the game's name). Record template changes in [CHANGELOG.md](CHANGELOG.md).

## License

[MIT](LICENSE) © 2026 DinHill. The `.claude/` tooling is MIT © 2026 Donchitos; see
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
