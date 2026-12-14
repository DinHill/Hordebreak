# Hordebreak 0.0.7: the Weather system

Status: [ ] to do, [~] in progress, [x] done, [>] moved to a later version. Branch `Version_0.0.7` (from `main` after the 0.0.6 merge); each
finished group is committed and pushed, and the branch merges into `main` when the version closes.

Decisions carried in (2026-12-11): the version closes when the hook is built and checked in play; tuning, the
difficulty recheck and the web deploy wait for 0.1 (`production/todo-0.1.md`). Moving weather must change play, and
visuals stay a light overlay (the drifting ambient layer was cut in 0.0.6 for flicker and draw time).

## 1. Design (with the owner, before code)
- [x] Owner's picks by survey: one random weather per run from all five, on any stage; 3 events of 60 to 75 s in
      random-inside-window times; endless keeps cycling with shorter gaps; fog, rain, wind, ash storm and blizzard
      effects; no link to Break; events at 70%, 85%, 100%; sky + HUD + sound warning; GPU overlay; Effect opacity; loops
- [x] GDD 1.11: Weather system section (eight parts, status Proposal), contents link, hook line, roadmap row
      (In progress), decisions log, document history
- [x] Balance sheet tab `Weather` (schedule, strengths, speed floor, every weather's numbers, checks) and Changelog row

## 2. Rules in plain C# (Core/Rules, EditMode tests first)
- [x] `WeatherKind` enum (None, Fog, Rain, Wind, AshStorm, Blizzard) and `WeatherPhase` (Clear, Warning, Active)
- [x] `WeatherSchedule`: rolls the kind and the three events from a `System.Random`; endless events past the run
      length with gap max(45, 120 − 15n); `Sample(t)` gives phase, event index, seconds to the next, intensity
      (strength × 3 s ramp) and warning progress; `StartNextAt` for the cheats
- [x] `WeatherEffects`: scaled multiplier 1 − (1 − m) × i; stacked speed max(min(floor, ground), ground × weather);
      eased amounts (wind push, drift, sight radius); ember count with carry; ember spot; wind direction
- [x] Tests: 19 in `WeatherScheduleTests`, 12 in `WeatherEffectsTests` (311 EditMode tests pass)

## 3. Data
- [x] `WeatherConfig` ScriptableObject: the schedule, the speed floor, one `WeatherSettings` block per weather
      (`fog.enemySpeed` and so on, as in the Weather tab), the ember mark and sounds, the overlay material
- [x] Linked from `RunConfig.Weather` like `BreakConfig` (the lobby has none); `SurvivorContentBuilder.BuildWeather`
      (`SurvivorContentBuilder.Weather.cs`) makes `ScriptableObjects/Run/WeatherConfig.asset` and keeps tuned values
- [x] `WeaponElement` (None, Fire, Lightning) on `WeaponDefinition`, set by the builder for Fireball, Meteor Fall,
      Lightning Strike and Thunderhead

## 4. WeatherService (Gameplay)
- [x] `WeatherService` (start 47, tick 6): rolls from the run's seed, samples the run clock (pause, level-ups,
      slow time and cheat speed all reach it), exposes kind, phase, intensity, wind and this frame's numbers
- [x] Speeds: `PlayerService` and `EnemyService` (bosses too) go through `HeroSpeedOn` / `EnemySpeedOn`, so the
      50% floor holds in one place
- [x] Wind: `ProjectileService` (not orbits) and `HostileShotService` add the push; hero and horde drift
- [x] Rain: `WeaponService` divides Lightning cooldowns by the rate and multiplies Fire damage
- [x] Blizzard: `TerrainService.Steer` multiplies the ice grip
- [x] Ash storm: `TelegraphService.Ember` (own enemy damage, `EmberMark` batch, the strike pool)
- [x] Cheats (F1): set any weather, start the next warning now, start the next event now

## 5. Look and sound
- [x] Sight: `_HordebreakWeatherSight` / `_HordebreakWeatherFog` in `SH_Env_Voxel` (not effects) and
      `SH_Sprite_PixelSprite` (cutout only), dithered edge; it eases in from the screen's own reach
- [x] Sky, fog and moon blend from the stage's night toward the weather's, through the warning and the event
- [x] `SH_Fx_WeatherOverlay`: one full-screen triangle (fog veil, rain, wind streaks, ash, snow), Effect opacity
- [x] HUD: icon and countdown under the timer (pulses unless Reduce flashing), name banner on arrival
- [x] Sounds: `Weather_Warning`, `Weather_Ember` and five seamless loops (`AudioService.Ambience`)

- [x] Look rework (owner: the full-screen cover looked bad): world-anchored overlay with a clear pocket round the
      hero, layered precipitation with parallax, rain splashes and lightning, dust streamers and leaves, smoke with
      ash and embers, driven snow and drifts; the world reacts (wet, settled snow and ash, colour shift). Cheats:
      start any weather until stopped, stop it. 10 more tests (321 pass); screenshots replaced

- [x] Embers made whole (owner, 2026-12-14: "nothing falls after the circle"): their own falling coal with a
      flame tail and cinder trail (`FallingEmber`, `Fx_Cinder`), an `EmberImpact` splash, ash and a cooling
      scorch (`Fx_AshPuff`, `Fx_Scorch`). Fixed the mark standing up like a sign and the landing effect never
      playing (unregistered cue). `WeatherEffects.EmberFall` + 3 tests (324 pass). Shots:
      `0.0.7-ember-fall.png`, `0.0.7-ember-land.png`
- [x] Effect floors flat (owner, 2026-12-14: "same problem with the 2D facing camera ... walk through all"): every
      sheet audited in play. Floors redrawn top-down and laid flat under LightningStrike, FireBlast, BossDeath and
      LevelUp (`lib/ground.mjs`, `floorCut`, `SpriteSheet.groundSheet`); ScytheReap flat. Aerial sheets (sparks,
      poofs, bursts) stay facing the camera. 324 pass. Shots: `0.0.7-fx-ground-*.png`

## 6. Check and close
- [x] All 311 EditMode tests pass; every weather played in the graveyard by cheat (numbers read back in play:
      rain on water 0.56, blizzard on water held at 0.5, wind push 2.1 at 70%, Lightning rate 1.35 at 70%)
- [x] Screenshots in `production/qa/evidence/`: `0.0.7-weather-warning.png` (HUD countdown) and one per weather
- [x] Profile: Editor, around 50 enemies: median 5.8 to 6.0 ms with ash storm or fog against 5.4 to 5.8 ms with
      none (short samples)
- [>] Profile the weathers in the web build: 0.1, with the web deploy
- [>] Tune strengths and numbers until each weather feels fair: 0.1. Note from play: the screen reaches about 13
      units from the hero sideways and 15 up and down, so fog's 12, blizzard's 14 and the ash storm's 16 mostly
      fog the screen's edges; fog reads well at full strength, the others are mild
- [x] GDD: Weather system status Built; Architecture, Data (WeatherConfig), HUD, Visual effects, Audio, Testing
      updated; README, CHANGELOG
- [x] After play (2026-12-14): embers made whole and effect floors flat; 324 EditMode tests pass
- [x] Merge into `main` and push (2026-12-14)
