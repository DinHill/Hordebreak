using Hordebreak.Core;
using Hordebreak.Data;
using UnityEditor;

namespace Hordebreak.EditorTools
{
    /// <summary>
    /// 0.0.8's Graveyard keepers as assets (GDD: "Graveyard keepers"; numbers: balance sheet, Keepers tab): the shared
    /// KeeperConfig every stage run links to. Tuned numbers and the curse and reward tables survive a rebuild; the keeper's
    /// rig, its altar, the trial ring, the effects and the sounds are refreshed on every build.
    /// </summary>
    public static partial class SurvivorContentBuilder
    {
        private static KeeperConfig BuildKeepers()
        {
            KeeperConfig config = Asset<KeeperConfig>("Run/KeeperConfig", a =>
            {
                Set(a, ("riseTime", 1.5f), ("spotMinDistance", 15f), ("spotMaxDistance", 25f), ("spotTries", 8),
                    ("waitTime", 45f), ("reachRadius", 1.5f), ("ringRadius", 6f), ("graceTime", 1.5f),
                    ("lightTrialTime", 45f), ("heavyTrialTime", 60f), ("goldBase", 20), ("goldPerMinute", 10),
                    ("bonusFallbackGold", 25), ("unpayableGold", 25), ("unpayableHeal", 20f));
                Put(a, "windowStarts", new[] { 60f, 240f, 420f });
                Put(a, "windowLengths", new[] { 120f, 120f, 60f });
                Put(a, "curses", KeeperRules.DefaultCurses);
                Put(a, "rewards", KeeperRules.DefaultRewards);
            });

            // Looks and sounds: refreshed on every build.
            Set(config, ("keeperRig", TryRig("Keeper")), ("altarModel", TryModel("Keeper_Altar")),
                ("ringSheet", sheets.TryGetValue("KeeperRing", out SpriteSheet ring) ? ring : null));
            SetCue(config, "riseVfx", new VfxCue(Fx("BossPortal"), 0.6f, sheet: Sheet("BossPortal"), sheetScale: 0.6f));
            SetCue(config, "breakVfx", new VfxCue(Fx("Poof"), 2f, sheet: Sheet("Poof"), sheetScale: 1.5f));
            Put(config, "riseSfx", Sfx(0.9f, 1f, 1, "Keeper_Rise"));
            Put(config, "dealSfx", Sfx(0.9f, 0.5f, 1, "Keeper_Deal"));
            Put(config, "outsideSfx", Sfx(0.6f, 0.1f, 2, "Keeper_Tick"));
            Put(config, "passSfx", Sfx(0.9f, 0.5f, 1, "Keeper_Pass"));
            Put(config, "breakSfx", Sfx(0.9f, 0.5f, 1, "Keeper_Break"));
            EditorUtility.SetDirty(config);
            return config;
        }
    }
}
