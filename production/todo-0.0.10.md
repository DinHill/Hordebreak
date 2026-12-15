# Hordebreak 0.0.10: Run content

**Closed 2026-12-15** (GDD 1.20): built, checked in play and documented; merged into `main`.

Status: [ ] to do, [~] in progress, [x] done, [>] moved to a later version. Branch `Version_0.0.10` (from `main` after the 0.0.9
checks `c2f8d55`); each finished group is committed and pushed, and the branch merges into `main` when the version closes.

Decisions carried in: endless mode, floor food and the Vacuum each change balance, so they land before the 0.1 tuning pass
(`production/todo-0.1.md`). The version closes when they are built and checked in play; numbers are tuned in 0.1.

## 1. Design (with the owner, before code)
- [x] Owner's picks (2026-12-15):
      - Floor food and the Vacuum come from breakable lanterns, as in the GDD: a few lanterns stand on the map in each
        stage's style (lamp post, brazier, torch); any weapon breaks one; it drops food, gold or, rarely, the Vacuum.
      - Graveyard keepers in endless mode: one keeper per five-minute loop, at a random time in the loop.
      - Endless mode keeps a record: each stage card shows its Longest night (the latest time reached in endless mode).
      - The Sexton is a bell-ringer: a tall gaunt church sexton in a long black coat with a hand bell and a lantern;
        the bell tolls as it nears.
- [x] GDD 1.19: End of run and endless mode In progress with the picks; Planned pickups gets the lanterns, food and
      Vacuum rules; Graveyard keepers' endless line; Run structure's win rule matched to the code (every boss must be
      dead); roadmap 0.0.10 In progress; decisions log; document history
- [x] Balance sheet: Run_Globals endless rows (loop start, loop length, health and gold per loop, Sexton time, harvest);
      Pickups rows for lanterns, food and the Vacuum; Keepers endless window; Changelog rows

Starting numbers (tuned in 0.1): loops from 5:00 of the wave table, 5 minutes long, enemy health x(1 + 0.5n), gold
x(1 + 0.25n); the Sexton at 20:00; harvest 10 s. Lanterns: at most 6 standing, a new one every 20 s just outside the view;
drops food 60% (heals 30), gold 30% (5 gold), Vacuum 10%, at most one Vacuum every 3 minutes and none before 3:00.

## 2. Rules in plain C# (Core/Rules, EditMode tests first)
- [x] `EndlessLoop`: from the clock, the loop index, the wave-table time to play (5:00 onward, repeating), the health and
      gold multipliers, and whether the Sexton is due
