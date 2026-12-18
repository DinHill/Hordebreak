# Changelog

All notable changes to Hordebreak. Versions follow `MAJOR.MINOR.PATCH`.

## 0.0.1: The survivor-like foundation (2026-12-08)

- Created from the BaseGameUnity template: Unity 6.6, URP, Input System, UI Toolkit, the service bootstrap,
  EditMode tests and Claude Code Game Studios.
- The run: `GameSession` owns the run phases (Playing, LevelUp, Won, Lost), the run clock, kills and the run's
  random numbers; time freezes during level-ups, pause and the end screen. Enter restarts.
- Player: movement on the ground plane, health, invulnerability after hits, stat upgrades.
- Horde: four enemies (Shambler, Runner, Brute, Warden) on a ramping wave table, up to 600 at once, with
  separation and contact damage; pooled and drawn with GPU instancing.
- Weapons: Arc Bolt (nearest enemy), Nova Ring (radial) and Shard Fan (facing), with pooled projectiles that
  pierce.
- XP gems with a pickup magnet, an XP curve, and level-ups offering 3 weighted upgrades from 13.
- HUD in UI Toolkit: XP bar, level, timer, kills, weapons, health, and the level-up, pause and end screens.
- All tuning in ScriptableObjects; **Tools > Hordebreak > Build Survivor Content** builds the starter content and
  wires `Game.unity`.
- Rules in plain C# with EditMode tests (XP curve, spawn schedule, weighted picks, stats, health, phases), and a
  smoke test that runs a simulated minute of the real scene.

## 0.0.2 to 0.0.4

Weapons and evolutions, the Moonlit look, the voxel world, the lobby and five stages: see the GDD's version history
and the git log.

## 0.0.5: Meta shop, a second hero, options and the web (2026-12-11)

- Meta shop in the lobby: twelve permanent upgrades bought with gold banked from runs (picked-up gold, plus gold
  per kills, per minute and for a win, with Greed on top), each with ranks and rising prices; Refund all.
- Reroll, skip and banish charges on the level-up cards, from the shop, the hero and boss chests; banished items
  leave the run. Second wind revives once with half health.
- Heroes: the Hunter and the Gravedigger (voxel model, Scythe Reap, +30 health, -10% speed), unlocked by
  defeating a Warden and chosen in the lobby.
