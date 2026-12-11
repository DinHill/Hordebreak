# Hordebreak 0.0.6: Break the horde

Status: [ ] to do, [~] in progress, [x] done. Branch `Version_0.0.6` (from `main` after the 0.0.5 merge); each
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
- [ ] Put the web build online (itch.io or GitHub Pages) and test it on a real laptop GPU
- [x] Cheat speed buttons stick: `GameSession.ApplyTimeScale` resets x2/x4 after every pause or level-up
      (the session now keeps a cheat speed that multiplies slow mode; 2 regression tests, 265 pass)
- [ ] Decide: does the Weather system (0.0.7) still bring moving rain, snow and fog, now the ambient layer is gone?

## 3. Design Break the horde (with the owner, before code)
- [ ] GDD section with the eight parts: how kills fill the Break meter, how fast it drains, the burst (damage,
      range, bosses or not), the slow time (how long, how slow), cooldown, and how it meets chests, elites,
      slow mode and the Flashes and Shake options
- [ ] Balance sheet tab with the numbers and the target: a Break about every 30 to 60 seconds

## 4. Build
- [ ] Rules in plain C# (meter fill and drain, trigger, cooldown), tested
- [ ] Config ScriptableObject; service wired by the content builder
- [ ] HUD Break meter; burst effect, slow time, sound, screen shake that follows the options
- [ ] Cheat: fill the meter

## 5. Check and close
- [ ] All EditMode tests pass; play it; screenshots in `production/qa/evidence/`
- [ ] Tune until a Break feels earned; recheck the ten-minute difficulty curve
- [ ] GDD (status Built, roadmap), balance sheet Changelog, README, CHANGELOG
- [ ] Merge into `main` and push
