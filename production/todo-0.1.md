# Hordebreak 0.1: Vertical slice

Status: [ ] to do, [~] in progress, [x] done. Starts after the three hooks are built: Break the horde (0.0.6),
the Weather system (0.0.7) and Graveyard keepers (0.0.8). Roadmap row: the three hooks polished, one stage complete
from title to results, first outside playtest.

## Carried in from 0.0.6 (owner, 2026-12-11)
- [ ] Balance and feel of Break the horde in real ten-minute runs: a Break ready every 30 to 60 seconds, and a burst
      that feels earned, not a walk. Knobs: `BreakConfig` asset and the balance sheet's `Break` tab
- [ ] Recheck the ten-minute difficulty curve with the burst, the weather and the shrines in play
      (GDD Difficulty and pacing, `Power_vs_Threat` tab)
- [ ] Put the web build online (itch.io or GitHub Pages, owner's choice) and test it on a real laptop GPU

## Carried in from 0.0.7 (2026-12-14)
- [ ] Tune each weather's strength and numbers until it feels fair (`WeatherConfig` asset, balance sheet `Weather`
      tab). From play: the screen reaches about 13 units from the hero sideways and 15 up and down, so fog's sight
      of 12, the blizzard's 14 and the ash storm's 16 mostly fog the screen's edges; fog reads well at full
      strength, the others are mild
- [ ] Profile the weathers in the web build (Editor: about 0.3 ms more with ash storm or fog at 50 enemies)
