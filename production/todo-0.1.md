# Hordebreak 0.1: Vertical slice

**Closed 2026-12-16 (owner): the vertical slice is done.** The game ends here as a portfolio slice; items still
marked [ ] or [~] below are left as they are and not carried to a later version.

Status: [ ] to do, [~] in progress, [x] done. Starts after 0.0.8 (Graveyard keepers), 0.0.9 (the Acolyte and the
Ashwitch) and 0.0.10 (endless mode, floor food, the Vacuum), so every system is in before balancing.

0.1 is the finished game: a free web demo for the owner's portfolio, on itch.io. No Steam, no store, nothing
sold (owner, 2026-12-14). Three phases run in order, and **nothing is published before phase B (Polish) is done**.
No outside playtest (owner, 2026-12-15): a portfolio demo doesn't need one; the owner's play in A and B is the check.

## A. Tune (all content in, balanced together in real ten-minute runs)
- [~] Balance and feel of Break the horde: a Break ready every 30 to 60 seconds, and a burst that feels earned, not a
      walk. Knobs: `BreakConfig` asset and the balance sheet's `Break` tab (carried from 0.0.6). Run log (2026-12-15):
      ready every 37 to 43 s on the graveyard and 26 to 34 s on the later stages, 10 to 70 kills a burst, so the
      numbers stay; the new wave's feel is the owner's to judge
- [~] Tune each weather's strength and numbers until it feels fair (`WeatherConfig` asset, balance sheet `Weather`
      tab). From play: the screen reaches about 13 units from the hero sideways and 15 up and down, so fog's sight
      of 12, the blizzard's 14 and the ash storm's 16 mostly fog the screen's edges; fog reads well at full
      strength, the others are mild (carried from 0.0.7). Run log: no weather shows in the damage or the deaths;
      the sight radii need the owner's eyes
- [ ] Tune Graveyard keepers: curses and rewards (from 0.0.8). The autopilot takes deals but cannot play a trial
      well, so this needs the owner's play
- [~] Tune the four heroes: each wins within 10 points of the average (GDD Characters, balance sheet `Characters` tab).
      Run log: the Hunter, the Acolyte and the Ashwitch win the graveyard at level 29; the Gravedigger lost at 5:32
      with his first card at 1:41, but the autopilot keeps away from the horde, which starves a melee hero, so
      his numbers wait for the owner's play
- [ ] Tune endless mode loops, the Sexton, floor food and the Vacuum (from 0.0.10): needs runs past 10:00 in
      the owner's play
- [~] Recheck the ten-minute difficulty curve with the burst, the weather and the shrines in play
      (GDD Difficulty and pacing, `Power_vs_Threat` tab) (carried from 0.0.6). Run log: the graveyard matches the
      GDD (level 7 at 2:00, 15 at 5:00, 24 to 26 at 10:00). On the later stages the stage shooter did most of
      the damage and the Ossuary's falling bones the rest, so both were cut about 20 to 33% (sheet Changelog
      41 to 43); recheck in play. After the cut (Hunter, 3x): the Drowned Chapel went from a loss at 8:36 to a
      win at level 35; the Ossuary, Ashen Abbey and Frostfell runs still end at 2:20 to 3:16 with under 40 enemies
      alive, from slimes, ash ground (an autopilot artifact) and wraith shots. No further cut on autopilot data:
      the owner plays these three first

## B. Polish (the slice looks, sounds and plays finished)
- [x] Break the horde burst with real impact (owner, 2026-12-14: "just 2 circles going out from the player"). Plan:
  the wave kills as it passes (kills, elite knockback and boss damage land when the ring front reaches each enemy,
  on `EffectMath.EaseOut` like the ring; a pure `BreakWave` rule with tests); a high-resolution shockwave ring with a
  white-hot front in place of `Fx_Ring_Ice` scaled 20x (the cause of the jagged diamonds); at the hero, pixelfx
  `explosions/plasma-explosion` recolored ice and white, an `Fx_Column_Arc` pillar and many more shards; a HUD impact
  frame (white radial speed lines centred on the hero, after pixelfx `impacts/impact-frame`) and a quick screen flash.
  Files: `BreakService.cs`, `BreakConfig.cs`, `SurvivorContentBuilder.Effects.cs` (`BreakBurst`), `tools/voxelart/build.py`,
  `tools/pixelart/build.mjs`, `HudView.cs`/`Hud.uss`. Built and shot in play
  (`production/qa/evidence/0.1-break-*.png`); the feel is the owner's to confirm
- [x] Title screen: Start, Options, Quit; the game opens on it instead of the lobby (`0.1-title.png`)
- [x] Music: track list, source for each track, per-stage hooks, volumes and cross-fades (carried from 0.0.4's
      music plan), and the GDD Audio section. Generated, wired and heard playing in sync in the
      Editor; the owner approves it by ear
- [x] Fix: a boss burst on a frame at the 600 enemy cap is lost; bursts wait for room or replace a far enemy
- [x] Fix: the spawn ring follows the camera's reach, so enemies never spawn in sight on ultrawide screens (32:9)
- [x] Options: gamepad rebinding and button glyphs; resolution, VSync and the frame cap for the Windows build;
      a render scale for the web build; the readability options (high-contrast outlines, colour-blind safe colours,
      text size). Shots in `production/qa/evidence/0.1-options-*.png`; a real gamepad is the owner's to try
- [ ] Small-screen check: readable and playable with a gamepad in a 1280 × 800 browser window
- [ ] Profile the web build on a real laptop GPU, the weathers included (Editor: about 0.3 ms more with ash storm
      or fog at 50 enemies); fix the target machine in the GDD Performance budget
- [~] Feel and bug pass: every hero, stage and hook played start to finish; screenshots in `production/qa/evidence/`

## C. Publish (itch.io, deployed by CI on every push to main; plan: `production/publish-plan-0.1.md`)
- [x] Choose the host: itch.io, the page kept in Draft until 0.1 is done (owner, 2026-12-16)
- [x] CI/CD research and publish plan (`production/publish-plan-0.1.md`): GameCI tests and build, butler push
- [x] Repo is public (2026-12-16): free Actions minutes on the 4-CPU runner; merge checks and deploy approval available
- [x] Workflow `.github/workflows/web.yml` from the plan's draft; `WebBuild.Version` to 0.1.0 (2026-12-16)
- [x] Owner setup: Unity licence and login secrets, the itch page in Draft, the butler API key secret, the
      `ITCH_GAME` variable (itch-user/game-slug) (2026-12-16)
- [ ] First run to the Draft page: check `Content-Encoding`, the embed size for 1280 x 800, and that a save
      survives a second deploy (fix the save key if not)
- [ ] The page: short description, controls, screenshots, a Break the horde clip, how the game was made
- [ ] Publish the web build; link it from the portfolio
- [x] Close 0.1: GDD, README, CHANGELOG (2026-12-16)
