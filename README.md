# Hordebreak

A survivor-like roguelite made in Unity 6.6. You move; your weapons fire on their own. Kill the horde, collect XP
gems, level up, pick upgrades, and survive ten minutes until dawn; then leave with the win or stay the night in
endless mode until the Sexton comes for you. When your kills fill the Break meter, press Space to break
the horde. Each run rolls a weather that sweeps in three times as the night deepens: fog, rain, wind, an ash storm
or a blizzard. Three times a run a graveyard keeper offers a deal: hold its ring under a curse for a reward.

**Status:** v0.1, the vertical slice, done (2026-12-16) and deployed to its itch.io page: a title screen, a lobby and five stages with the full survivor build, Break the horde, the Weather system, Graveyard keepers, dawn and
endless mode, breakable lanterns with food and the Vacuum, a meta shop, reroll, skip and banish, four heroes, layered music, full options with gamepad rebinding and readability settings, and a web build for desktop browsers. Polished on 2026-12-17: hazard ground that reads at a glance, and a 1:46 trailer cut
from real runs. The full design is in the GDD (Google Doc)
and every number in the balance sheet (Google Sheet); see [design/game-brief.md](design/game-brief.md) for the
short version.

## Trailer

<!-- Put the trailer here: on GitHub, edit this file, delete the line below, and drag
     production/media/Hordebreak_trailer_readme.mp4 into its place. -->
TRAILER VIDEO GOES HERE

1:46, recorded from real runs at normal speed: the five stages, their weather and hazards, Break the horde, a
Graveyard keeper's deal, both bosses and dawn.

## Play it