- [x] Lantern drops: a weighted pick of food, gold or the Vacuum, with the Vacuum's earliest time and cooldown
- [x] Keeper schedule: one keeper per loop after 10:00 (extends `KeeperRules`; a seeded run meets the same keepers)
- [x] `SaveData`: a per-stage `longestNight`; old saves read it as 0, no migration
      Done: `EndlessLoop` + `EndlessTimings`, `LanternRules` + `LanternOdds`, `KeeperTimings.EndlessWindow*` and
      `KeeperSchedule.Roll(random, timings, endless)`, `SpawnSchedule.RearmBursts` (each loop's bosses come back),
      `SaveData.RecordNight` / `LongestNight`; 34 new EditMode tests, 392/392 pass

## 3. Data
- [x] `RunConfig` endless fields: loop start 300 s, loop length 300 s, health and gold per loop, Sexton time 1200 s,
      harvest 10 s
- [x] `LanternConfig` (count, interval, drops, food heal, Vacuum rules) and a lantern `EnemyDefinition` per stage style
- [x] The Sexton's numbers and rig (in `EndlessConfig`: it is not a horde enemy, so nothing can hurt or Break it);
      `KeeperConfig` endless window; `SurvivorContentBuilder` builds all of them (`SurvivorContentBuilder.Endless.cs`)

## 4. Build
- [x] Dawn at 10:00 with no boss alive: a bell, the horde turns to ash and drops its XP, 10 s of harvest, then the win
      screen with Leave and Stay the night; the win's gold is banked before endless starts
- [x] Endless: the spawner loops the wave table with the loop's health; the run's gold takes the loop's multiplier;
      the HUD shows the loop ("LOOP 2"); weather keeps coming with its endless gaps; one keeper per loop
- [x] The Sexton at 20:00: a banner, an edge arrow, unkillable, untouched by Break, ends the run on touch (god mode
      only stops it in the cheat panel's test builds); an endless end screen with the time reached and the record
- [x] Lanterns: a stationary enemy type with 1 health, so every weapon (shots, auras, strikes, sweeps) breaks them with
      no new hit code; not counted as a kill; drops food, gold or the Vacuum; not in the lobby
- [x] Pickups: floor food heals 30 on touch; the Vacuum magnetises every gem on the map at once
- [x] Stage cards in the lobby show the Longest night next to the best time

      Built (2026-12-15, `e89fec8`): `RunPhase.Dawn`; `GameSession` harvest, `Leave`/`Stay`, `Endless`, `Loop`,
      `WaveClock`, `CheatSkipTo`; spawner loops with `RearmBursts` and `EnemyService.HealthMultiplier`; dawn ash pulls
      every gem in (`PickupService.MagnetizeAll`, a call made without the owner: say so at close); lanterns as
      `EnemyBehaviour.Prop` (weapons aim at monsters first); `LanternService`; `SextonService` (`PlayerService.Fall`);
      `SaveService` banks the win at Stay and the night's gold x the last loop's multiplier at the end; HUD dawn panel,
      loop label, Sexton banner and arrow, endless end screen; lobby Longest night; cheat panel "Dawn and endless" and
      "Lanterns". 399/399 EditMode tests pass, console clean.

## 5. Look and sound
- [x] Voxel rig `Sexton` in `tools/voxelart/build.py` (gaunt bell-ringer, hand bell, lantern glow), in the four heroes' kit style
- [x] Breakable lanterns in each stage's style (lamp post, brazier, torch) and their break effect
- [x] Models for the roast and the Vacuum; the ash at dawn
- [x] Sounds: the dawn bell, the Sexton's bell, eating, the Vacuum's pull

      Made (`6d60b82`): `Sexton` rig (stovepipe hat, hand bell, lantern), `Lantern_LampPost/Brazier/Torch` rigs,
      `Pickup_Roast/Coins/Vacuum`; effects DawnAsh, LanternBreak, VacuumPull, SextonArrive; sounds Dawn_Bell,
      Loop_Bell, Sexton_Toll, Sexton_Bell, Lantern_Break, Pickup_Eat, Pickup_Vacuum (gold reuses Gold_Pickup).

## 6. Check in play
- [x] A run through dawn to Leave and to Stay; a loop with tougher enemies and more gold; lanterns and their drops;
      the Sexton at 20:00 (cheat speed); a keeper in a loop; the Longest night on the stage card; shots in
      `production/qa/evidence/0.0.10-*.png`; all EditMode tests pass

      Checked (2026-12-15, graveyard, Hunter and Ashwitch, cheat panel hooks): lanterns break with no kill and drop
      food (heals, stays at full health), gold (+5) and the Vacuum (every gem flies in); dawn waits for the bosses,
      then 10 s of harvest and the Dawn panel; Stay banks the win (best time, gold, cleared) and starts loop 1 at
      x1.5 health, loop 2 at x2 with the warden back; one keeper per loop inside its window; the Sexton comes at
      20:00 and ends the night: "THE NIGHT IS OVER", NEW LONGEST NIGHT, +174 gold at loop 3's x1.75; Leave gives
      the win; the stage card shows "Longest night 20:05". Shots: `0.0.10-lanterns-and-drops`, `-dawn-harvest`,
      `-dawn-choice`, `-sexton-comes`, `-sexton`, `-night-end`, `-lobby-longest-night`. 399/399 EditMode tests pass;
      the save was restored byte for byte. The sounds play in the run; the owner listens for the mix.

      Fixed from the check: the Sexton's banner was covered by the loop, warden and weather banners that come in the
      same second at 20:00 (it now holds while it shows); the Sexton drawn at 1.3x and the drops at 1.6x so they
      read in the crowd; the Sexton logs once, not every frame under god mode; damage numbers capped so the cheat's
      kill-all (float.MaxValue) no longer overflows the HUD (a bug from before 0.0.10).
