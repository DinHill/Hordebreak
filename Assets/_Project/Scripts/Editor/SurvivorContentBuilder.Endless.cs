using System.Collections.Generic;
using Hordebreak.Data;
using UnityEditor;

namespace Hordebreak.EditorTools
{
    /// <summary>
    /// 0.0.10's dawn, endless mode and lanterns as assets (GDD: "End of run and endless mode", "Planned pickups"; numbers:
    /// balance sheet, Run_Globals and Pickups tabs): the shared EndlessConfig and LanternConfig every stage run links to,
    /// and one breakable lantern per stage style (lamp post, brazier, torch). Tuned numbers survive a rebuild; the Sexton's
    /// rig, the lanterns' and drops' models, the effects and the sounds are refreshed on every build.
    /// </summary>
    public static partial class SurvivorContentBuilder
    {
        /// <summary>Each stage's lantern style: the graveyard and the Drowned Chapel have lamp posts, the abbey braziers.</summary>
        private static readonly Dictionary<string, string> LanternStyleOf = new Dictionary<string, string>
        {
            ["DrownedChapel"] = "LampPost", ["AshenAbbey"] = "Brazier", ["OssuaryHills"] = "Torch", ["FrostfellBarrows"] = "Torch",
        };

        private const string GraveyardLanternStyle = "LampPost";

        private static EndlessConfig BuildEndless()
        {
            EndlessConfig config = Asset<EndlessConfig>("Run/EndlessConfig", a => Set(a,
                ("harvestSeconds", 10f), ("loopStart", 300f), ("loopLength", 300f), ("healthPerLoop", 0.5f), ("goldPerLoop", 0.25f),
                ("sextonTime", 1200f), ("sextonSpeed", 1.5f), ("sextonRadius", 0.6f), ("sextonDistance", 24f), ("sextonScale", 1.3f),
                ("bellGapFar", 2.4f), ("bellGapNear", 0.7f), ("bellNearDistance", 6f)));

            // Looks and sounds: refreshed on every build.
            Set(config, ("sextonRig", TryRig("Sexton")));
            SetCue(config, "ashVfx", new VfxCue(Fx("DawnAsh")));
            SetCue(config, "sextonArriveVfx", new VfxCue(Fx("SextonArrive"), 1.2f));
            Put(config, "dawnSfx", Sfx(1f, 1f, 1, "Dawn_Bell"));
            Put(config, "loopSfx", Sfx(0.8f, 1f, 1, "Loop_Bell"));
            Put(config, "sextonArriveSfx", Sfx(1f, 1f, 1, "Sexton_Toll"));
            Put(config, "sextonBellSfx", Sfx(0.7f, 0.2f, 2, "Sexton_Bell"));
            EditorUtility.SetDirty(config);
            return config;
        }

        private static LanternConfig BuildLanterns()
        {
            LanternConfig config = Asset<LanternConfig>("Run/LanternConfig", a => Set(a,
                ("maxLanterns", 6), ("interval", 20f), ("lightMinDistance", 16f), ("lightMaxDistance", 22f), ("removeDistance", 45f),
                ("spotTries", 6), ("foodWeight", 0.6f), ("goldWeight", 0.3f), ("vacuumWeight", 0.1f), ("vacuumEarliest", 180f),
                ("vacuumCooldown", 180f), ("foodHeal", 30f), ("gold", 5), ("maxDrops", 12), ("touchRadius", 0.5f),
                ("hoverHeight", 0.15f), ("bobHeight", 0.08f), ("spinSpeed", 90f), ("glowRate", 0.8f)));

            Set(config, ("foodModel", TryModel("Pickup_Roast")), ("goldModel", TryModel("Pickup_Coins")),
                ("vacuumModel", TryModel("Pickup_Vacuum")), ("dropGlow", Sheet("DropGlow")), // the light pools (0.1 readability)
                ("dropScale", 2.4f)); // a look, not tuning: 1.5x the 0.0.9 size, so drops read on every ground (0.1)
            SetCue(config, "vacuumVfx", new VfxCue(Fx("VacuumPull"), 1f, followPlayer: true));
            Put(config, "eatSfx", Sfx(0.8f, 0.1f, 2, "Pickup_Eat"));
            Put(config, "goldSfx", Sfx(0.7f, 0.05f, 2, "Gold_Pickup"));
            Put(config, "vacuumSfx", Sfx(0.9f, 0.5f, 1, "Pickup_Vacuum"));
            EditorUtility.SetDirty(config);
            return config;
        }

        /// <summary>The breakable lantern of one style: a stationary enemy with 1 health that drops nothing itself.</summary>
        private static EnemyDefinition LanternEnemy(string style)
        {
            EnsureFolder(DataDir + "/Enemies/Lanterns");
            EnemyDefinition lantern = Asset<EnemyDefinition>("Enemies/Lanterns/Lantern_" + style, a => Set(a,
                ("displayName", "Lantern"), ("maxHealth", 1f), ("moveSpeed", 0f), ("contactDamage", 0f), ("radius", 0.45f),
                ("xpDrop", 0)));
            Set(lantern, ("behaviour", EnemyBehaviour.Prop), ("rig", TryRig("Lantern_" + style)), ("spriteScale", 1f),
                ("isBoss", false));
            SetCue(lantern, "deathVfx", new VfxCue(Fx("LanternBreak")));
            Put(lantern, "deathSfx", Sfx(0.8f, 0.05f, 2, "Lantern_Break"));
            return lantern;
        }

        /// <summary>The lantern for a stage recipe's id, or the graveyard's for any other run.</summary>
        private static EnemyDefinition LanternFor(string stageId, Dictionary<string, EnemyDefinition> lanterns)
        {
            string style = stageId != null && LanternStyleOf.TryGetValue(stageId, out string s) ? s : GraveyardLanternStyle;
            if (!lanterns.TryGetValue(style, out EnemyDefinition lantern)) lanterns[style] = lantern = LanternEnemy(style);
            return lantern;
        }
    }
}