- Options in the lobby and on pause: volumes, fullscreen, Low quality, pause on focus loss, screen shake, hit
  flash strength, effect opacity (a dithered fade of the player's effects), damage numbers, 75% slow mode, and
  rebindable keys saved with the options.
- Web build: Tools > Hordebreak > Build Web, a Hordebreak page template, and the save kept in browser storage.
- Save file version 2 (shop, hero, boss kills); version 1 files still load. 260 EditMode tests.

## 0.0.6: Break the horde (2026-12-11)

- Cheat panel (F1, Editor and development builds) in every scene, the lobby included: banked gold, open every
  stage, unlock every hero, a full shop for free, and a fresh save that keeps the options; in a stage, also +3
  reroll, skip and banish charges.
- Removed the drifting ambient layer: falling leaves, ash and snow, and the fog banks blown across by the wind
  (`AmbientService`). The thin leaves flickered at the game's low render resolution, and the layer added draw work
  for little gain. The scene's distance fog and the map's fireflies, wisps and embers stay.
- Cheat speed buttons (x0.5 to x4) now hold through pauses and level-ups, and stack with slow mode: the session
  keeps the cheat speed instead of the panel writing the time scale directly.
- **Break the horde**: kills fill a Break meter (an elite counts ten, a boss fills it); it drains after 3 seconds
  without a kill, and it takes longer to fill as the run goes on (30 points plus 35 a minute). When it is full,
  Space (gamepad South) fires a burst that kills every ordinary enemy within 20 units, takes 15% of max health
  from elites and bosses and knocks them back, then slows the world to 30% for 1.5 seconds while the hero moves
  at full speed and takes no damage. The meter sits above the health bar and turns gold and pulses when full.
  Rules in `BreakMeter` (14 tests), tuning in `BreakConfig`, `BreakService` in every stage, a `BreakBurst` effect
  and three new sounds. The cheat panel can fill the meter.
- Moved to 0.1 (Vertical slice): tuning Break the horde's balance and feel in real runs, rechecking the
  ten-minute difficulty curve, and putting the web build online. They are done together once all three hooks are in.

## 0.0.7: The Weather system (2026-12-14)

- **Weather**: each stage run rolls one of five weathers from the run's seed (the lobby has none). Three events a
  run start at a random moment inside 1:30 to 2:30, 4:00 to 5:00 and 7:00 to 8:00, last 60 to 75 seconds, ease in
  and out over 3 seconds and grow stronger as the night deepens (70%, 85%, 100%); none blows in the last 30
  seconds. Past the run length they keep coming at full strength, the gap shrinking from 120 to 45 seconds.
- A 15-second warning: the sky, fog and moon shift toward the weather, a rumble plays, and the HUD shows the
  weather's icon and a countdown under the timer; the weather's name is bannered when it arrives.
- Fog: sight 12 units round the hero, enemies 90% speed. Rain: enemies 80%, the hero 90%, Lightning Strike and
  Thunderhead fire 1.5 times as often, Fireball and Meteor Fall deal 80%. Wind: every flying shot (the hero's and
  the horde's) pushed 3 units a second, and the hero and the horde drift 0.6, along a direction rolled per event.
  Ash storm: 3 embers a second land within 12 units of the hero on gold marks after 1 second, burning the hero
  for 6 and monsters for 25; sight 16. Blizzard: enemies 70%, the hero 85%, sight 14, ice grips half as well.
- Ground and weather slows multiply but never take anyone below 50% (`WeatherEffects.StackSpeed`).
- Looks, after how other games show weather: the world reacts, and nothing is stuck to the screen. Rain wets
  and darkens the ground and the tops of things, snow and ash settle on them in patches over 25 seconds and clear
  after, and each weather shifts the world's colour. Lightning lights the whole scene now and then in rain
  (Reduce flashing turns it down). The overlay is anchored to the ground and moves with the world: fog banks
  rolling in flat pixel-art bands, rain in two layers with splashes on the ground, dust streamers, gust lines
  and tumbling leaves, smoke with grey ash and glowing embers, snow driven in three layers with drifts blowing
  over the ground. Fog, smoke and white-out stay thin within a few units of the hero, so the fight stays
  readable. The hero-centred sight fog stays (solid things fade; telegraphs, auras and shots stay seen). Effect
  opacity dims the overlay. One loop per weather. Weapons carry an element tag (Fire, Lightning) set by the
  content builder.
- Rules in `WeatherSchedule` and `WeatherEffects` (41 tests, 321 in all), tuning in `WeatherConfig`,
  `WeatherService` in every stage, an `EmberMark` sheet, five HUD icons and seven new sounds. The cheat panel
  starts any weather at full strength (it blows until stopped), stops it (it fades out, and the next event waits
  at least a minute), or brings the next warning forward.
- **Ash storm embers, made whole** (after play): each ember is now seen falling. A burning coal (`FallingEmber`,
  its charred crust split by glowing cracks, its leading face white-hot, a ragged flame tail behind) streaks in
  from the left for the last 0.55 seconds of its mark and sheds cinders on the way down (`Fx_Cinder`). It lands
  as its own splash: a ring of fire licking out to the ember's reach (`EmberImpact` sheet), burning cinders that
  bounce, a little ash, and a scorch whose cracks glow as it shrinks away (`Fx_Scorch`, `Fx_AshPuff`). Fixed: the
  gold mark stood up facing the camera like a sign instead of lying on the ground, and the landing effect never
  played (it was not registered with `VfxService`). Fall numbers in `WeatherConfig` (`emberFall*`,
  `emberTrail*`); the path is `WeatherEffects.EmberFall` (3 more tests, 324 in all).
- **Effect floors lie on the ground** (after play): the standing effects drew their floor side-on, a squashed band
  that stood up facing the camera like a card. Lightning's charging sigil, cracks and scorch, the fire blast's
  scorch, shock ring, dust and brands, the boss death's floor ring, smoke and void stain, and the level-up's gold
  streaks, plate and ring are now drawn top-down as their own sheets (`StrikeGround`, `BlastGround`, `VoidGround`,
  `LevelUpGround`, from `tools/pixelart/lib/ground.mjs`) that lie flat under the standing effect on its clock;
  `build.mjs` cuts the old floor band off (`floorCut`). A sheet names its floor in `SpriteSheet.groundSheet`
  (paired in `SpriteSheetLibrary`); `VfxService` draws it. The scythe's sweep now lies flat too, turned to the swing.

## 0.0.8: Graveyard keepers (2026-12-15)

- **Graveyard keepers**: three times a run (windows 1:00 to 3:00, 4:00 to 6:00 and 7:00 to 8:00, from the run's
  seed) a hooded keeper rises 15 to 25 units from the hero at a grave altar, under the banner A KEEPER RISES and a
  violet arrow at the screen edge. It waits 45 seconds from the start of its rise. Reaching it freezes the world and
  opens the deal panel: a light and a heavy deal, each a curse, a trial length and a reward, and Refuse.
- A deal is a trial: the curse takes hold and a violet ring of radius 6 lights up round the altar. Hold the ring for
  45 seconds (light) or 60 (heavy); outside it a 1.5-second grace ticks and the ring flashes. Pass and the keeper
  pays; leave too long and the trial breaks, the curse lifts and nothing is paid. A trial that overlaps a weather
  event or a boss pays one more item.
- Eleven curses (Quickened dead, Hardened dead, Frail flesh, Bloodless, Dim lantern; Hunted, Iron dead, Swarm, the
  keeper's hounds, Sealed Break, Silenced) and eight rewards (a weapon level, a passive stack, keeper's gold, a
  charge; an early evolution, a boss chest, two free picks, a full Break). Bloodless also stops the heal of a
  max-health raise. Items show in the chest panel, now six slots wide so a five-item boss chest still shows the
  bonus; gold, charges and a full meter show in a banner.
- Rules in `KeeperRules` (31 tests), tuning in `KeeperConfig` (the Keepers tab), `KeeperService` in every stage,
  `RunPhase.Deal`, the voxel `Keeper` rig and `Keeper_Altar`, the `KeeperRing` cue, the HUD trial box, an
  `Arrow_Keeper` sprite and five sounds. The cheat panel raises a keeper now and passes or breaks a trial.
- Lightning Strike lands with its damage: both strike sheets now open on the bolt's touch-down, with no sigil.
- Chests and the altar turn to face the camera.
- The scene smoke tests run on a fresh save in a temporary folder, so a player's own save cannot change them.
  356 EditMode tests.
- Editor: 3D Inspector previews and Project thumbnails for the game's voxel models, rigs and sprite sheets
  (`AssetPreviews`).
- Moved to 0.1 (Vertical slice): tuning every curse and reward in real runs, and a Break burst with more impact.

## 0.0.9: The Acolyte and the Ashwitch (2026-12-15)

- **Two new heroes**: the Acolyte (Holy Aura, +0.5 health per second and 1 reroll; unlocked by surviving to 5:00)
  and the Ashwitch (Fireball, +15% area; unlocked by 1,000 kills in total). The Hunter gets the +10% move speed
  the design always gave it.
- **Area**: a new stat that grows only the area weapons (Fireball's blast, Holy Aura, Scythe Reap's sweep,
  Lightning Strike, Poison Cloud and their evolutions); projectiles and Nova Ring keep their size.
  `PlayerStats.AreaMultiplier`, `UpgradeKind.Area`, `HeroDefinition.areaPercent`.
- **Breadth**: a new level-up card, +10% area per stack, up to 5. The pool has twenty-one cards.
- **Heroes remade**: all four heroes are drawn from one sculpted voxel kit in `tools/voxelart` (rounded, shaded
  limbs and a readable face, like the monsters). The Acolyte swings a censer of holy light; the Ashwitch wears a
  singed hat and carries a burning staff; the Gravedigger's lantern now swings at the hip.
- **Heroes screen**: each card shows a portrait of the hero, drawn from its rig when the content is built
  (`AssetPreviews.Portrait`, `Art/Pixel/Portraits`); a locked hero shows as a dark shape with a lock. The cards
  are narrower so four fit.
- 358 EditMode tests.

## 0.0.10: Dawn, endless mode and lanterns (2026-12-15)

- **Dawn**: at the run length (10:00), once no boss is alive, the dawn bell rings and every monster turns to ash
  and drops its XP; for 10 seconds of harvest the clock stops, nothing spawns, the hero takes no damage and every
  gem on the map flies in. Then the Dawn panel: **Leave** (1) ends the run with the win, **Stay the night** (2)
  banks the win (best time, gold, cleared) and goes on in endless mode. `RunPhase.Dawn`.
- **Endless mode**: the wave table from 5:00 to 10:00 plays again every five minutes, bursts and elites re-armed;
  each loop adds 50% enemy health and 25% gold (loop 1 x1.5, loop 2 x2). The HUD shows HARVEST and LOOP under
  the timer and banners each new loop. One graveyard keeper rises per loop (inside 1:00 to 3:00 of the loop);
  the weather keeps coming with its endless gaps. The night's gold (picked up since dawn plus the end-of-run
  gold for the night's kills and time) takes the last loop's multiplier, with Greed on top.
- **The Sexton**: at 20:00 a gaunt bell-ringer with a stovepipe hat, a hand bell and a lantern appears 24 units
  away under THE SEXTON COMES and an arrow at the screen edge. He walks straight at the hero at 1.5 times the
  hero's base speed, through everything; nothing hurts, slows or Breaks him, his bell rings faster as he nears,
  and his touch ends the night, revives or not. The end screen reads THE NIGHT IS OVER with the loop reached.
- **Longest night**: each stage keeps its longest endless run; the stage card in the lobby shows it under the
  best time. Old saves read it as 0.
- **Lanterns**: up to six lit lanterns stand 16 to 22 units from the hero, one more every 20 seconds, in each
  stage's style (lamp posts in the graveyard and the Drowned Chapel, braziers in the Ashen Abbey, torches in the
  Ossuary Hills and the Frostfell Barrows). They are props with 1 health: any weapon breaks one, it is no kill
  and gives no XP, and weapons aim at monsters first. Each drops floor food (60%, heals 30 on touch, stays if the
  hero is at full health), 5 gold (30%) or the Vacuum (10%, not before 3:00 and once every 3:00), which pulls in
  every gem on the map.
- Rules in `EndlessLoop`, `LanternRules`, the keeper schedule's endless window and `SaveData.longestNight`
  (34 tests, 399 in all); tuning in `EndlessConfig` and `LanternConfig`; `LanternService` and `SextonService` in
  every stage; the voxel `Sexton` rig, three lantern rigs, the roast, coins and Vacuum models; DawnAsh,
  LanternBreak, VacuumPull and SextonArrive effects; seven sounds. The cheat panel skips the clock to dawn, the
  next loop or the Sexton, brings the Sexton now, lights a lantern and drops food, gold or the Vacuum.
- Fixed: the cheat panel's kill-all overflowed the HUD's damage numbers (they are capped now).
- Moved to 0.1 (Vertical slice): tuning the loops, the Sexton's time and the lantern drops in real runs.

## 0.1: Vertical slice (2026-12-16)

The vertical slice is done: phases A (Tune), B (Polish) and C (publish on itch.io, deployed by CI from `main`), built
on `Version_0.1`. The outside playtest was dropped. The game ends here as a portfolio slice.

- **Run log**: every run writes a JSON log (hero, stage, weather, result and cause of death, level-ups, Break
  ready times and bursts, damage by source and by minute, bosses, the crowd every 30 seconds, keepers, lanterns
  and the build) to the save folder's `runlogs`. Damage names its source: an enemy, its shot, a boss's attack by
  name, Falling bones, Ash ground. In the Editor, **Tools > Hordebreak > Autopilot** plays runs to fill it.
- **Tuning from the run log** (sheet Changelog rows 41 to 43): stage shooters' shot damage about -20% (Lantern
  Wisp 6, Bone Archer 7, Ash Wraith 8, Frost Wraith 6); the Ossuary's falling bones 8 damage (was 12), first fall
  at 0:45 (was 0:30). The graveyard already matched the GDD curve and is unchanged.
