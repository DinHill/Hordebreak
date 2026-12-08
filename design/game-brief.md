# Game Brief: Hordebreak

> Status: v0.0.2 pixel art. The numbers below are the starter tuning in `Assets/_Project/ScriptableObjects/`;
> change them there, not in code.

## In your words

A survivor-like roguelite. You are one hero on an open field and the horde never stops coming. You only move:
your weapons fire on their own. Kill enemies, collect the XP gems they drop, level up, pick one upgrade from a
few on offer, and survive until the clock runs out. Every run starts from zero.

## Look and references

Top-down pixel art at 24 pixels per unit, scaled by whole numbers so every art pixel stays square. A graveyard
forest at night: dark mossy ground, grave plots, groves, ruins and a forest wall at the edge, lit by torches,
braziers and campfires. Monsters (slimes, bats, eyeballs, a green-flame skull boss) and every weapon and effect
come from the pixelfx library (https://github.com/patch-gg/pixelfx), exported to sprite sheets by
`tools/pixelart/build.mjs`. Glowing projectiles, gems and fires so the important things pop.

How it is built: every sprite sheet is a `SpriteSheet` asset drawn instanced by `Hordebreak/PixelSprite`; the
scattered decor is laid out from a seed (`MapConfig`, `DecorLayout`), and the hand-placed landmarks live in
`Game.unity` under `Environment/Landmarks` (placed with `MapAuthoring`).

## First minute

The player spawns in the middle of the arena with one weapon (Arc Bolt). A few Shamblers walk in from off-screen;
the bolt picks them off and they drop green gems. Walking over the gems fills the XP bar. Within about 20
seconds the first level-up freezes time and offers three upgrades.

## Challenge

Positioning: the spawn rate ramps up over the run and faster and tougher enemies join, so the player must keep
moving, kite the horde and pick the moment to dive into gems. Build choices matter: damage, fire rate,
projectile count and new weapons stack into very different builds.

## Core loop

Move, then auto-attack, then kill, then collect XP, then level up and pick an upgrade, then face a bigger horde.

## Goal & fail state

- **Win:** survive the run duration (10:00 by default; `RunConfig.runDuration`).
- **Lose:** health reaches 0. The end screen shows time, level and kills; Enter (or the button) restarts.

## Features

### Player

- Moves with WASD, the arrow keys or the left stick. Nothing else: weapons aim themselves.
- 100 health, 5.5 units/s, 2.5-unit pickup radius, 0.4 s of invulnerability after each hit.

### Enemies

| Enemy | Health | Speed | Touch damage | XP | Arrives |
|---|---|---|---|---|---|
| Shambler | 12 | 2.2 | 6 | 1 | from 0:00, 0.8 per second rising to 5 |
| Runner | 7 | 4.2 | 4 | 1 | from 0:45, plus a 30-strong rush at 4:00 |
| Brute | 80 | 1.6 | 15 | 6 | from 2:00 |
| Warden (boss) | 1500 | 1.9 | 30 | 60 | one at 5:00, two at 9:00 |

Enemies walk straight at the player, push apart from each other, and hurt on touch. Up to 600 are alive at once.

### Weapons

| Weapon | Pattern | Damage | Cooldown | Notes |
|---|---|---|---|---|
| Arc Bolt (start) | nearest enemy in 14 units | 10 | 0.8 s | holds fire with no target |
| Nova Ring | ring of 10 around the player | 8 | 2.4 s | pierces 2 |
| Shard Fan | 5 shards where you are moving | 6 | 1.1 s | pierces 1 |

### XP and level-ups

- XP to go from level `L` to `L + 1`: `round((5 + 6 × (L − 1)) × 1.03^(L − 1))`, so 5, 11, 18, 25, …
- Each level-up offers 3 upgrades, weighted at random, never one that is maxed out or a weapon already owned.
  Pick with a click or 1, 2 or 3.
- Upgrades: Vitality, Mend, Swiftness, Magnet, Power, Haste, Multishot, Piercing, Velocity, Wisdom,
  Regeneration, and the Nova Ring and Shard Fan unlocks.

## Your systems

Each is one service in `Assets/_Project/Scripts/Runtime/`, with its rules in plain C# under `Core/Rules/`:

| System | Service | Rule (tested) |
|---|---|---|
| Run phases, clock, kills | `GameSession` | `RunPhaseRules` |
| Player movement, health | `PlayerService` | `Health`, `PlayerStats` |
| Horde movement and contact | `EnemyService` | `SpatialHashGrid` |
| Waves | `EnemySpawner` | `SpawnSchedule` |
| Weapons, projectiles | `WeaponService`, `ProjectileService` | |
| XP gems | `PickupService` | |
| Level-ups | `ProgressionService` | `XpProgression`, `WeightedPicker` |
| Camera, HUD | `CameraFollow`, `HudView` | `PixelGrid` |
| Hit, death, level-up effects | `VfxService` | `SpriteFrames` |
| Map decor | `MapDecorService` | `DecorLayout` |

## Keep

- One loop per crowd: enemies, projectiles and gems are plain objects drawn with GPU instancing, never a
  GameObject each.
- Every gameplay number in a ScriptableObject.

## Avoid

- Mid-run instantiation and allocation in update loops.
- Aiming or attack buttons: movement is the only skill input.

## Out of scope (for now)

Meta-progression between runs, characters, multiple stages, audio, save data, menus beyond the HUD.

## Build order

1. **v0.0.1 (done):** the full loop in one arena with placeholder art.
2. **v0.0.2 (done):** pixel art for everything: hero, enemies, weapons, VFX, HUD, and the graveyard forest map.
3. Feel: damage numbers, audio.
4. Weapon levels and evolutions, more enemies and elites.
5. A title screen, meta-progression and a second stage.
