# Hordebreak: finishing 0.0.3 and 0.0.4

Status: [ ] to do, [~] in progress, [x] done. Branch `Version_0.0.4`; each finished group is committed and pushed.

## 1. Visual check of the 8pm work
- [x] Lobby: logo, framed stage card, lock on a locked gate, best time on an open one
- [x] Stage: new monster rigs, chests, bone arrows, HUD bars in the new frames and font
- [x] Level-up cards and pause options look right and work with the mouse
- [x] Fix whatever looks wrong (fi/fl glyphs, faint text outlines, HUD rebind on live reload)

## 2. Phase C: HUD and screens (0.0.3)
- [x] Weapon and passive slot rows with icons and level pips
- [x] Illustrated level-up cards: icon, kind tag (New, Level up, Evolution), level pips
- [x] Gold counter
- [x] Chest reveal panel: items, gold, heal, Collect button
- [x] Chest arrows at the screen edge when a chest is off screen
- [x] Boss warning banner and boss health bar
- [x] Floating damage numbers (pooled, option to turn off)
- [x] Game-over screen: gold, best time, NEW BEST
- [x] UI sounds on hover and click

## 3. Phase B leftovers (0.0.3)
- [x] Enemy hit squash and red flash (already built: HitReaction squash, hurt material)
- [x] Vignette (already in the PF_Night post-processing profile)
- [x] Fog banks and falling leaves, ash and snow (AmbientService, per-stage MapConfig)

## 4. Data and docs
- [x] Balance sheet: Chests, Evolutions, Boss_Attacks and Weapon_Levels tabs (plus ambient rows on Map, Changelog)
- [x] GDD: mark Phase B, Phase C and 0.0.4 done (v1.5)

## 5. Close 0.0.4
- [x] Full test run (229 pass) and one play-through per stage (all five load, spawn and level up; console clean)
- [x] Merge `Version_0.0.4` into `main` and push

Not in scope: music tracks (hooks exist, chosen later).
