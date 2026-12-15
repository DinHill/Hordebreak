# Hordebreak 0.0.9: the Acolyte and the Ashwitch

**Closed 2026-12-15** (GDD 1.18): built and documented; three checks are left for the owner's play (section 6).

Status: [ ] to do, [~] in progress, [x] done, [>] moved to a later version. Branch `Version_0.0.9` (from `main` after the 0.0.8
merge `638d6ee`); each finished group is committed and pushed, and the branch merges into `main` when the version closes.

Decisions carried in: the version closes when both heroes, the Area stat and the Breadth card are built and checked in
play; tuning waits for 0.1 (`production/todo-0.1.md`), where all four heroes are balanced together.

## 1. Design (with the owner, before code)
- [x] Owner's picks (2026-12-15):
      - Area grows the area weapons only: Fireball's blast, Holy Aura, Scythe Reap, Lightning Strike, Poison Cloud and
        their evolutions. Projectiles and Nova Ring keep their size.
      - Breadth, the Area passive card: +10% area per stack, 5 stacks (+50%). Not an evolution partner (every weapon
        already has one).
      - The Acolyte as in the GDD: Holy Aura, +0.5 health per second, 1 Reroll; unlocked by surviving to 5:00.
        Look: a pale hooded priest with gold trim and a swinging censer with a soft holy glow.
      - The Ashwitch as in the GDD: Fireball, +15% Area; unlocked by 1,000 kills in total.
        Look: a tall singed pointed hat, a soot-grey cloak with an ember-orange lining, a staff with a smouldering tip.
      - The Hunter gets the GDD's +10% move speed (game and sheet change to match).
- [x] GDD 1.17: Characters section (the two heroes, the Area stat, Breadth, the Hunter's bonus), Upgrades list, roadmap
      0.0.9 In progress, decisions log, document history
- [x] Balance sheet: Characters tab rows for the Acolyte and the Ashwitch, the Hunter's +10%, Breadth in the Upgrades tab,
      Changelog rows; fix the `#ERROR!` in the Characters tab (Gravedigger Passive)

## 2. Rules in plain C# (Core/Rules, EditMode tests first)
- [x] Area multiplier in `PlayerStats` (hero bonus + Breadth stacks), applied in `WeaponService.Fire` to the weapons
      with an area (radius above 0, and Scythe Reap's sweep)
- [x] `UpgradeKind.Area` (last, so saved kinds keep their numbers); tests for the stacking and that it leaves the other
      stats alone. Which weapons it touches is not unit-tested (it lives in `WeaponService`): checked in play

## 3. Data
- [x] `HeroDefinition.areaPercent`; `Acolyte.asset`, `Ashwitch.asset` in the HeroCatalog; Hunter `moveSpeedPercent: 10`
- [x] `Breadth.asset` (UpgradeDefinition) and its icon; `SurvivorContentBuilder` builds all of them

## 4. Look and sound
- [x] Voxel rigs `Acolyte` and `Ashwitch` in `tools/voxelart/build.py` (censer and staff glow), hero select cards
      (narrowed to 272 px so four fit)
- [x] Hero select cards show the hero, not the starting weapon (owner, 2026-12-15): `HeroDefinition.portrait`, drawn
      from each rig at one shared scale by Build Survivor Content (`AssetPreviews.Portrait`) into Art/Pixel/Portraits;
      a locked hero shows as a dark shape with a lock. GDD: note it in "Characters" / HUD at the close
- [x] Breadth card icon in `tools/pixelart` (build the named group only)

## 5. Remake the Hunter and the Gravedigger (owner, 2026-12-15: "not quite matching")
- [x] After the Acolyte and the Ashwitch are built, rebuild the Hunter and Gravedigger rigs in the same style, so all
      four heroes match: same proportions, detail level, outline and palette use. Compare all four side by side in one
      preview sheet before and after; keep the Gravedigger's shovel and the Hunter's coat as their silhouettes.
      Done: one sculpted kit (`kit_*` in build.py) for all four; the Gravedigger's lantern is its own swinging part now;
      sheet in `production/qa/evidence/0.0.9-heroes-rigs.png`

## 6. Check in play
- [x] Each hero starts with its weapon and bonus; the locked cards show their goals and progress; Breadth widens only
      the area weapons; shots in `production/qa/evidence/0.0.9-*.png`; all EditMode tests pass.
      Done: 358/358 tests; the hero select with four cards; a run as the Acolyte (Holy Aura) and as the Ashwitch
      (Fireball, area 1.15). Checked in the Editor 2026-12-15: locked cards on a fresh save (dark shapes, goals 0/1,
      0/300, 0/1000); the Hunter's speed 6.05 (5.5 + 10%); Breadth offered in level-ups, 5 stacks then no more, area
      x1.5 on Holy Aura 2.4 to 3.6, Poison Cloud 1.8 to 2.7 and Fireball's blast 1.6 to 2.4, projectile weapons
      unchanged. For 0.1 polish: the Fireball blast, Lightning Strike and Scythe sweep effects keep their size while
      their hit area grows; the Acolyte's goal reads (0/300) in seconds
