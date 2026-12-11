# Hordebreak 0.0.5: meta shop, reroll, the Gravedigger, options, web first

Status: [ ] to do, [~] in progress, [x] done. Branch `Version_0.0.5`; each finished group is committed and pushed.

Decisions (2026-12-11): web build first (desktop browsers); saves stay JSON, no SQLite; reroll, skip and banish
built now; the Gravedigger is the second hero; lead hook Break the horde (0.0.6), then the Weather system (0.0.7)
and Graveyard keepers (0.0.8).

## 1. Housekeeping
- [x] Branch `Version_0.0.5`
- [x] README for 0.0.4 and 0.0.5
- [x] This to-do list

## 2. Web build test
- [x] Web build settings (WebGL2, decompression fallback) and a web build command in `project.yaml`
- [x] Build the current game; measure fps late in a run, load time, download size (30.9 MB; about 150 fps in headless Chrome, not representative of a real GPU)
- [x] Save survives a page reload (no `File.Replace` on the browser file system)
- [x] Sound starts after the first click
- [x] Fix what breaks; a Low quality tier if it is slow (built as an option)

## 3. Meta shop
- [x] End-of-run gold: kills / 20 + 5 per minute survived + 50 for a win, on top of gold collected
- [x] Shop rules in plain C# (price = first price x level, buy, refund all, bonuses at run start), tested
- [x] `MetaShopConfig` with the 12 upgrades; purchases in the save (version 2, old saves load)
- [x] New stats: Armour (never below 1 damage), Greed, Second wind
- [x] Shop panel in the lobby: cards with level pips and prices, gold, Refund

## 4. Reroll, skip and banish
- [x] Rules: reroll draws three new cards, skip gives 10 gold, banish removes a card for the run (chests skip banished items too), tested
- [x] Charges from the shop (up to 3 each); each boss chest gives 1 reroll
- [x] Buttons under the cards with charge counts; R, X, B keys (S is a movement key) and LB, South, RB

## 5. Gravedigger
- [x] `HeroDefinition` (starting weapon, bonus, rig, unlock goal); Hunter = today's hero
- [x] Gravedigger: Scythe Reap, +30 max health, -10% move speed; unlocked by defeating a Warden
- [x] Voxel rig
- [x] Hero select in the lobby (lock + goal on a locked hero; the choice is remembered)

## 6. Options and accessibility (web)
- [x] Options screen from the lobby and from pause
- [x] Fullscreen, quality tier, auto-pause when the tab is hidden
- [x] Reduce flashing, hit flash intensity, effect opacity, game speed 75% / 100%
- [x] Key rebinding
- [x] Every option saved and applied without a restart

## 7. Check and close
- [x] All EditMode tests pass
- [x] Play the web build; screenshots in `production/qa/evidence/`
- [x] Balance sheet: Meta_Upgrades, Characters, Run_Globals, Changelog
- [ ] Merge into `main` and push (after the GDD update)

## 8. GDD update (v1.7)
- [ ] Scope, technical debt, cover version, the four systems Built
- [ ] Hooks: Break the horde (lead), Weather system design, Graveyard keepers; roadmap 0.0.6 to 0.0.8
- [ ] Platform web first; mobile and Steam later; save data on the web, SQLite dropped, cross-device open
- [ ] Decisions log, test count, history row
