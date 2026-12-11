# Hordebreak 0.0.5: meta shop, reroll, the Gravedigger, options, web first

Status: [ ] to do, [~] in progress, [x] done. Branch `Version_0.0.5`; each finished group is committed and pushed.

Decisions (2026-12-11): web build first (desktop browsers); saves stay JSON, no SQLite; reroll, skip and banish
built now; the Gravedigger is the second hero; lead hook Break the horde (0.0.6), then the Weather system (0.0.7)
and Graveyard keepers (0.0.8).

## 1. Housekeeping
- [ ] Branch `Version_0.0.5`
- [ ] README for 0.0.4 and 0.0.5
- [ ] This to-do list

## 2. Web build test
- [ ] Web build settings (WebGL2, decompression fallback) and a web build command in `project.yaml`
- [ ] Build the current game; measure fps late in a run, load time, download size
- [ ] Save survives a page reload (no `File.Replace` on the browser file system)
- [ ] Sound starts after the first click
- [ ] Fix what breaks; a Low quality tier if it is slow

## 3. Meta shop
- [ ] End-of-run gold: kills / 20 + 5 per minute survived + 50 for a win, on top of gold collected
- [ ] Shop rules in plain C# (price = first price x level, buy, refund all, bonuses at run start), tested
- [ ] `MetaShopConfig` with the 12 upgrades; purchases in the save (version 2, old saves load)
- [ ] New stats: Armour (never below 1 damage), Greed, Second wind
- [ ] Shop panel in the lobby: cards with level pips and prices, gold, Refund

## 4. Reroll, skip and banish
- [ ] Rules: reroll draws three new cards, skip gives 10 gold, banish removes a card for the run (level-ups and chests), tested
- [ ] Charges from the shop (up to 3 each); each boss chest gives 1 reroll
- [ ] Buttons under the cards with charge counts; R, S, B keys and gamepad

## 5. Gravedigger
- [ ] `HeroDefinition` (starting weapon, bonus, rig, unlock goal); Hunter = today's hero
- [ ] Gravedigger: Scythe Reap, +30 max health, -10% move speed; unlocked by defeating a Warden
- [ ] Voxel rig
- [ ] Hero select in the lobby (lock + goal on a locked hero; the choice is remembered)

## 6. Options and accessibility (web)
- [ ] Options screen from the lobby and from pause
- [ ] Fullscreen, quality tier, auto-pause when the tab is hidden
- [ ] Reduce flashing, hit flash intensity, effect opacity, game speed 75% / 100%
- [ ] Key rebinding
- [ ] Every option saved and applied without a restart

## 7. Check and close
- [ ] All EditMode tests pass
- [ ] Play the web build; screenshots in `production/qa/evidence/`
- [ ] Balance sheet: Meta_Upgrades, Characters, Run_Globals, Changelog
- [ ] Merge into `main` and push

## 8. GDD update (v1.7)
- [ ] Scope, technical debt, cover version, the four systems Built
- [ ] Hooks: Break the horde (lead), Weather system design, Graveyard keepers; roadmap 0.0.6 to 0.0.8
- [ ] Platform web first; mobile and Steam later; save data on the web, SQLite dropped, cross-device open
- [ ] Decisions log, test count, history row