- **Break the horde** redesigned: a shockwave runs out to 20 units in half a second and kills as its front passes;
  elites and bosses are hit once as it reaches them; a white-hot plasma blast with an arc pillar and shards at the
  hero, a high-resolution ring on the ground, and a HUD impact frame (speed lines and a short white flash, scaled
  by Reduce flashing).
- **Title screen**: the game opens on it once per session: Start, Options, Quit (hidden in the browser), the
  version.
- **Music**: seventeen generated tracks (`tools/audio/build_music.py`); each stage plays calm, drums and full
  layers in sync, the drums fading in at 3:00 and the full layer at 8:00; the lobby and boss fights have their own.
- **Options** in four tabs: Sound, Display (resolution, VSync and a frame cap for Windows; a render scale for the
  web), Accessibility (text and menu size 85% to 115%, high contrast, colour-blind safe magenta marks for enemy
  shots, warnings and embers) and Keys (keyboard and gamepad rebinding; prompts show the glyph of the device last
  used).
- Fixed: a boss burst on a frame at the 600 enemy cap was lost (the rest of a full wave is skipped, and a boss
  replaces the farthest ordinary enemy; regression test). The spawn ring follows the camera's reach, so enemies no
  longer spawn in sight on 32:9 screens.
- **Polish after the first itch.io deploy**: the Poison Cloud and the boss portal get a flat floor drawn top-down
  under the standing effect, as the lightning strike has; the hero's hurt is a white-then-red flash on the voxel
  hero instead of a flat sprite; the lobby's stage gates get a swirling veil in the arch and a rune ring on the
  doorstep, tinted by the stage, grey when locked and brighter when selected.
