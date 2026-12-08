# Hordebreak: Unity guide

How every game made from the BaseGameUnity template is laid out, built and worked on. Keep this file current as
the game grows: add each new service to the start and update order table.

## Open the project

1. Install **Unity 6000.6.6f1** (Unity 6.6) with Unity Hub, [Git for Windows](https://git-scm.com/downloads/win)
   (Git Bash and Git LFS) and [Python 3](https://www.python.org/) (the studio tooling reads `project.yaml` with it).
2. Run the [Git setup](#git-setup) once per clone.
3. In Unity Hub, choose **Add > Add project from disk** and pick the project folder.
4. Press **Play**. Play always starts `Assets/_Project/Scenes/Game.unity`, and the Console shows the start and
   update order of every service.

## Folder structure

| Path | What goes there |
|---|---|
| `Assets/_Project/Scenes/` | `Game.unity` (first in the build list) and any other scenes |
| `Assets/_Project/Scripts/Runtime/Bootstrap/` | The service framework: `GameBootstrapper`, `ServiceRunner`, `ServiceRegistry`, `ServicePriorities`, `IGameService` |
| `Assets/_Project/Scripts/Runtime/Core/` | Session and rules with no scene dependencies: `GameSession`, `GameInput`, config, save data |
| `Assets/_Project/Scripts/Runtime/Data/` | ScriptableObject definitions (one class per data type) |
| `Assets/_Project/Scripts/Runtime/Gameplay/` | Gameplay services and helpers (`PoolPrewarm`, `SpatialHashGrid`) |
| `Assets/_Project/Scripts/Runtime/UI/` | UI services that fill in UI Toolkit documents |
| `Assets/_Project/Scripts/Editor/` | Editor-only tools (`GameSceneAutoOpen`, debug menus under **Tools > Hordebreak**) |
| `Assets/_Project/Tests/EditMode/` | EditMode tests, one file per class or system |
| `Assets/_Project/ScriptableObjects/` | The tuning assets made from the `Data/` classes, one subfolder per type |
| `Assets/_Project/Prefabs/`, `Art/` | Prefabs, one subfolder per category; `Art/Materials`, `Art/Textures`, and so on |
| `Assets/_Project/UI/` | `PanelSettings` (1280×720 reference, match 0.5), `Themes/RuntimeTheme.tss`, UXML and USS |
| `Assets/Settings/` | URP pipeline and renderer assets used by Project Settings > Graphics |
| `design/` | Game brief, design documents (GDDs) and the entity registry |
| `docs/` | This guide, architecture decisions, the Unity 6 API reference (`engine-reference/unity/`) |
| `production/` | Sprints, milestones, releases; `session-state/` is local-only |
| `.claude/` | Claude Code Game Studios: agents, skills, hooks, rules |

Assemblies: `Hordebreak.Runtime` (everything under `Scripts/Runtime`), `Hordebreak.Editor` and
`Hordebreak.Tests.EditMode`. Namespaces follow the folders: `Hordebreak.Core`, `Hordebreak.Gameplay`, and so on.

## The scene

| Hierarchy | What it is |
|---|---|
| `Systems/Game` | The `GameBootstrapper` and every service component |
| `Environment/` | Level geometry, the `Sun` light, obstacles |
| `UI/` | `UIDocument` objects (each with `UI/PanelSettings`) and the UI services that fill them in |
| `Main Camera` | The camera; a camera service updates in late tick |

Things spawned in numbers (enemies, bullets, pickups) are not in the scene: they come from pools.

## The service framework (start and update order)

Nothing in game code uses Unity's own `Awake`, `Start`, `Update` or `LateUpdate`. The **GameBootstrapper** on
`Systems/Game` finds every `IGameService` in the scene, registers them all, starts them in **Start Priority** order,
then updates them each frame in **Tick Priority** order (and **Late Tick Priority** after that). Lower goes first.

**Add a service:**

1. Make a MonoBehaviour that implements `IGameService` (plus `ITickService` / `ILateTickService` to update).
   Copy the pattern from `GameSession`: `startPriority` / `tickPriority` fields under a **Bootstrap** header,
   defaulting to a constant in `ServicePriorities`.
2. Add its constants to `ServicePriorities.cs` inside the right band: core 0+, world 50+, gameplay 100+,
   presentation 200+.
3. Fetch other services in `Initialize(ServiceRegistry services)` with `services.Get<T>()` (required) or
   `services.TryGet(out T x)` (optional). Every service is registered before any starts.
4. Put the component on `Systems/Game` (or anywhere in the scene) and add its name to the `expected` list in
   `BootstrapTests.GameScene_BootstrapperFindsEveryService`.
5. Add a row to the table below.

**Change the order:** select the service and edit **Bootstrap > Start Priority / Tick Priority** (applies to that
scene), or change the default in `ServicePriorities.cs`. Right-click the GameBootstrapper header >
**Log Service Order** to see the order without playing.

| Service | Start | Update |
|---|---|---|
| `GameSession` | 0 | 0 (input, pause, phases, run clock) |
| `PlayerService` | 100 | 100 (move, regen) |
| `PickupService` | 105 | 150 (gem magnet, collect) |
| `EnemyService` | 110 | 120 (move, contact damage, grid) |
| `EnemySpawner` | 120 | 110 (wave table) |
| `ProjectileService` | 130 | 140 (fly, hit) |
| `WeaponService` | 140 | 130 (cooldowns, fire) |
| `ProgressionService` | 150 | 160 (level-ups) |
| `CameraFollow` | 200 | late 0 (follow player) |
| `HudView` | 210 | 200 (HUD, overlays) |

## Rules every game follows

- **Data in ScriptableObjects.** Numbers a designer might tune live in assets under `ScriptableObjects/`, never
  as literals in gameplay code.
- **Rules in plain C#.** Logic with no scene dependencies (timers, XP curves, upgrade rolls, geometry) lives in
  plain classes, so EditMode tests can cover it without a scene.
- **No instantiation mid-run.** Use `UnityEngine.Pool.ObjectPool` and fill it before play with `PoolPrewarm.Fill`.
- **One loop for crowds.** Hundreds of similar things (enemies, bullets) are plain objects moved by one service,
  not a MonoBehaviour each. `SpatialHashGrid` answers "what is near here" queries.
- **Input through `GameInput`**, the only class that reads devices. **UI Toolkit** for UI.
- **Tests with every rule change.** EditMode tests sit beside the others in `Tests/EditMode/`.

## Git setup

Run these once per clone, from the project folder:

```sh
git lfs install
git config merge.unityyamlmerge.name "Unity SmartMerge"
git config merge.unityyamlmerge.driver "'C:/Program Files/Unity/Hub/Editor/6000.6.6f1/Editor/Data/Tools/UnityYAMLMerge.exe' merge -p %O %B %A %A"
git config merge.unityyamlmerge.recursive binary
git config user.name DinHill
git config user.email 151120892+DinHill@users.noreply.github.com
```

- **Git LFS** stores images, audio, models, fonts and native plugins (see `.gitattributes`).
- **Smart Merge** merges scenes, prefabs and assets by their YAML structure.
- **Public repos only:** if a push fails with "You must have push access to verify locks", Git LFS is checking
  file locks without signing in. Turn that check off for the repo:
  `git config lfs.https://github.com/<owner>/<repo>.git/info/lfs.locksverify false`
- Keep **Asset Serialization** on **Force Text** and **Version Control** on **Visible Meta Files** (both set).

## Workflow

### Branches and versions

- `main` is always a playable, tested build.
- Each version is worked on in a branch named `Version_X.Y.Z` (for example `Version_0.0.2`), merged into `main`
  when it is done and its tests pass, then tagged `vX.Y.Z`.
- The version number lives in **Project Settings > Player > Version** and in `CHANGELOG.md`; keep them equal.

### Commits

- One short, clean subject line that says what changed ("Add boss phase two", "Fix pickup magnet range").
- No AI attribution or Co-Authored-By trailers.
- Commit as DinHill with the noreply email, never with a work identity.

### Each change

1. Plan it with the studio when it is more than a tweak (below).
2. Make the change; keep data in ScriptableObjects and rules in plain C#.
3. Run the EditMode tests (**Window > General > Test Runner > EditMode > Run All**, or `commands.test` in
   `project.yaml` with the Editor closed).
4. Play it in the Editor and check the Console.
5. Update `CHANGELOG.md` and this guide's service table if a service was added.

### With Claude Code Game Studios

Open Claude Code **in the project folder**, so the hooks and rules load.

- `/start` once per new game: onboarding, and the review rigor and automation level in `project.yaml`.
- `/brainstorm` or `/prototype` to find the game; `/design-system` and `/quick-design` for design documents.
- `/create-epics`, `/create-stories` and `/sprint-plan` to plan a version; `/code-review` and `/smoke-check` before
  merging; `/write-changelog` and `/release-checklist` to ship.
- `/help` or `/next-step` whenever you are unsure what comes next.
- The full flow: [WORKFLOW-GUIDE.md](WORKFLOW-GUIDE.md).