**[Play Hordebreak in your browser on itch.io](https://dinhill.itch.io/hordebreak)**: free, nothing to install.
It runs in desktop browsers with a keyboard and mouse or a gamepad, and the save stays in that browser.

| Action | Keyboard and mouse | Gamepad |
|---|---|---|
| Move | WASD or arrow keys | Left stick |
| Enter a stage (lobby) | Walk onto a gate, then Enter or Space; or 1 to 5 | Walk onto a gate, then South |
| Break the horde (meter full) | Space | South |
| Pick an upgrade | Click, or 1, 2, 3 | West, North, East |
| Reroll, skip, banish the cards | R, X, B | LB, South, RB |
| Shop, heroes, options (lobby) | Tab, H, O | Select, North, West |
| Move through a lobby menu | Movement keys, then Enter | D-pad, then South |
| Pause, options | Esc | Start |
| At dawn: leave, or stay the night | 1, 2 | West, North |
| Restart after a run | Enter or Space | South |
| Back to the lobby after a run | Esc, or the Lobby button | Start |
| Cheat panel (every build, the web build included) | F1 or ` (backquote; F1 opens the browser's help) | |

Every key can be rebound in **Options > Keys**; gamepad buttons stay fixed.

## Run it from source

1. Install **Unity 6000.6.6f1** (Unity 6.6) with Unity Hub, with the **Web Build Support** module,
   [Git for Windows](https://git-scm.com/downloads/win) (with Git LFS) and [Python 3](https://www.python.org/)
   (the Claude Code studio tooling needs it).
2. Clone the repo and run the one-time [Git setup](docs/unity-guide.md#git-setup).
3. In Unity Hub, choose **Add > Add project from disk** and pick the folder. The first import takes a few minutes.
4. Press **Play**. Play always starts in `Assets/_Project/Scenes/Lobby.unity`.

### The web build

**Tools > Hordebreak > Build Web** (or `commands.build` in `project.yaml`) writes a WebGL build to `Builds/Web`
with the Hordebreak page template. Serve the folder over HTTP to play it, for example
`python -m http.server 8077 --directory Builds/Web`, then open `http://127.0.0.1:8077`. In the browser the save
goes to the browser's storage (IndexedDB), so it stays on that browser and device. There are no touch controls:
on a phone or tablet with no mouse or trackpad, the page says the game needs a keyboard or a gamepad and loads
it only after **Load anyway**.

## What is in it (0.1)

- **Title screen** with Start, Options and Quit, and **music**: each stage's track builds from calm to drums (3:00)
  to full (8:00); the lobby and the bosses have their own.
- **Break the horde** hits harder: a shockwave runs out from the hero and the horde dies as it passes, with a
  white-hot blast, a ring on the ground and a flash of speed lines.
- **Options** in four tabs: resolution, VSync and a frame cap on Windows, a render scale on the web, text and menu
  size, high contrast, colour-blind safe marks, and keyboard and gamepad rebinding with button glyphs.
- **Run log:** every run writes a short JSON log of its level-ups, damage by source and cause of death to the save
  folder's `runlogs`, the data the 0.1 tuning used.
- **Map polish:** the Ashen Abbey's ash is a smouldering crust with glowing molten cracks, embers and smoke; the
  Frostfell ice is glassy black ice that sprays chips when you slide; the Drowned Chapel's water is a teal that
  reads at night, rippling when waded and ringed by raindrops; every water, ash and ice patch has a soft edge rim.
  In the Ossuary Hills a cliff no longer hides the hero or a boss: a pale dithered silhouette shows through. Wind
  blows thin gust lines, and the HUD sits on the centre line on dark plates.

From 0.0.10:


- **Dawn:** at 10:00, once no boss is left, a bell rings and the horde turns to ash. Every gem flies to the hero
  for 10 seconds of harvest, then the hero leaves with the win or stays the night.
- **Endless mode:** staying banks the win first. The waves from 5:00 come round again every five minutes, each
  loop tougher (+50% enemy health) and richer (+25% gold), with one graveyard keeper a loop and the weather still
  blowing. At 20:00 the Sexton, a gaunt bell-ringer, walks in straight at the hero; nothing stops him, and his
  touch ends the night. Each stage card in the lobby keeps the Longest night.
- **Lanterns:** lamp posts, braziers and torches stand lit round the hero, in each stage's style. Any weapon
  breaks one, and it drops floor food (heals 30), gold, or now and then the Vacuum, which pulls in every gem.

From 0.0.9:

- **Four heroes:** the Hunter, the Gravedigger, the Acolyte (Holy Aura, health regeneration) and the Ashwitch
  (Fireball, +15% area), each with a starting weapon and a bonus, unlocked by goals and picked on the lobby's
  Heroes screen. A new stat, Area, grows only the area weapons, and a new level-up card, Breadth, adds to it.

From 0.0.8:

- **Graveyard keepers:** three times a run a keeper rises at a grave altar near the hero and offers two deals, a
  light and a heavy one, or Refuse. A deal is a trial: its curse (faster or tougher enemies, no healing, a
  silenced weapon and more) takes hold, and the hero must stay inside a violet ring round the altar for 45 or 60
  seconds. Pass and the keeper pays (a weapon level, gold, an early evolution, a boss chest and more); step out
  too long and the curse lifts with nothing paid.

From 0.0.7:

- **Weather:** each stage run rolls one of five weathers. Three times a run (around 1:30, 4:00 and 7:00, stronger
  each time) a 15-second warning darkens the sky, shows a countdown under the timer and rumbles, then the weather
  blows for 60 to 75 seconds. Fog closes the sight round the hero; rain slows everyone, speeds up Lightning
  weapons and dampens Fire; wind pushes every shot and drifts the hero and the horde; an ash storm drops burning
  embers that streak down onto gold-ringed marks; a blizzard slows everyone, whites out the edges and makes ice slipperier. Past
  10:00 the weather keeps coming, with shorter gaps. Each has its own screen overlay and sound loop.

From 0.0.6:

- **Break the horde:** kills fill a Break meter above the health bar (it drains after 3 seconds without a
  kill). When it is full, Space (South) fires a burst that kills every ordinary enemy within 20 units, wounds
  elites and bosses, and slows the world to 30% for 1.5 seconds while the hero moves at full speed.

From 0.0.5:

- **Meta shop:** gold banked from every run (what you pick up, plus some for kills, time and a win) buys twelve
  permanent upgrades in the lobby: Might, Armour, Max health, Recovery, Speed, Magnet, Growth, Greed, Reroll,
  Skip, Banish and Second wind. Refund all gives every coin back.
- **Reroll, skip and banish:** charges from the shop, the hero and boss chests, used on the level-up cards.
- **Heroes:** the Hunter, and the Gravedigger (Scythe Reap, +30 health, slower), unlocked by defeating a Warden.
- **Options:** volumes, fullscreen, a Low quality tier, pause when the window loses focus, screen shake, hit
  flash strength, effect opacity, damage numbers, a 75% slow mode, and key rebinding; in the lobby and on pause.
- **Web build** for desktop browsers, with the save kept in browser storage.

Carried over from 0.0.4:

- **A lobby and five stages:** Graveyard Forest, Drowned Chapel (slowing water), Ossuary Hills (cliffs, a flow
  field and falling bones), Ashen Abbey (burning ash) and Frostfell Barrows (sliding ice). Clearing a stage opens
  the next; best times and clears are saved.
- **The run:** ten minutes, a boss at 5:00 and two at 9:00, elites, chests, and a win when the clock runs out.
- **Build:** 10 weapons with levels, 10 passives, 10 evolutions, weapon and passive slots, level-up cards.
- **The horde:** the shared monsters plus each stage's own roster and bosses (Summon, Slam, Charge, Volley and
  Rain attacks), up to 600 at once.
