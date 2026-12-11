# Hordebreak 0.0.6: Break the horde

Status: [ ] to do, [~] in progress, [x] done, [>] moved to a later version. Branch `Version_0.0.6` (from `main` after the 0.0.5 merge); each
finished group is committed and pushed, and the branch merges into `main` when the version closes.

Decisions carried in (2026-12-11): web build first (desktop browsers); saves stay JSON; hooks in order Break the
horde (0.0.6), the Weather system (0.0.7), Graveyard keepers (0.0.8). The drifting ambient layer (leaves, ash,
snow, fog banks) is removed; the Weather system is where moving weather may come back, if the owner still wants it.

## 1. Done before the hook work
- [x] Cheat panel (F1) in every scene, the lobby included: gold, open stages, unlock heroes, max shop, fresh save;
      +3 reroll, skip and banish in a stage (`917b5f3`)
- [x] Remove the drifting ambient layer: it flickered at the low render resolution and cost draw time (`bc87c25`)
- [x] GDD 1.8 and CHANGELOG 0.0.6 section for both

## 2. Small things first
- [>] Put the web build online (itch.io or GitHub Pages) and test it on a real laptop GPU: moved to 0.1
- [x] Cheat speed buttons stick: `GameSession.ApplyTimeScale` resets x2/x4 after every pause or level-up
      (the session now keeps a cheat speed that multiplies slow mode; 2 regression tests, 265 pass)
- [x] Decide: does the Weather system (0.0.7) still bring moving rain, snow and fog, now the ambient layer is gone?
      Yes: the GDD says it brings moving weather back where it changes play

## 3. Design Break the horde (with the owner, before code)
- [x] GDD section with the eight parts (GDD 1.9). Owner's picks: Space or gamepad South fires it; kills fill the
      meter and it drains after 3 s without a kill; the burst kills ordinary enemies in range and takes 15% of max
      health from elites and bosses, with knockback; 1.5 s of slow time at 30% speed, the hero at full speed
- [x] Balance sheet tab `Break`: points needed 30 + 35 a minute; about 38 to 41 s to fill at the spawn curve

## 4. Build
- [x] Rules in plain C# (`BreakMeter`: fill, drain, fire, slow time; the slow time is the cooldown), 14 tests
- [x] `BreakConfig` ScriptableObject; `BreakService` wired into the five stages by the content builder (not the lobby)
- [x] HUD Break meter above the health bar; `BreakBurst` effect, slow time (`GameSession.BreakSlow`), three sounds,
      screen shake; the hero moves at full speed and takes no damage during slow time
- [x] Cheat: fill the meter

## 5. Check and close
- [x] All EditMode tests pass (280); played in the Editor; screenshots `0.0.6-break-meter-full.png`,
      `0.0.6-break-burst.png` in `production/qa/evidence/`
- [>] Tune until a Break feels earned; recheck the ten-minute difficulty curve: moved to 0.1 (owner, 2026-12-11)
- [x] GDD 1.10 (status Built, roadmap), balance sheet Changelog, README, CHANGELOG
- [x] Merge into `main` and push
