using System;
using System.Collections.Generic;
using System.Reflection;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hordebreak.EditorTools
{
    /// <summary>
    /// 0.0.3 and 0.0.4's build structure and fights as assets (GDD: "Weapon levels, slots and evolutions", "Chests and
    /// rewards", "Elites and bosses", "Stages", "Audio"): weapon level tables, icons and sounds; the ten evolutions and
    /// their partner passives; the Gold card; the chests; elite packs in every stage's waves; every boss's attacks; each
    /// stage's own monsters (ranged, splitters, shields, lungers, death blasts) and its second boss; the Ossuary's falling
    /// bones; the shared audio. New tuning is written once (or on Reset Tuning); looks and sounds on every build.
    /// Missing voxel models (tools/voxelart/build.py not yet run) leave the sprite standing in, with a warning.
    /// </summary>
    public static partial class SurvivorContentBuilder
    {
        private const string SfxDir = Root + "/Audio/Sfx";
        private const string IconDir = Root + "/Art/Pixel/Icons";

        /// <summary>Elite packs (GDD "Elites"): the time each arrives, and which of the stage's four monsters leads it.</summary>
        private static readonly (float time, int enemy)[] ElitePacks = { (150f, 0), (210f, 1), (390f, 2), (450f, 0), (510f, 1) };
        private const int PackSize = 8;
        private const float SecondBossTime = 540f;

        // ---------------- Entry point (called from BuildAll) ----------------

        /// <summary>Everything this file adds, for the graveyard run and every stage. Call after BuildStages.</summary>
        private static void BuildStructure(RunConfig graveRun, WeaponDefinition[] weapons, EnemyDefinition[] graveEnemies)
        {
            EnsureFolder(DataDir + "/Weapons/Evolved");
            AudioConfig audio = BuildAudio();
            BuildMusic(audio);
            ChestConfig chests = BuildChests();
            BreakConfig breakConfig = BuildBreak();
            WeatherConfig weather = BuildWeather();
            KeeperConfig keepers = BuildKeepers();
            EndlessConfig endless = BuildEndless();
            LanternConfig lanternConfig = BuildLanterns();
            var lanterns = new Dictionary<string, EnemyDefinition>();
            var lanternOf = new Dictionary<RunConfig, EnemyDefinition> { [graveRun] = LanternFor(null, lanterns) };
            UpgradeDefinition gold = Upgrade("Gold", "Gold Pouch", "+25 gold.", UpgradeKind.Gold, 25f, 99, 0.4f);
            Put(gold, "icon", Icon("Gold"));
            BuildWeapons(graveRun, weapons);
            TagWeaponElements();
            BuildEliteLooks(graveRun.Waves);
            BuildBossAttacks(graveEnemies[3], graveEnemies[0]);
            AddElitePacks(graveRun.Waves, graveEnemies);

            VfxConfig vfx = graveRun.Vfx;
            Set(vfx, ("telegraph", Sheet("Telegraph")), ("telegraphLine", Sheet("TelegraphLine")));

            var runs = new List<RunConfig> { graveRun };
            foreach (StageRecipe recipe in StageRecipes())
            {
                RunConfig run = AssetDatabase.LoadAssetAtPath<RunConfig>($"{DataDir}/Stages/{recipe.Id}/RunConfig.asset");
                if (run == null) continue;
                runs.Add(run);
                lanternOf[run] = LanternFor(recipe.Id, lanterns);
                BuildStageMonsters(recipe, run);
            }
            foreach (RunConfig run in runs)
            {
                Set(run, ("chests", chests), ("audio", audio), ("breakConfig", breakConfig), ("weatherConfig", weather),
                    ("keeperConfig", keepers), ("endless", endless), ("lanterns", lanternConfig), ("lanternEnemy", lanternOf[run]));
                AddMissing(run, "upgrades", new List<Object> { gold });
            }
            var lobbyRun = AssetDatabase.LoadAssetAtPath<RunConfig>(DataDir + "/Stages/Lobby/RunConfig.asset");
            if (lobbyRun != null) Set(lobbyRun, ("audio", audio), ("chests", null), ("breakConfig", null), ("weatherConfig", null),
                ("keeperConfig", null), ("endless", null), ("lanterns", null), ("lanternEnemy", null));
        }

        // ---------------- Weapons: icons, sounds, levels, evolutions ----------------

        private sealed class Evolution
        {
            public string Base, File, Name, Description, Partner;
            public WeaponPattern Pattern;
            public (string, object)[] Stats;
        }

        private static readonly (string weapon, string fire, string hit)[] WeaponSounds =
        {
            ("ArcBolt", "Fire_ArcBolt", "Hit_Zap"), ("NovaRing", "Fire_NovaRing", "Hit_Spark"),
            ("ShardFan", "Fire_ShardFan", "Hit_Ice"), ("Fireball", "Fire_Fireball", "Hit_Fire"),
            ("SpiritOrbs", "Fire_SpiritOrbs", "Hit_Orb"), ("LightningStrike", "Fire_Lightning", "Hit_Thunder"),
            ("HolyAura", "Fire_HolyAura", null), ("ScytheReap", "Fire_Scythe", "Hit_Slash"),
            ("HomingMissiles", "Fire_Skulls", "Hit_Skull"), ("PoisonCloud", "Fire_PoisonCloud", "Hit_Poison"),
        };

        /// <summary>The ten evolutions (GDD, adapted to the weapon patterns): each base weapon at its top level, plus its partner passive.</summary>
        private static Evolution[] Evolutions() => new[]
        {
            new Evolution { Base = "ArcBolt", File = "StormLance", Name = "Storm Lance", Partner = "Piercing", Pattern = WeaponPattern.AimedAtNearest,
                Description = "Lances of lightning that pierce the horde and arc on to the next monster.",
                Stats = new (string, object)[] { ("damage", 22f), ("cooldown", 0.6f), ("projectiles", 2), ("spreadDegrees", 10f), ("pierce", 4),
                    ("targetRange", 16f), ("projectileSpeed", 24f), ("projectileLifetime", 1.2f), ("projectileRadius", 0.35f), ("chainShare", 0.6f) } },
            new Evolution { Base = "NovaRing", File = "GraveBloom", Name = "Grave Bloom", Partner = "Haste", Pattern = WeaponPattern.Radial,
                Description = "Three rings bloom in turn, each a little further round.",
                Stats = new (string, object)[] { ("damage", 14f), ("cooldown", 2f), ("projectiles", 16), ("spreadDegrees", 360f), ("pierce", 4),
                    ("projectileSpeed", 11f), ("projectileLifetime", 1f), ("projectileRadius", 0.45f), ("repeats", 2),
                    ("repeatInterval", 0.25f), ("repeatTurn", 11.25f) } },
            new Evolution { Base = "ShardFan", File = "BoneGale", Name = "Bone Gale", Partner = "Multishot", Pattern = WeaponPattern.Radial,
                Description = "A gale of shards all around you that nothing stops.",
                Stats = new (string, object)[] { ("damage", 10f), ("cooldown", 0.9f), ("projectiles", 12), ("spreadDegrees", 360f), ("pierce", 999),
                    ("projectileSpeed", 15f), ("projectileLifetime", 0.9f), ("projectileRadius", 0.3f) } },
            new Evolution { Base = "Fireball", File = "MeteorFall", Name = "Meteor Fall", Partner = "Power", Pattern = WeaponPattern.Strike,
                Description = "Meteors crash down on the horde in great bursts of fire.",
                Stats = new (string, object)[] { ("damage", 45f), ("cooldown", 2.4f), ("projectiles", 3), ("targetRange", 12f), ("areaRadius", 3f) } },
            new Evolution { Base = "SpiritOrbs", File = "SoulLantern", Name = "Soul Lantern", Partner = "Magnet", Pattern = WeaponPattern.Orbit,
                Description = "Six orbs that never go out, and gems fly to you from further away.",
                Stats = new (string, object)[] { ("damage", 14f), ("cooldown", 4f), ("projectiles", 6), ("pierce", 999), ("projectileSpeed", 9f),
                    ("projectileLifetime", 4.05f), ("projectileRadius", 0.55f), ("orbitRadius", 2.8f), ("rehitInterval", 0.4f),
                    ("pickupRadiusBonus", 30f) } },
            new Evolution { Base = "LightningStrike", File = "Thunderhead", Name = "Thunderhead", Partner = "Wisdom", Pattern = WeaponPattern.Strike,
                Description = "A storm overhead: bolts fall on four monsters at a time, again and again.",
                Stats = new (string, object)[] { ("damage", 30f), ("cooldown", 0.9f), ("projectiles", 4), ("targetRange", 13f), ("areaRadius", 1.6f) } },
            new Evolution { Base = "HolyAura", File = "Sanctum", Name = "Sanctum", Partner = "Regeneration", Pattern = WeaponPattern.Aura,
                Description = "A wide holy circle that sears the horde and mends you for every monster it burns.",
                Stats = new (string, object)[] { ("damage", 9f), ("cooldown", 0.5f), ("projectiles", 1), ("areaRadius", 4f), ("healPerHit", 0.04f) } },
            new Evolution { Base = "ScytheReap", File = "ReapersWaltz", Name = "Reaper's Waltz", Partner = "Swiftness", Pattern = WeaponPattern.Sweep,
                Description = "The scythe whirls all the way round you.",
                Stats = new (string, object)[] { ("damage", 34f), ("cooldown", 1.1f), ("projectiles", 1), ("spreadDegrees", 360f), ("targetRange", 3.6f) } },
            new Evolution { Base = "HomingMissiles", File = "WillOWisps", Name = "Will-o'-Wisps", Partner = "Velocity", Pattern = WeaponPattern.AimedAtNearest,
                Description = "Four hungry wisps that hunt monsters down and burst among them.",
                Stats = new (string, object)[] { ("damage", 16f), ("cooldown", 1.1f), ("projectiles", 4), ("spreadDegrees", 120f), ("pierce", 0),
                    ("targetRange", 16f), ("projectileSpeed", 10f), ("projectileLifetime", 3f), ("projectileRadius", 0.35f),
                    ("homingTurnDegrees", 300f), ("areaRadius", 1.4f) } },
            new Evolution { Base = "PoisonCloud", File = "BlightMire", Name = "Blight Mire", Partner = "Vitality", Pattern = WeaponPattern.Cloud,
                Description = "Wide, lasting mires of blight that bog the horde down.",
                Stats = new (string, object)[] { ("damage", 6f), ("cooldown", 2.4f), ("projectiles", 3), ("targetRange", 10f), ("areaRadius", 2.6f),
                    ("zoneDuration", 6f), ("zoneTickInterval", 0.35f), ("slowTo", 0.7f), ("slowSeconds", 0.5f) } },
        };

        /// <summary>Fields that make up how a weapon looks and sounds: an evolution copies its base weapon's on every build.</summary>
        private static readonly string[] LookFields =
        {
            "projectileSprite", "projectileSpriteScale", "projectileModel", "projectileScale", "projectileSpin", "projectileHeight",
            "projectileRoll", "projectileFrameRate", "projectilePulse", "projectilePulseRate", "projectileFrames", "trail",
            "zoneModel", "zoneSprite", "zoneSpin", "zonePulse", "castVfx", "impactVfx", "expireVfx", "fireSfx", "hitSfx",
        };

        private static void BuildWeapons(RunConfig run, WeaponDefinition[] weapons)
        {
            var byName = new Dictionary<string, WeaponDefinition>();
            foreach (WeaponDefinition w in weapons) byName[w.name] = w;

            foreach ((string weapon, string fire, string hit) in WeaponSounds)
            {
                if (!byName.TryGetValue(weapon, out WeaponDefinition w)) continue;
                Put(w, "icon", Icon(weapon));
                // An aura "fires" every tick: its hum plays at most every few seconds.
                bool aura = w.Pattern == WeaponPattern.Aura;
                Put(w, "fireSfx", Sfx(aura ? 0.25f : 0.35f, aura ? 4f : 0.08f, 2, fire));
                Put(w, "hitSfx", hit != null ? Sfx(0.3f, 0.05f, 3, hit) : new SfxCue());
                if (IsDefaultTable(w.Levels)) Put(w, "levels", LevelTable(w.Pattern));
                EditorUtility.SetDirty(w);
            }

            var passives = new Dictionary<string, UpgradeDefinition>();
            foreach (UpgradeDefinition u in run.Upgrades)
            {
                if (u == null) continue;
                if (u.Kind != UpgradeKind.NewWeapon) passives[u.name] = u;
                Put(u, "icon", u.Kind == UpgradeKind.NewWeapon ? null : Icon(u.name));
                EditorUtility.SetDirty(u);
            }

            foreach (Evolution e in Evolutions())
            {
                if (!byName.TryGetValue(e.Base, out WeaponDefinition from)) continue;
                WeaponDefinition evo = Asset<WeaponDefinition>("Weapons/Evolved/" + e.File, a =>
                {
                    var stats = new List<(string, object)> { ("displayName", e.Name), ("description", e.Description), ("pattern", e.Pattern) };
                    stats.AddRange(e.Stats);
                    Set(a, stats.ToArray());
                });
                CopyFields(from, evo, LookFields);
                Set(evo, ("isEvolution", true), ("evolution", null), ("partner", null), ("icon", Icon(e.File)));
                if (from.Evolution == null) Set(from, ("evolution", evo));
                if (from.Partner == null && passives.TryGetValue(e.Partner, out UpgradeDefinition partner)) Set(from, ("partner", partner));
            }
            // The Will-o'-Wisps are not the Seeker Skulls' skulls: pale blue-white spirit fire, bigger and brighter (0.1).
            var wisps = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(DataDir + "/Weapons/Evolved/WillOWisps.asset");
            if (wisps != null)
                ProjectileLook(wisps, null, sprite: "Wisp", spriteScale: 1.15f, height: 0.6f,
                    cast: new VfxCue(Fx("CastWisp"), 1f, minInterval: 0.1f),
                    impact: new VfxCue(Fx("WispHit"), 1.2f, alignToDirection: true, minInterval: 0.03f, sheet: Sheet("SparkIce")),
                    expire: new VfxCue(Fx("FizzleWisp"), 1f, minInterval: 0.03f),
                    trail: new[] { Trail("Fx_Shard_Ice", 0.05f, 0.35f, 0.5f, 0f, scatter: 0.25f, rise: 0.8f, spin: 360f, height: 0.6f) });
            // Meteors fall as the fireball's burst, bigger.
            var meteor = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(DataDir + "/Weapons/Evolved/MeteorFall.asset");
            if (meteor != null) SetCue(meteor, "impactVfx", new VfxCue(Fx("FireBlast"), 2f, minInterval: 0.05f, sheet: Sheet("FireBlast"), sheetScale: 2f));
        }

        private static bool IsDefaultTable(IReadOnlyList<WeaponLevelStep> levels)
        {
            List<WeaponLevelStep> d = WeaponLevelStep.DefaultTable();
            if (levels == null || levels.Count == 0) return true;
            if (levels.Count != d.Count) return false;
            for (int i = 0; i < d.Count; i++)
            {
                WeaponLevelStep a = levels[i], b = d[i];
                if (a.DamagePercent != b.DamagePercent || a.CooldownPercent != b.CooldownPercent || a.Projectiles != b.Projectiles ||
                    a.Pierce != b.Pierce || a.AreaPercent != b.AreaPercent || a.DurationPercent != b.DurationPercent || a.Text != b.Text)
                    return false;
            }
            return true;
        }

        /// <summary>Four steps per weapon (level 1 to 5), suited to how it attacks. Formula: GDD "Weapon levels".</summary>
        private static List<WeaponLevelStep> LevelTable(WeaponPattern pattern)
        {
            switch (pattern)
            {
                case WeaponPattern.Orbit: return new List<WeaponLevelStep>
                {
                    new WeaponLevelStep(projectiles: 1), new WeaponLevelStep(damagePercent: 25f),
                    new WeaponLevelStep(durationPercent: 30f), new WeaponLevelStep(damagePercent: 20f, projectiles: 1),
                };
                case WeaponPattern.Strike: return new List<WeaponLevelStep>
                {
                    new WeaponLevelStep(projectiles: 1), new WeaponLevelStep(areaPercent: 25f),
                    new WeaponLevelStep(damagePercent: 30f), new WeaponLevelStep(cooldownPercent: 15f, projectiles: 1),
                };
                case WeaponPattern.Sweep: return new List<WeaponLevelStep>
                {
                    new WeaponLevelStep(areaPercent: 25f), new WeaponLevelStep(damagePercent: 30f),
                    new WeaponLevelStep(cooldownPercent: 15f), new WeaponLevelStep(projectiles: 1),
                };
                case WeaponPattern.Aura: return new List<WeaponLevelStep>
                {
                    new WeaponLevelStep(areaPercent: 20f), new WeaponLevelStep(damagePercent: 30f),
                    new WeaponLevelStep(cooldownPercent: 15f), new WeaponLevelStep(damagePercent: 25f, areaPercent: 25f),
                };
                case WeaponPattern.Cloud: return new List<WeaponLevelStep>
                {
                    new WeaponLevelStep(projectiles: 1), new WeaponLevelStep(durationPercent: 30f),
                    new WeaponLevelStep(areaPercent: 25f), new WeaponLevelStep(damagePercent: 25f, projectiles: 1),
                };
                default: return WeaponLevelStep.DefaultTable();
            }
        }

        // ---------------- Chests, elites, audio ----------------

        private static ChestConfig BuildChests()
        {
            ChestConfig chests = Asset<ChestConfig>("Run/ChestConfig", a => Set(a,
                ("maxChests", 16), ("openRadius", 1.1f), ("revealSeconds", 1.2f), ("eliteThreeChance", 0.2f), ("bossFiveChance", 0.3f),
                ("eliteGoldMin", 10), ("eliteGoldMax", 25), ("bossGold", 50), ("emptyItemGold", 25), ("emptyItemHeal", 20f),
                ("glowRate", 0.7f), ("openLinger", 2f)));
            Set(chests, ("eliteModel", TryModel("Chest_Elite")), ("eliteOpenModel", TryModel("Chest_Elite_Open")),
                ("bossModel", TryModel("Chest_Boss")), ("bossOpenModel", TryModel("Chest_Boss_Open")), ("glow", Sheet("ChestGlow")));
            // The world is frozen while a chest shows: its bursts play in unscaled time.
            SetCue(chests, "openVfx", new VfxCue(null, 1f, unscaledTime: true, sheet: Sheet("ChestOpen")));
            SetCue(chests, "evolveVfx", new VfxCue(null, 1f, followPlayer: true, unscaledTime: true, sheet: Sheet("EvolutionBurst")));
            Put(chests, "dropSfx", Sfx(0.7f, 0.2f, 2, "Chest_Drop"));
            Put(chests, "openSfx", Sfx(0.8f, 0.2f, 1, "Chest_Open"));
            Put(chests, "itemSfx", Sfx(0.6f, 0.1f, 2, "Chest_Item"));
            Put(chests, "evolveSfx", Sfx(0.9f, 0.3f, 1, "Evolution"));
            EditorUtility.SetDirty(chests);
            return chests;
        }

        /// <summary>Break the horde (GDD; numbers: balance sheet, Break tab). Tuned values survive a rebuild; the cues are refreshed.</summary>
        private static BreakConfig BuildBreak()
        {
            BreakConfig config = Asset<BreakConfig>("Run/BreakConfig", a => Set(a,
                ("basePoints", 30f), ("pointsPerMinute", 35f), ("killPoints", 1f), ("elitePoints", 10f), ("drainDelay", 3f),
                ("drainPerSecond", 0.06f), ("burstRadius", 20f), ("bossDamageShare", 0.15f), ("knockback", 4f),
                ("slowDuration", 1.5f), ("slowSpeed", 0.3f), ("burstShake", 8f), ("waveSeconds", 0.5f), ("impactSeconds", 0.35f),
                ("impactFlash", 0.35f)));
            // The world runs slow after the burst: its blast plays on real time so it stays sharp. The shockwave's ring is
            // BreakService's own (the BreakWave sheet), drawn at the front that kills.
            SetCue(config, "burstVfx", new VfxCue(Fx("BreakBurst"), 1f, unscaledTime: true, sheet: Sheet("BreakCore"), sheetScale: 2f));
            Put(config, "waveSheet", Sheet("BreakWave"));
            Put(config, "burstSfx", Sfx(1f, 0.5f, 1, "Break_Burst"));
            Put(config, "readySfx", Sfx(0.8f, 0.5f, 1, "Break_Ready"));
            Put(config, "notReadySfx", Sfx(0.5f, 0.12f, 1, "Break_NotReady"));
            EditorUtility.SetDirty(config);
            return config;
        }

        private static void BuildEliteLooks(WaveConfig waves)
        {
            Set(waves, ("eliteAura", Sheet("EliteAura")), ("eliteAuraScale", 1.2f));
            SetCue(waves, "eliteDeathVfx", new VfxCue(null, 1f, sheet: Sheet("EliteDeath")));
            Put(waves, "eliteSpawnSfx", Sfx(0.6f, 0.3f, 1, "Enemy_Spawn_Elite"));
            Put(waves, "eliteDeathSfx", Sfx(0.7f, 0.1f, 2, "Enemy_EliteDeath"));
            EditorUtility.SetDirty(waves);
        }

        /// <summary>Adds the elite packs to a wave table that has none yet. <paramref name="four"/>: the stage's shambler, runner, brute, boss.</summary>
        private static void AddElitePacks(WaveConfig waves, EnemyDefinition[] four)
        {
            var list = new List<SpawnWave>(waves.Waves);
            foreach (SpawnWave w in list)
            {
                if (w.Elites > 0) return;
            }
            foreach ((float time, int enemy) in ElitePacks) list.Add(new SpawnWave(four[enemy], time, 0f, 0f, 0f, PackSize, 1));
            SetWaves(waves, list);
            EditorUtility.SetDirty(waves);
        }

        private static AudioConfig BuildAudio()
        {
            AudioConfig audio = Asset<AudioConfig>("Run/AudioConfig", a => Set(a,
                ("voices", 32), ("bigGemValue", 5), ("gemStreakStep", 0.5f), ("gemStreakMax", 12f), ("gemStreakReset", 0.6f),
                ("musicFade", 1.5f)));
            Put(audio, "playerHurt", Sfx(0.7f, 0.15f, 1, "Player_Hurt"));
            Put(audio, "playerDeath", Sfx(0.9f, 1f, 1, "Player_Death"));
            Put(audio, "levelUp", Sfx(0.8f, 0.2f, 1, "LevelUp"));
            Put(audio, "cardPick", Sfx(0.7f, 0.1f, 1, "Card_Pick"));
            Put(audio, "gemPickup", Sfx(0.35f, 0.03f, 4, "Gem_Pickup"));
            Put(audio, "gemBig", Sfx(0.5f, 0.05f, 2, "Gem_Big"));
            Put(audio, "goldPickup", Sfx(0.5f, 0.15f, 1, "Gold_Pickup"));
            Put(audio, "healPickup", Sfx(0.6f, 0.2f, 1, "Heal_Pickup"));
            Put(audio, "bossWarning", Sfx(0.9f, 1f, 1, "Boss_Warning"));
            Put(audio, "bossDeath", Sfx(1f, 0.5f, 1, "Boss_Death"));
            Put(audio, "runWin", Sfx(0.9f, 1f, 1, "Run_Win"));
            Put(audio, "runLose", Sfx(0.9f, 1f, 1, "Run_Lose"));
            Put(audio, "gateEnter", Sfx(0.8f, 0.5f, 1, "Gate_Enter"));
            Put(audio, "uiHover", Sfx(0.3f, 0.03f, 2, "Ui_Hover"));
            Put(audio, "uiClick", Sfx(0.5f, 0.03f, 2, "Ui_Click"));
            Put(audio, "uiConfirm", Sfx(0.6f, 0.05f, 1, "Ui_Confirm"));
            Put(audio, "uiBack", Sfx(0.5f, 0.05f, 1, "Ui_Back"));
            Put(audio, "uiPause", Sfx(0.5f, 0.1f, 1, "Ui_Pause"));
            EditorUtility.SetDirty(audio);
            return audio;
        }

        // ---------------- Bosses ----------------

        /// <summary>The graveyard's Warden (and each stage's recoloured skull): it calls its own monsters, slams, then charges.</summary>
        private static void BuildBossAttacks(EnemyDefinition boss, EnemyDefinition summon)
        {
            SetAttacks(boss, new List<BossAttack>
            {
                Attack(new BossAttack(BossAttackKind.Summon, 6f, 0.8f, radius: 2.5f, count: 6, summon: summon)),
                Attack(new BossAttack(BossAttackKind.Slam, 4f, 1.1f, radius: 3f, damage: 25f)),
                Attack(new BossAttack(BossAttackKind.Charge, 4f, 0.9f, speedMultiplier: 4f, duration: 0.9f, range: 9f)),
            });
            BossSounds(boss);
        }

        private static void BossSounds(EnemyDefinition boss)
        {
            Put(boss, "arriveSfx", Sfx(0.9f, 1f, 1, "Boss_Arrive"));
            Put(boss, "deathSfx", Sfx(1f, 0.5f, 1, "Boss_Death"));
            EditorUtility.SetDirty(boss);
        }

        /// <summary>Writes a boss's attacks, keeping a list already tuned by hand (only an empty list is filled, or on Reset Tuning).</summary>
        private static void SetAttacks(EnemyDefinition boss, List<BossAttack> attacks)
        {
            if (boss.Attacks.Count > 0 && !overwriteTuning)
            {
                // Tuning stays; the looks and sounds of each attack follow this build.
                foreach (BossAttack a in boss.Attacks) Attack(a);
            }
            else Put(boss, "attacks", attacks);
            EditorUtility.SetDirty(boss);
        }

        /// <summary>An attack's look and sound by its kind: the ring, the dust, the thud.</summary>
        private static BossAttack Attack(BossAttack attack)
        {
            Put(attack, "windupSfx", Sfx(0.7f, 0.3f, 2, attack.Kind == BossAttackKind.Rain ? "Hazard_BoneFall_Warn" : "Boss_Telegraph"));
            switch (attack.Kind)
            {
                case BossAttackKind.Slam:
                    Put(attack, "landSfx", Sfx(0.9f, 0.2f, 2, "Boss_Slam"));
                    Put(attack, "landVfx", new VfxCue(null, 1f, sheet: Sheet("SlamImpact"), sheetScale: attack.Radius * 0.8f));
                    break;
                case BossAttackKind.Charge: Put(attack, "landSfx", Sfx(0.8f, 0.3f, 1, "Boss_Charge")); break;
                case BossAttackKind.Summon: Put(attack, "landSfx", Sfx(0.8f, 0.3f, 1, "Boss_Summon")); break;
                case BossAttackKind.Volley: Put(attack, "landSfx", Sfx(0.7f, 0.1f, 2, "Boss_Shot")); break;
                case BossAttackKind.Rain:
                    Put(attack, "landSfx", Sfx(0.6f, 0.06f, 4, "Hazard_BoneFall"));
                    if (attack.LandVfx == null || attack.LandVfx.IsEmpty)
                        Put(attack, "landVfx", new VfxCue(Fx("Poof"), 0.8f, minInterval: 0.03f, sheet: Sheet("Poof"), sheetScale: 0.8f));
                    break;
            }
            return attack;
        }

        // ---------------- Each stage's own monsters ----------------

        private sealed class Monster
        {
            public string File, Name, Rig, Sprite;
            public float Scale = 1f;
            public (string, object)[] Stats;
            public Action<EnemyDefinition, StageMonsters> Extra;
        }

        /// <summary>A stage's four recoloured monsters (from BuildStages) and the ones made here, by file name.</summary>
        private sealed class StageMonsters
        {
            public EnemyDefinition[] Four;
            public readonly Dictionary<string, EnemyDefinition> Made = new Dictionary<string, EnemyDefinition>();
        }

        private static HostileShot Shot(string sprite, float scale, float speed, float damage, int count = 1, float spread = 0f,
            float slowTo = 1f, float slowSeconds = 0f, string model = null, string sound = "Enemy_Shot")
        {
            VoxelModel body = model != null ? TryModel(model) : null;
            if (body == null && sprite == null) sprite = "EnemyOrb"; // the model is not made yet: a plain orb stands in
            var shot = new HostileShot(sprite != null ? Sheet(sprite) : null, body, speed, damage,
                count: count, spread: spread, spriteScale: scale, slowTo: slowTo, slowSeconds: slowSeconds);
            Put(shot, "fireSfx", Sfx(0.35f, 0.1f, 3, sound));
            return shot;
        }

        private static void BuildStageMonsters(StageRecipe recipe, RunConfig run)
        {
            var four = new EnemyDefinition[4];
            string[] files = { "Shambler", "Runner", "Brute", "Warden" };
            for (int i = 0; i < 4; i++)
                four[i] = AssetDatabase.LoadAssetAtPath<EnemyDefinition>($"{DataDir}/Enemies/{recipe.Id}/{files[i]}.asset");
            if (Array.IndexOf(four, null) >= 0) return;
            var stage = new StageMonsters { Four = four };
            foreach (EnemyDefinition e in four)
            {
                if (!e.IsBoss) Put(e, "deathSfx", Sfx(0.3f, 0.05f, 4, "Enemy_Death_1", "Enemy_Death_2", "Enemy_Death_3"));
            }
            BuildBossAttacks(four[3], four[0]);

            Monster[] roster = Roster(recipe.Suffix);
            if (roster == null) return;
            foreach (Monster m in roster)
            {
                EnemyDefinition e = Asset<EnemyDefinition>($"Enemies/{recipe.Id}/{m.File}", a => Set(a, m.Stats));
                VfxCue death = m.Rig != null && m.File.EndsWith("Boss")
                    ? new VfxCue(Fx("BossDeath"), 1f, sheet: Sheet("BossDeath"))
                    : new VfxCue(Fx("Poof"), m.Scale, minInterval: 0.04f, sheet: Sheet("Poof"), sheetScale: 0.75f * m.Scale);
                Set(e, ("displayName", m.Name), ("sprite", Sheet(m.Sprite)), ("spriteScale", m.Scale), ("rig", TryRig(m.Rig)));
                SetCue(e, "deathVfx", death);
                Put(e, "deathSfx", Sfx(0.3f, 0.05f, 4, "Enemy_Death_1", "Enemy_Death_2", "Enemy_Death_3"));
                stage.Made[m.File] = e;
            }
            // Second pass: what refers to another monster (splits, summons, boss attacks) once every monster exists.
            foreach (Monster m in roster)
            {
                EnemyDefinition e = stage.Made[m.File];
                m.Extra?.Invoke(e, stage);
                EditorUtility.SetDirty(e);
            }

            BuildEliteLooks(run.Waves);
            AddStageWaves(run.Waves, stage, roster);
            AddElitePacks(run.Waves, four);
        }

        /// <summary>
        /// Each stage's roster (GDD "Stages"): a ranged monster, a special one, a heavy one and the second boss at 9:00.
        /// Until tools/voxelart/build.py makes their rigs, a recoloured sprite of the stage stands in.
        /// </summary>
        private static Monster[] Roster(string suffix)
        {
            switch (suffix)
            {
                case "Drowned": return new[]
                {
                    new Monster { File = "LanternWisp", Name = "Lantern Wisp", Rig = "LanternWisp", Sprite = "Bat_Drowned",
                        Stats = Stats(10f, 2.6f, 4f, 0.4f, 2, ("behaviour", EnemyBehaviour.Ranged), ("preferredRange", 7f), ("fireInterval", 2.8f)),
                        Extra = (e, s) => Put(e, "shot", Shot("EnemyOrb", 0.45f, 6f, 6f)) }, // shot damage 8 to 6 in 0.1 (sheet Changelog)
                    new Monster { File = "BogSpawn", Name = "Bog Spawn", Rig = "BogCrawler", Sprite = "Slime_Drowned", Scale = 0.6f,
                        Stats = Stats(6f, 3.2f, 3f, 0.3f, 1) },
                    new Monster { File = "BogCrawler", Name = "Bog Crawler", Rig = "BogCrawler", Sprite = "Slime_Drowned", Scale = 1.2f,
                        Stats = Stats(30f, 2f, 8f, 0.55f, 3, ("splitCount", 3)),
                        Extra = (e, s) => { Set(e, ("splitInto", s.Made["BogSpawn"])); Put(s.Made["BogSpawn"], "deathSfx", Sfx(0.3f, 0.06f, 3, "Enemy_Split")); } },
                    new Monster { File = "DrownedMonk", Name = "Drowned Monk", Rig = "DrownedMonk", Sprite = "Eyeball_Drowned", Scale = 2f,
                        Stats = Stats(140f, 1.5f, 16f, 0.75f, 8) },
                    new Monster { File = "BellMatronBoss", Name = "The Bell Matron", Rig = "BellMatron", Sprite = "FlameSkull_Drowned", Scale = 3.2f,
                        Stats = Stats(4000f, 1.7f, 32f, 1.5f, 100, ("isBoss", true)),
                        Extra = (e, s) =>
                        {
                            SetAttacks(e, new List<BossAttack>
                            {
                                Attack(Volley(new BossAttack(BossAttackKind.Volley, 3.5f, 0.8f), Shot("EnemyToll", 0.7f, 6.5f, 14f, 12, 360f, sound: "Boss_Shot"))),
                                Attack(new BossAttack(BossAttackKind.Summon, 7f, 0.8f, radius: 3f, count: 4, summon: s.Made["LanternWisp"])),
                                Attack(new BossAttack(BossAttackKind.Slam, 4f, 1.2f, radius: 3.5f, damage: 30f)),
                            });
                            BossSounds(e);
                        } },
                };
                case "Ossuary": return new[]
                {
                    new Monster { File = "BoneArcher", Name = "Bone Archer", Rig = "BoneArcher", Sprite = "Bat_Ossuary",
                        Stats = Stats(12f, 2.4f, 4f, 0.4f, 2, ("behaviour", EnemyBehaviour.Ranged), ("preferredRange", 8f), ("fireInterval", 2.4f)),
                        Extra = (e, s) => Put(e, "shot", Shot(null, 1f, 9f, 7f, model: "BoneArrow")) }, // 9 to 7 in 0.1
                    new Monster { File = "ShieldGhoul", Name = "Shield Ghoul", Rig = "ShieldGhoul", Sprite = "Slime_Ossuary", Scale = 1.3f,
                        Stats = Stats(45f, 1.9f, 10f, 0.55f, 4, ("shieldArc", 120f), ("shieldFactor", 0.3f)) },
                    new Monster { File = "CarrionCrow", Name = "Carrion Crow", Rig = "CarrionCrow", Sprite = "Bat_Ossuary", Scale = 0.8f,
                        Stats = Stats(5f, 5.2f, 3f, 0.3f, 1) },
                    new Monster { File = "OssuaryKingBoss", Name = "The Ossuary King", Rig = "OssuaryKing", Sprite = "FlameSkull_Ossuary", Scale = 3.2f,
                        Stats = Stats(4500f, 1.8f, 34f, 1.5f, 110, ("isBoss", true)),
                        Extra = (e, s) =>
                        {
                            var rain = new BossAttack(BossAttackKind.Rain, 4.5f, 1.2f, radius: 1.3f, damage: 18f, count: 8, range: 6f,
                                fallModel: TryModel("FallingBone"));
                            SetAttacks(e, new List<BossAttack>
                            {
                                Attack(rain),
                                Attack(new BossAttack(BossAttackKind.Summon, 7f, 0.8f, radius: 3f, count: 4, summon: s.Made["ShieldGhoul"])),
                                Attack(new BossAttack(BossAttackKind.Charge, 4f, 0.9f, speedMultiplier: 4f, duration: 1f, range: 10f)),
                            });
                            BossSounds(e);
                        } },
                };
                case "Ashen": return new[]
                {
                    new Monster { File = "CinderImp", Name = "Cinder Imp", Rig = "CinderImp", Sprite = "Bat_Ashen",
                        Stats = Stats(9f, 3f, 6f, 0.35f, 2, ("behaviour", EnemyBehaviour.Lunger), ("lungeRange", 4.5f), ("lungeSpeed", 12f)) },
                    new Monster { File = "AshWraith", Name = "Ash Wraith", Rig = "AshWraith", Sprite = "Eyeball_Ashen",
                        Stats = Stats(14f, 2.4f, 5f, 0.45f, 2, ("behaviour", EnemyBehaviour.Ranged), ("preferredRange", 7.5f), ("fireInterval", 2.6f)),
                        Extra = (e, s) => Put(e, "shot", Shot("EnemyFire", 0.5f, 7f, 8f)) }, // 10 to 8 in 0.1
                    new Monster { File = "PyreGolem", Name = "Pyre Golem", Rig = "PyreGolem", Sprite = "Eyeball_Ashen", Scale = 2f,
                        Stats = Stats(110f, 1.4f, 14f, 0.8f, 7, ("deathBlastRadius", 2.2f), ("deathBlastDamage", 20f), ("deathBlastDelay", 0.8f)),
                        Extra = (e, s) => SetCue(e, "deathBlastVfx", new VfxCue(Fx("FireBlast"), 2f, minInterval: 0.05f, sheet: Sheet("FireBlast"), sheetScale: 1.6f)) },
                    new Monster { File = "BurningAbbotBoss", Name = "The Burning Abbot", Rig = "BurningAbbot", Sprite = "FlameSkull_Ashen", Scale = 3.2f,
                        Stats = Stats(4500f, 1.7f, 34f, 1.5f, 110, ("isBoss", true)),
                        Extra = (e, s) =>
                        {
                            var rain = new BossAttack(BossAttackKind.Rain, 5f, 1.1f, radius: 1.5f, damage: 20f, count: 6, range: 6f);
                            Put(rain, "landVfx", new VfxCue(Fx("FireBlast"), 1.5f, minInterval: 0.03f, sheet: Sheet("FireBlast"), sheetScale: 1.2f));
                            SetAttacks(e, new List<BossAttack>
                            {
                                Attack(Volley(new BossAttack(BossAttackKind.Volley, 3.5f, 0.8f), Shot("EnemyFire", 0.6f, 8f, 14f, 7, 70f, sound: "Boss_Shot"))),
                                Attack(rain),
                                Attack(new BossAttack(BossAttackKind.Slam, 4f, 1.1f, radius: 3.5f, damage: 30f)),
                            });
                            BossSounds(e);
                        } },
                };
                case "Frost": return new[]
                {
                    new Monster { File = "BarrowWolf", Name = "Barrow Wolf", Rig = "BarrowWolf", Sprite = "Bat_Frost", Scale = 1.1f,
                        Stats = Stats(14f, 3.6f, 7f, 0.45f, 2, ("behaviour", EnemyBehaviour.Lunger), ("lungeRange", 5f), ("lungeSpeed", 14f)) },
                    new Monster { File = "FrostWraith", Name = "Frost Wraith", Rig = "FrostWraith", Sprite = "Eyeball_Frost",
                        Stats = Stats(14f, 2.3f, 5f, 0.45f, 2, ("behaviour", EnemyBehaviour.Ranged), ("preferredRange", 7.5f), ("fireInterval", 2.8f)),
                        Extra = (e, s) => Put(e, "shot", Shot("EnemyIce", 0.5f, 8f, 6f, slowTo: 0.6f, slowSeconds: 1.5f)) }, // 7 to 6 in 0.1
                    new Monster { File = "BarrowGuard", Name = "Barrow Guard", Rig = "BarrowGuard", Sprite = "Slime_Frost", Scale = 1.4f,
                        Stats = Stats(60f, 1.7f, 12f, 0.6f, 5, ("shieldArc", 140f), ("shieldFactor", 0.3f)) },
                    new Monster { File = "BarrowWightBoss", Name = "The Barrow Wight", Rig = "BarrowWight", Sprite = "FlameSkull_Frost", Scale = 3.2f,
                        Stats = Stats(4800f, 1.8f, 34f, 1.5f, 120, ("isBoss", true)),
                        Extra = (e, s) =>
                        {
                            SetAttacks(e, new List<BossAttack>
                            {
                                Attack(new BossAttack(BossAttackKind.Charge, 3.5f, 0.9f, speedMultiplier: 4f, duration: 1f, range: 10f)),
                                Attack(Volley(new BossAttack(BossAttackKind.Volley, 3.5f, 0.8f),
                                    Shot("EnemyIce", 0.6f, 7f, 12f, 16, 360f, slowTo: 0.6f, slowSeconds: 1.5f, sound: "Boss_Shot"))),
                                Attack(new BossAttack(BossAttackKind.Summon, 7f, 0.8f, radius: 3f, count: 5, summon: s.Made["BarrowWolf"])),
                            });
                            BossSounds(e);
                        } },
                };
                default: return null;
            }
        }

        private static (string, object)[] Stats(float health, float speed, float damage, float radius, int xp, params (string, object)[] more)
        {
            var list = new List<(string, object)>
            {
                ("maxHealth", health), ("moveSpeed", speed), ("contactDamage", damage), ("radius", radius), ("xpDrop", xp),
            };
            list.AddRange(more);
            return list.ToArray();
        }

        private static BossAttack Volley(BossAttack attack, HostileShot shot)
        {
            Put(attack, "shot", shot);
            return attack;
        }

        /// <summary>
        /// Adds the stage's own monsters to its waves (if not there yet): the special one from 1:30, the ranged one from
        /// 2:30, the heavy one from 4:00; and its own boss at 9:00 in place of the second recoloured skull.
        /// </summary>
        private static void AddStageWaves(WaveConfig waves, StageMonsters stage, Monster[] roster)
        {
            var list = new List<SpawnWave>(waves.Waves);
            var present = new HashSet<EnemyDefinition>();
            foreach (SpawnWave w in list) present.Add(w.Enemy);

            (float start, float rateStart, float rateEnd)[] timing = { (150f, 0.1f, 0.8f), (90f, 0.15f, 1.2f), (240f, 0.05f, 0.5f) };
            int slot = 0;
            foreach (Monster m in roster)
            {
                EnemyDefinition e = stage.Made[m.File];
                if (e.IsBoss)
                {
                    if (present.Contains(e)) continue;
                    for (int i = 0; i < list.Count; i++)
                    {
                        SpawnWave w = list[i];
                        if (w.Enemy == stage.Four[3] && w.StartTime >= SecondBossTime - 1f)
                            list[i] = new SpawnWave(e, w.StartTime, w.EndTime, 0f, 0f, 1);
                    }
                    continue;
                }
                bool child = false;
                foreach (Monster other in roster)
                {
                    if (other.Stats != null && stage.Made[other.File].SplitInto == e) child = true;
                }
                if (child || present.Contains(e)) continue;
                (float start, float a, float b) t = timing[Mathf.Min(slot++, timing.Length - 1)];
                list.Add(new SpawnWave(e, t.start, 600f, t.a, t.b));
            }
            SetWaves(waves, list);
            EditorUtility.SetDirty(waves);
        }

        // ---------------- The Ossuary's falling bones ----------------

        private static void BuildFallingBones()
        {
            var terrain = AssetDatabase.LoadAssetAtPath<TerrainConfig>(DataDir + "/Stages/OssuaryHills/TerrainConfig.asset");
            if (terrain == null) return;
            if (!terrain.FallingHazard || overwriteTuning) Set(terrain, ("fallingHazard", true), ("fallingHazardStart", 45f));
            BossAttack fall = terrain.BoneFall;
            Put(fall, "fallModel", TryModel("FallingBone"));
            Attack(fall);
            EditorUtility.SetDirty(terrain);
        }

        // ---------------- Helpers ----------------

        private static AudioClip Clip(string name)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{SfxDir}/{name}.wav");
            if (clip == null) Debug.LogWarning($"[Hordebreak] No sound '{name}'. Run: python tools/audio/build_sfx.py");
            return clip;
        }

        private static SfxCue Sfx(float volume, float minInterval, int voices, params string[] names)
        {
            var clips = new List<AudioClip>();
            foreach (string n in names)
            {
                AudioClip c = Clip(n);
                if (c != null) clips.Add(c);
            }
            return new SfxCue(clips.ToArray(), volume, 0.94f, 1.06f, minInterval, voices);
        }

        private static Texture2D Icon(string name)
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>($"{IconDir}/Icon_{name}.png");
            if (icon == null) Debug.LogWarning($"[Hordebreak] No icon 'Icon_{name}'. Run: node tools/pixelart/build.mjs");
            return icon;
        }

        /// <summary>A voxel model by name, or null with a warning until tools/voxelart/build.py has made it.</summary>
        private static VoxelModel TryModel(string name)
        {
            if (models.TryGetValue(name, out VoxelModel model)) return model;
            Debug.LogWarning($"[Hordebreak] No voxel model '{name}' yet. Run: python tools/voxelart/build.py");
            return null;
        }

        /// <summary>A rig by name, or null quietly (the sprite stands in) until tools/voxelart/build.py has made it.</summary>
        private static VoxelRig TryRig(string name) => name != null && rigs.TryGetValue(name, out VoxelRig rig) ? rig : null;

        /// <summary>Copies serialized fields from one asset of a type to another of the same type.</summary>
        private static void CopyFields(Object from, Object to, IEnumerable<string> fields)
        {
            var src = new SerializedObject(from);
            var dst = new SerializedObject(to);
            foreach (string f in fields)
            {
                SerializedProperty p = src.FindProperty(f);
                if (p == null) throw new InvalidOperationException($"{from.GetType().Name} has no serialized field '{f}'.");
                dst.CopyFromSerializedProperty(p);
            }
            dst.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(to);
        }

        /// <summary>
        /// Sets a private field on a data object by reflection: for nested data (boss attacks, sound cues, shots) that the
        /// serialized-property path is clumsy for. Mark the owning asset dirty afterwards.
        /// </summary>
        private static void Put(object target, string field, object value)
        {
            for (Type t = target.GetType(); t != null; t = t.BaseType)
            {
                FieldInfo f = t.GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
                if (f == null) continue;
                f.SetValue(target, value);
                if (target is Object asset) EditorUtility.SetDirty(asset);
                return;
            }
            throw new InvalidOperationException($"{target.GetType().Name} has no field '{field}'.");
        }
    }
}
