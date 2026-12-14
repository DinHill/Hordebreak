# Hordebreak 0.1: Vertical slice

Status: [ ] to do, [~] in progress, [x] done. Starts after 0.0.8 (Graveyard keepers), 0.0.9 (the Acolyte and the
Ashwitch) and 0.0.10 (endless mode, floor food, the Vacuum), so every system is in before balancing.

0.1 is the finished game: a free web demo for the owner's portfolio, on itch.io or the web. No Steam, no store, nothing
sold (owner, 2026-12-14). The phases run in order, and **nothing is published before phase B (Polish) is done**.

## A. Tune (all content in, balanced together in real ten-minute runs)
- [ ] Balance and feel of Break the horde: a Break ready every 30 to 60 seconds, and a burst that feels earned, not a
      walk. Knobs: `BreakConfig` asset and the balance sheet's `Break` tab (carried from 0.0.6)
- [ ] Tune each weather's strength and numbers until it feels fair (`WeatherConfig` asset, balance sheet `Weather`
      tab). From play: the screen reaches about 13 units from the hero sideways and 15 up and down, so fog's sight
      of 12, the blizzard's 14 and the ash storm's 16 mostly fog the screen's edges; fog reads well at full
      strength, the others are mild (carried from 0.0.7)
- [ ] Tune Graveyard keepers: curses and rewards (from 0.0.8)
- [ ] Tune the four heroes: each wins within 10 points of the average (GDD Characters, balance sheet `Characters` tab)
- [ ] Tune endless mode loops, the Sexton, floor food and the Vacuum (from 0.0.10)
- [ ] Recheck the ten-minute difficulty curve with the burst, the weather and the shrines in play
      (GDD Difficulty and pacing, `Power_vs_Threat` tab) (carried from 0.0.6)

## B. Polish (the slice looks, sounds and plays finished)
- [ ] Break the horde burst with real impact (owner, 2026-12-14: "just 2 circles going out from the player"). Plan:
  the wave kills as it passes (kills, elite knockback and boss damage land when the ring front reaches each enemy,
  on `EffectMath.EaseOut` like the ring; a pure `BreakWave` rule with tests); a high-resolution shockwave ring with a
  white-hot front in place of `Fx_Ring_Ice` scaled 20x (the cause of the jagged diamonds); at the hero, pixelfx
  `explosions/plasma-explosion` recolored ice and white, an `Fx_Column_Arc` pillar and many more shards; a HUD impact
  frame (white radial speed lines centred on the hero, after pixelfx `impacts/impact-frame`) and a quick screen flash.
  Files: `BreakService.cs`, `BreakConfig.cs`, `SurvivorContentBuilder.Effects.cs` (`BreakBurst`), `tools/voxelart/build.py`,
  `tools/pixelart/build.mjs`, `HudView.cs`/`Hud.uss`
- [ ] Title screen: Start, Options, Quit; the game opens on it instead of the lobby
- [ ] Music: track list, source for each track, per-stage hooks, volumes and cross-fades (carried from 0.0.4's
      music plan), and the GDD Audio section
- [ ] Fix: a boss burst on a frame at the 600 enemy cap is lost; bursts wait for room or replace a far enemy
- [ ] Fix: the spawn ring follows the camera's reach, so enemies never spawn in sight on ultrawide screens (32:9)
- [ ] Options: gamepad rebinding and button glyphs; resolution, VSync and the frame cap for the Windows build;
      a render scale for the web build; the readability options (high-contrast outlines, colour-blind safe colours,
      text size)
- [ ] Small-screen check: readable and playable with a gamepad in a 1280 × 800 browser window
- [ ] Profile the web build on a real laptop GPU, the weathers included (Editor: about 0.3 ms more with ash storm
      or fog at 50 enemies); fix the target machine in the GDD Performance budget
- [ ] Feel and bug pass: every hero, stage and hook played start to finish; screenshots in `production/qa/evidence/`

## C. Outside playtest (private link)
- [ ] Run log: each run writes a short local log of level-ups, damage taken and the cause of death (GDD Balancing
      workflow)
- [ ] Playtest plan: who plays, what to watch, the GDD targets (a first-time player dies between 4:00 and 7:00 and
      wins one run in three after about an hour)
- [ ] Upload the web build to a private link; collect the run logs and notes
- [ ] Fix what the playtest finds; retune where it calls for it

## D. Publish
- [ ] Choose the host: itch.io or the owner's site (GitHub Pages)
- [ ] The page: short description, controls, screenshots, a Break the horde clip, how the game was made
- [ ] Publish the web build; link it from the portfolio
- [ ] Close 0.1: GDD, README, CHANGELOG