- **Look:** voxel hero, monsters and props under an orthographic isometric camera, moonlight, bloom and fog;
  energy effects are pixel-art sprites standing in the 3D world.
- **Screens:** framed HUD with slots and icons, illustrated cards, chest reveal, boss bar, damage numbers,
  pause options and a game-over screen with best times. Generated sound effects (69 by 0.0.7); music hooks stay silent.
- **Performance by design:** enemies, projectiles, gems and effects are plain objects in pools, moved in one loop
  each, found through a spatial hash grid and drawn with GPU instancing. Nothing is instantiated mid-run.

## Tuning

Every gameplay number lives in a ScriptableObject under `Assets/_Project/ScriptableObjects/`:

| Asset | What it holds |
|---|---|
| `Run/RunConfig` | Run length, arena size, random seed, starting weapon, upgrade pool; links the rest |
| `Run/PlayerConfig` | Health, speed, pickup radius, invulnerability, second wind |
| `Run/MetaShopConfig`, `Meta/*` | End-of-run gold and the shop's upgrades and prices |
| `Heroes/*` | The hero catalog and one definition per hero (weapon, bonus, unlock goal) |
| `Run/WaveConfig` | The wave table, horde cap, spawn distance, separation |
| `Run/ProgressionConfig` | The XP curve, choices per level-up, skip gold |
| `Run/PickupConfig` | Gem cap, magnet speed, look |
| `Run/ChestConfig`, `Run/AudioConfig`, `Run/VfxConfig` | Chest rolls and gold, sound cues, effect cues |
| `Run/BreakConfig` | Break the horde: the meter, the burst and the slow time |
| `Run/WeatherConfig` | The weather's schedule, strengths, speed floor, and each weather's numbers, colours and loop |
| `Run/KeeperConfig` | Graveyard keepers: their windows, deals, curses, rewards and ring, and the endless window |
| `Run/EndlessConfig` | Dawn's harvest, the endless loops' timing, health and gold, and the Sexton |
| `Run/LanternConfig` | Lantern count and spacing, drop odds, food heal, gold, the Vacuum's timing, drop look |
| `Run/CameraConfig`, `Run/MapConfig` | The shared isometric camera, map decor and ambient drift |
| `Stages/*` | The stage catalog and one definition per stage (waves, mood, terrain, roster) |
| `Enemies/*`, `Weapons/*`, `Upgrades/*` | One asset per enemy, weapon and upgrade |

The balance sheet (Google Sheet) is the source of every number; copy a change from it into the asset.

**Tools > Hordebreak > Build Survivor Content** creates any missing assets and rewires the lobby and every stage scene (the
player, ground, camera, HUD and services). It leaves your tuning alone. The **(Reset Tuning)** entry puts the starter
values back.

## Project layout

```
Assets/_Project/
  Scenes/                        Lobby, Game (Graveyard Forest) and the four other stages
  Scripts/Runtime/
    Bootstrap/                   service framework (GameBootstrapper, ServiceRunner, ServicePriorities)
    Core/                        GameSession, GameInput
    Core/Rules/                  plain C# rules: XP, spawns, build and levels, chests, bosses, terrain, Break, weather, save data
    Data/                        ScriptableObject types
    Gameplay/                    player, enemies, weapons, bosses, chests, stages, terrain, Break, weather, save, audio, VFX
    UI/                          HudView, LobbyView (and its shop, heroes and options), OptionsPanel, CheatPanel
  Scripts/Editor/                SurvivorContentBuilder (content and scenes), WebBuild, voxel and sprite libraries
  Tests/EditMode/                unit tests, plus a smoke test that simulates a minute of the real scene
  ScriptableObjects/  Art/  UI/  tuning assets, materials, HUD, lobby and options (UXML, USS)
Assets/WebGLTemplates/Hordebreak/  the web page around the game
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
- Trailer renders go to `production/media/`, which git ignores: the 1080p master is far over GitHub's 100 MB file
  limit. The README's video is a small copy uploaded through GitHub's web editor.

## License

[MIT](LICENSE) © 2026 DinHill. The `.claude/` tooling is MIT © 2026 Donchitos; see
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