- **Cheat panel in every build**, the web build included, opened with F1 or the backquote key (`), since F1 opens
  the browser's help. In a run its Equipped section lists the build: evolve any equipped weapon now (whatever its
  level and passives) or remove it, add any passive, set a passive's stacks with -, + and Max, or remove it; a removed
  stack takes its effect back exactly. "The Sexton comes now" works from anywhere in a run: before dawn it starts the
  night first (the clock moves to the run's length and the win is banked, as staying banks it).
- **Phones and tablets**: the web page sees a device with no mouse or trackpad and, instead of loading the game,
  says it needs a keyboard or a gamepad (there are no touch controls), with a Load anyway button.
- **UI readability and overlaps**: text gets a hard drop shadow in place of the dark outline that thinned the pixel
  font's strokes; small text is larger (nothing under 15 px at 1280x720) and the dim greys lighter; the font atlas
  padding is 9 (was 4), which removes the stray marks above A and S in big titles. An open overlay (level-up, chest,
  deal, dawn, pause, end) hides the timer, weather, trial and boss bar behind it, and an open lobby menu (shop,
  heroes, options, title) hides the lobby's logo, hint, buttons, gold and stage card. The options keep one height
  across tabs with labels in one column; the boss name has a dark plate; the keeper's deal title is smaller; shop
  cards, key buttons and the stage card's Enter button are wider or taller so their text no longer wraps or spills.
- **Popups**: every window (level-up, chest, keeper's deal, dawn, pause, end, and the lobby's shop, heroes,
  options and title) is one size, 840 by 640 at 1280x720, the size of the Options' Display tab. They fade in with a
  small spring and fade out quickly (`PopupMotion`).
- **The lobby rebuilt**: the five stage gates stand on a ring round the hero's start, each in its stage's own voxel
  dress (the graveyard's ivy and spirit lanterns, the chapel's bell and pool, the ossuary's skulls and ribs, the
  abbey's braziers and embers, the barrows' snow, icicles and runes), turned towards the camera. The campfire is
  gone; the hero starts in the middle of the ring, and the camera looks past the hero (a stage's camera lead, 6
  units in the lobby) so all five gates are in view. The hint sits under the ring.
- **Heroes change on the spot**: picking a hero closes the window and the hero shrinks into a white flash and
  springs back as the new one, where they stood (`HeroSwap`, 0.5 seconds), instead of reloading the lobby.
- **Cheat badge**: a "Cheat panel (` or F1)" button in the bottom-left corner of every screen glows for the first
  seconds of a session, so testers know the panel is there; it opens the panel too.
