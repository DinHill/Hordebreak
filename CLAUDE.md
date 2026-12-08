# Claude Code Game Studios -- Game Studio Agent Architecture

Indie game development managed through 49 coordinated Claude Code subagents.
Each agent owns a specific domain, enforcing separation of concerns and quality.

## Technology Stack

- **Engine**: Unity 6000.6.6f1 (Unity 6.6)
- **Language**: C#
- **Version Control**: Git with trunk-based development
- **Build System**: Unity Build Pipeline
- **Asset Pipeline**: Unity Asset Import Pipeline + Addressables

> **Note**: Engine-specialist agents exist for Godot, Unity, and Unreal with
> dedicated sub-specialists. Use the set matching your engine.

## Project Structure

@.claude/docs/directory-structure.md

## Engine Version Reference

<!-- ENGINE-REFERENCE-IMPORT: the line under this comment is engine-specific,
     and there is none until an engine is set. /setup-engine, the grow's record
     step and /project-settings (engine.name) write
     @docs/engine-reference/<engine>/VERSION.md here for the chosen engine. Skills
     that need the pinned version read that file on demand either way. -->
@docs/engine-reference/unity/VERSION.md


## Technical Preferences

`project.yaml` at the repo root is the primary config store — engine, specialists,
naming, platform, performance, modes. Skills resolve it via `resolve_config`
(see `.claude/docs/config-resolution.md`).

`.claude/docs/technical-preferences.md` is the **legacy fallback**, read on demand
when a key is absent from `project.yaml`. It is not imported here: before
`/setup-engine` runs it is almost entirely `[TO BE CONFIGURED]` placeholders, and
after it runs `project.yaml` holds the real values.

## Coordination Rules

@.claude/docs/coordination-rules.md

## Collaboration Protocol

**User-driven collaboration, not autonomous execution.**
Every task follows: **Question -> Options -> Decision -> Draft -> Approval**

- Agents MUST ask "May I write this to [filepath]?" before using Write/Edit tools
  (exempt: `active.md` appends, agent memory, a subagent's new file at the path
  its orchestrating skill named; see `.claude/rules/agent-memory.md`)
- Agents MUST show drafts or summaries before requesting approval
- Multi-file changes require explicit approval for the full changeset
- No commits without user instruction
- A skipped or dismissed question is not an answer: act on nothing, re-ask in
  plain text and wait
- Started outside this file's folder? Warn first: hooks, deny rules and the
  ask-first mode load only when Claude Code starts here

See `docs/COLLABORATIVE-DESIGN-PRINCIPLE.md` for full protocol and examples.

> **First session?** Say "make me a game" (`/prototype`), or run `/start` to begin
> the guided onboarding flow.

## Coding Standards

@.claude/docs/coding-standards.md

## Context Management

Read `.claude/docs/context-management.md` on demand — it is a reference, not
session context. Two of its conventions are load-bearing and cited by name
elsewhere in the repo, so they are restated here rather than lost:

- **`production/session-state/active.md` is the session checkpoint.** The file is
  the memory, not the conversation. Read it first after any compaction, crash, or
  `/clear`.
- **Helpers in `.claude/scripts/` emit observations, never verdicts.** A script
  that scores or judges will eventually contradict a mode or override it cannot
  see. (Cited by `artifact-check.sh` and `adr-dep-graph.sh`.)


## Project: Hordebreak

Owner: DinHill. Built from the BaseGameUnity template; every game made from it shares this layout, framework
and workflow. See [README.md](README.md) and [docs/unity-guide.md](docs/unity-guide.md) (the unified workflow).

### Layout

- Code root `Assets/` (engine default). Game code: `Assets/_Project/Scripts/Runtime/`, the `Hordebreak.Runtime`
  assembly, one folder and namespace per layer: `Hordebreak.Bootstrap`, `.Core`, `.Data`, `.Gameplay`, `.UI`.
  Editor tools: `Hordebreak.Editor` (menu **Tools > Hordebreak**).
- Tests: `Assets/_Project/Tests/EditMode/`, the `Hordebreak.Tests.EditMode` assembly (`engine.test_root` in
  `project.yaml`).
- Assets: `Art/`, `Prefabs/`, `ScriptableObjects/`, `UI/` (UXML, USS, `PanelSettings`), `Scenes/Game.unity`.
- Scene hierarchy: `Systems/Game` (`GameBootstrapper` + every service), `Environment/`, `UI/`, `Main Camera`.

### Architecture rules

- **No Unity `Awake`/`Start`/`Update`/`LateUpdate` in game code.** Every system is a MonoBehaviour service that
  implements `IGameService` (plus `ITickService` / `ILateTickService`). `GameBootstrapper` starts and ticks them
  in priority order (`ServicePriorities.cs`). Services fetch each other in `Initialize` via `services.Get<T>()`.
  `GameSession` is the reference service.
- **No instantiation mid-run.** Anything spawned in numbers comes from an `ObjectPool`, filled before play
  with `PoolPrewarm`.
- **Data in ScriptableObjects, rules in plain C#.** Rules with no scene dependencies stay pure so EditMode
  tests cover them.
- Input: the Input System package only, through `GameInput`. UI: UI Toolkit with `UI/PanelSettings`.
- Log with a `[Hordebreak]` prefix. When renaming or moving a script or asset, move its `.meta` with it.

### Verifying changes

Claude cannot press Play. After a change, the user plays and pastes Console errors back, or, with the Editor
closed, the EditMode tests run headless (`commands.test` in `project.yaml`).

### Git

- Commit as DinHill with the noreply email; never with a work identity.
- Commit messages: one short, clean subject line. No AI attribution or Co-Authored-By trailers.
- `main` is the stable base; new work goes on a version branch (`version/0.0.2`), merged back when done.