- Version 0.1 in the player settings. 459 EditMode tests.

## 0.1 polish: the maps and the trailer (2026-12-17)

- **Floor effects over hazards**: the water, ash and ice tiles lie flat under the decals (`PixelGrid.TerrainLayer`),
  so auras, clouds, shadows and warning marks draw over a patch instead of vanishing under it.
- **Patch edges**: each side of a water, ash or ice patch that borders other ground gets an edge rim that spills a
  little past the edge and softens the stair-step outline: pale foam on the water, white frost on the ice, a glowing
  seam on the ash (`TerrainLook` rims, `TerrainMap.OpenSides`).
- **Ashen Abbey**: the ash is a smouldering crust, black plates split by molten cracks that glow, bloom and breathe
  in a slow wave (the voxel shader's glow pulse); embers and a breath of smoke rise off the fields round the hero,
  and small flames lick at the feet of whoever stands in them.
- **Frostfell Barrows**: the ice is glassy black ice, smooth blue tones with one sheen and a hairline crack per tile,
  glints that twinkle and a frost rim; ice chips spray back from a slide.
- **Drowned Chapel**: the water is a lighter teal that reads at night, with ripple arcs and twinkling glints; wading
  leaves ripple rings, and drops ring the water while it rains.
- **Ossuary Hills**: the hero and bosses show as a pale dithered silhouette where a cliff hides them
  (`SH_Actor_Silhouette`; the character materials mark the stencil, so it never covers a character in front).
- **Wind**: thin pale gust lines race over the ground instead of the brown dust bands.
- **HUD**: the timer sits on the screen's centre line, and the level, timer, weather, keeper and counters sit on dark
  plates so they stay readable over bright ground; the boss banner has a plate too.
- **Popups fit their content**: only the options (lobby and pause) keep the fixed 840 x 640 window, so their tabs
  never move; the level-up, chest, keeper's deal, dawn, end of run, shop and heroes are as big as what they hold
  (at least 560 wide) instead of a small island in a big frame.
- **Readability (maps)**: teal belongs to the XP gem alone, and no monster wears its stage's ground colours. Slimes
  are rose in the graveyard (was teal), ochre in the Drowned Chapel (was the bushes' green), green ichor in the
  Ossuary Hills (was the bone walls' tan); bats are lighter in the graveyard and the Drowned Chapel and ember-lit in
  the Ashen Abbey (were soot on soot). The ground gives way: Frostfell's grass is frosted straw and its ice patches
  dark (pale blue read as gems), ice rocks are dark stone under snow, the graveyard's mushrooms glow amber (were the
  gem's teal), bushes are darker with dark berries, and the litter's bones are weathered dull (`tools/voxelart/build.py`).
- **Heroes stand out**: a soft warm ring on the ground under the hero (`HeroRing`, `PlayerConfig.heroRing`); the
  Gravedigger wears a weathered taupe coat and a brown felt hat (moss grey and black vanished at night); the
  Ashwitch's robe is plum soot and her singes are clean bands, not speckle. Hero portraits: the first one baked could
  come out blank, so one picture is drawn and thrown away first.
- **Heroes**: four wider cards; every portrait is the art at exactly 3x and never shrinks, and names stay on one
  line, so all four heroes stand at one size and height (the Gravedigger and the Acolyte used to be squeezed).
- **Bosses clear of the HUD**: a boss never comes from straight up the screen, where it was first seen under the
  timer and its own name plate: it enters from the sides or the bottom (`BossEntry`, `WaveConfig.bossTopGap`, 60
  degrees either side of up). Characters that pass under the HUD's top plates (level and slots, timer and boss bar,
  counters, banner) dither away 65% of their pixels there, so the text reads over them (`HudView` hands the plates'
  screen rectangles to the voxel shader; `_HudFade` on the character materials).
- **HUD**: when Break the horde is ready, its bar grows and "SPACE BREAK THE HORDE" sits on a dark plate in light
  gold (dark text on the fill was lost on the glow's blue frame); damage numbers are larger (28 px, 36 px for big
  hits) with a dark outline; the chest's item icons are half again as big (84 px); the cheat badge is quiet at rest
  (dim, see-through, "Cheats (` / F1)") and shows in full while it glows (now 6 s), under the pointer or while open.
- **Lobby**: each gate carries a name plate over its arch, with its number key ("3 Ossuary Hills"), lit gold at the
  gate the hero stands at and dim while locked; the logo is the title screen's only (it covered the middle gate);
  the plaza's flagstones are three close mid greys with a little moss (was a loud light-and-dark checkerboard); the
  hero's ring and shadow lie on the raised plaza (`StageDefinition.floorHeight`); the hint sits at the foot of the
  screen, clear of the lamp posts. 465 EditMode tests.
- **Collectibles stand out**: every XP gem, lantern drop and shut chest lies on a light pool of its own colour
  that breathes (`GemGlow`, `DropGlow`, `ChestGlow`, frames picked by `Core/Rules/PickupGlow`); drops and chests also
  send out a glint ring each loop. Gems are a lighter, near-white teal (they read as the maps' teal water, ice and
  pines). Lantern drops are 1.5x bigger (`dropScale` 2.4) and glow: a red-glazed roast, gold coins with lit tops, a
  violet Vacuum (was brown, dull gold and iron grey, which read as dirt, slimes and stone). Chests lose the pillar of
  light and are lacquered, an elite's crimson and a boss's royal violet, bound in gold with a glowing lock (was oak and
  iron, which read as the ground); the `ChestBeam` sheet is gone. 470 EditMode tests.
- **Fix: the hero's water rings**: on the Drowned Chapel the hero's ripples showed only sometimes and wading slimes
  flooded the pools with rings. The hero and the horde shared one throttle on the ripple, and the horde used it up
  (measured: the hero got 0 of 15 ripples with slimes in the water, the slimes 19 a second). Now the hero ripples at
  once on stepping in and every step after, whatever the horde does (15 of 15), and the whole horde shares one effect
  per ground kind every 0.3 s (`Core/Rules/HordeFxGate`), only monsters near the hero (about 3 a second). The same
  fix covers sliding on ice and burning in ash. 475 EditMode tests.
- **Seeker Skulls (were Homing Missiles)**: the steel rocket did not belong in a graveyard. The weapon now fires
  burning skulls: a voxel skull (`Proj_SeekerSkull`, sockets lit violet) that faces where it flies, trailing violet
  ghostfire (`SkullFire`, drawn in `tools/pixelart/lib/projectiles.mjs`), bursting in violet sparks (`SkullHit`,
  `CastSkull`, `FizzleViolet`), with a ghostly whoosh and a ghostfire puff for sounds (`Fire_Skulls`, `Hit_Skull`) and
  a new icon. Its evolution, Will-o'-Wisps, gets its own look: pale blue-white spirit fire, bigger and brighter
  (`Wisp`, `CastWisp`, `WispHit`, `FizzleWisp`) and an ice-blue icon. Same stats and homing. The asset files keep
  the `HomingMissiles` name, which saves and run logs use. A projectile's voxel model now flies with its middle on the
  path, level with its sprite. The rocket's art, effects, sounds and `Proj_Missile` model are gone.
- `TerrainFxService` plays the ground's effects from the stage's `TerrainConfig`; Unity Recorder 5.1.8 added for
  capturing footage. 461 EditMode tests.
- **Trailer v2** (1:46, 1080p60): a logo intro, nine gameplay shots and an end card, each shot taken from a real run
  at normal speed (the build and the horde that minute really has), recorded in ProRes and encoded once, over one
  music track (the Graveyard Forest theme). The renders stay out of git (`production/media/*.mp4`).
