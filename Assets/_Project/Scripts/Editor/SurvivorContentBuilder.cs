using System;
using System.Collections.Generic;
using System.IO;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using Hordebreak.Gameplay;
using Hordebreak.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Hordebreak.EditorTools
{
    /// <summary>
    /// Builds the survivor-like content and wires Game.unity: imports the pixel art sheets (see
    /// <see cref="SpriteSheetLibrary"/>), makes the tuning assets (player, enemies, weapons, upgrades, waves, XP curve,
    /// effects, map, run), and sets up the player, the ground, the camera, the HUD and every service. Safe to run
    /// again: it updates what exists and adds what is missing. Tuning numbers that already exist keep their values
    /// unless you pick "Reset Tuning"; looks (sprites, voxel models, effects, the map's decor) are always refreshed.
    /// Hand-placed landmarks under Environment/Landmarks keep their place and name; their looks follow the 3D map (see
    /// <see cref="ConvertLandmarks"/>). The voxel props come from tools/voxelart/build.py (see <see cref="VoxelModelLibrary"/>).
    /// Menu: Tools > Hordebreak. Headless: <c>-executeMethod Hordebreak.EditorTools.SurvivorContentBuilder.BuildBatch</c>.
    /// </summary>
    public static partial class SurvivorContentBuilder
    {
        private const string Root = "Assets/_Project";
        private const string DataDir = Root + "/ScriptableObjects";
        private const string ScenePath = Root + "/Scenes/Game.unity";
        private const string HudUxmlPath = Root + "/UI/Hud.uxml";
        private const string PanelSettingsPath = Root + "/UI/PanelSettings.asset";
        private const string GroundMeshPath = Root + "/Art/Pixel/Map/GroundMesh.asset";

        /// <summary>The night sky behind the edge of the world, and the fog that fades into it.</summary>
        private static readonly Color BackgroundColor = new Color(0.035f, 0.05f, 0.055f);
        private static readonly Color FogColor = new Color(0.05f, 0.075f, 0.09f);
        /// <summary>The shared camera (lobby and every stage), under the data folder.</summary>
        private const string CameraConfigPath = "Run/CameraConfig";

        /// <summary>The moon: cold, from high behind the camera's left, so shadows fall away up the screen and fronts are lit.</summary>
        private static readonly Vector3 MoonAngles = new Vector3(55f, 35f, 0f);
        private static readonly Color MoonColor = new Color(0.72f, 0.82f, 1f);
        private const float MoonIntensity = 1.1f;
        // The Seeker Skulls (0.1, were Homing Missiles): applied on every build, so existing assets take the new name.
        private const string SeekerName = "Seeker Skulls";
        private const string SeekerText = "Burning skulls that hunt down the nearest enemy.";
        private const string SeekerUnlockText = "New weapon: burning skulls that hunt the nearest enemy.";

        private static bool overwriteTuning;
        private static Dictionary<string, SpriteSheet> sheets;
        private static Dictionary<string, VoxelModel> models;
        private static Dictionary<string, VoxelRig> rigs;

        [MenuItem("Tools/Hordebreak/Build Survivor Content")]
        public static void Build() => BuildAll(false);

        [MenuItem("Tools/Hordebreak/Build Survivor Content (Reset Tuning)")]
        private static void BuildResetTuning()
        {
            if (EditorUtility.DisplayDialog("Reset tuning?", "Overwrite every Hordebreak tuning asset with the starter values?", "Reset", "Cancel"))
                BuildAll(true);
        }

        /// <summary>Entry point for -executeMethod. Exits with code 1 on failure.</summary>
        public static void BuildBatch()
        {
            try
            {
                BuildAll(false);
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        private static void BuildAll(bool resetTuning)
        {
            overwriteTuning = resetTuning;
            foreach (string sub in new[] { "Run", "Enemies", "Weapons", "Upgrades", EffectsDir }) EnsureFolder(DataDir + "/" + sub);
            sheets = SpriteSheetLibrary.ImportAll();
            models = VoxelModelLibrary.ImportAll();
            rigs = VoxelRigLibrary.ImportAll(models);
            BuildEffects();
            BuildPostFx();

            // ---- Enemies ----
            EnemyDefinition shambler = Asset<EnemyDefinition>("Enemies/Shambler", a => Set(a,
                ("displayName", "Shambler"), ("maxHealth", 12f), ("moveSpeed", 2.2f), ("contactDamage", 6f),
                ("radius", 0.45f), ("xpDrop", 1)));
            EnemyDefinition runner = Asset<EnemyDefinition>("Enemies/Runner", a => Set(a,
                ("displayName", "Runner"), ("maxHealth", 7f), ("moveSpeed", 4.2f), ("contactDamage", 4f),
                ("radius", 0.35f), ("xpDrop", 1)));
            EnemyDefinition brute = Asset<EnemyDefinition>("Enemies/Brute", a => Set(a,
                ("displayName", "Brute"), ("maxHealth", 80f), ("moveSpeed", 1.6f), ("contactDamage", 15f),
                ("radius", 0.8f), ("xpDrop", 6)));
            EnemyDefinition warden = Asset<EnemyDefinition>("Enemies/Warden", a => Set(a,
                ("displayName", "Warden"), ("maxHealth", 1500f), ("moveSpeed", 1.9f), ("contactDamage", 30f),
                ("radius", 1.4f), ("xpDrop", 60)));

            // Looks: a slime shambles, a bat runs, an eyeball brutes, a green-flame skull is the warden.
            // Deaths: pixelfx's poof (and the boss's dark explosion and portal) with voxel bits flying out.
            // Small monsters die in crowds: their poof is drawn smaller so a mass of kills doesn't blanket the screen.
            var poof = new VfxCue(Fx("Poof"), minInterval: 0.04f, sheet: Sheet("Poof"), sheetScale: 0.75f);
            EnemyLook(shambler, "Slime", 1f, false, poof, null);
            EnemyLook(runner, "Bat", 1f, false, poof, null);
            EnemyLook(brute, "Eyeball", 2f, false, new VfxCue(Fx("Poof"), 2f, sheet: Sheet("Poof"), sheetScale: 1.5f), null);
            EnemyLook(warden, "FlameSkull", 3f, true, new VfxCue(Fx("BossDeath"), 1f, sheet: Sheet("BossDeath")),
                new VfxCue(Fx("BossPortal"), 1f, sheet: Sheet("BossPortal")));

            // ---- Weapons ----
            WeaponDefinition bolt = Asset<WeaponDefinition>("Weapons/ArcBolt", a => Set(a,
                ("displayName", "Arc Bolt"), ("description", "Fires at the nearest enemy."),
                ("pattern", WeaponPattern.AimedAtNearest), ("damage", 10f), ("cooldown", 0.8f), ("projectiles", 1),
                ("spreadDegrees", 12f), ("pierce", 0), ("targetRange", 14f), ("projectileSpeed", 18f),
                ("projectileLifetime", 1.2f), ("projectileRadius", 0.3f)));
            WeaponDefinition nova = Asset<WeaponDefinition>("Weapons/NovaRing", a => Set(a,
                ("displayName", "Nova Ring"), ("description", "Bursts in a ring around you."),
                ("pattern", WeaponPattern.Radial), ("damage", 8f), ("cooldown", 2.4f), ("projectiles", 10),
                ("spreadDegrees", 360f), ("pierce", 2), ("targetRange", 0f), ("projectileSpeed", 10f),
                ("projectileLifetime", 0.8f), ("projectileRadius", 0.4f)));
            WeaponDefinition fan = Asset<WeaponDefinition>("Weapons/ShardFan", a => Set(a,
                ("displayName", "Shard Fan"), ("description", "Sprays shards the way you are moving."),
                ("pattern", WeaponPattern.Facing), ("damage", 6f), ("cooldown", 1.1f), ("projectiles", 5),
                ("spreadDegrees", 50f), ("pierce", 1), ("targetRange", 0f), ("projectileSpeed", 16f),
                ("projectileLifetime", 0.6f), ("projectileRadius", 0.25f)));
            WeaponDefinition fireball = Asset<WeaponDefinition>("Weapons/Fireball", a => Set(a,
                ("displayName", "Fireball"), ("description", "Hurls a fireball that bursts on the first enemy it hits."),
                ("pattern", WeaponPattern.AimedAtNearest), ("damage", 14f), ("cooldown", 1.6f), ("projectiles", 1),
                ("spreadDegrees", 20f), ("pierce", 0), ("targetRange", 12f), ("projectileSpeed", 11f),
                ("projectileLifetime", 1.6f), ("projectileRadius", 0.35f), ("areaRadius", 1.6f)));
            WeaponDefinition orbs = Asset<WeaponDefinition>("Weapons/SpiritOrbs", a => Set(a,
                ("displayName", "Spirit Orbs"), ("description", "Orbs circle you and burn what they touch."),
                ("pattern", WeaponPattern.Orbit), ("damage", 7f), ("cooldown", 4.5f), ("projectiles", 3),
                ("pierce", 999), ("projectileSpeed", 8f), ("projectileLifetime", 3.5f), ("projectileRadius", 0.45f),
                ("orbitRadius", 2.2f), ("rehitInterval", 0.5f)));
            WeaponDefinition strike = Asset<WeaponDefinition>("Weapons/LightningStrike", a => Set(a,
                ("displayName", "Lightning Strike"), ("description", "Calls bolts down on enemies near you."),
                ("pattern", WeaponPattern.Strike), ("damage", 18f), ("cooldown", 2.2f), ("projectiles", 2),
                ("targetRange", 11f), ("areaRadius", 1.2f)));
            WeaponDefinition aura = Asset<WeaponDefinition>("Weapons/HolyAura", a => Set(a,
                ("displayName", "Holy Aura"), ("description", "A ring of holy light that sears everything near you."),
                ("pattern", WeaponPattern.Aura), ("damage", 4f), ("cooldown", 0.6f), ("projectiles", 1),
                ("areaRadius", 2.4f)));
            WeaponDefinition scythe = Asset<WeaponDefinition>("Weapons/ScytheReap", a => Set(a,
                ("displayName", "Scythe Reap"), ("description", "Reaps a wide arc the way you are moving."),
                ("pattern", WeaponPattern.Sweep), ("damage", 16f), ("cooldown", 1.4f), ("projectiles", 1),
                ("spreadDegrees", 140f), ("targetRange", 2.6f)));
            WeaponDefinition missiles = Asset<WeaponDefinition>("Weapons/HomingMissiles", a => Set(a,
                ("displayName", SeekerName), ("description", SeekerText),
                ("pattern", WeaponPattern.AimedAtNearest), ("damage", 8f), ("cooldown", 1.3f), ("projectiles", 2),
                ("spreadDegrees", 70f), ("pierce", 0), ("targetRange", 14f), ("projectileSpeed", 9f),
                ("projectileLifetime", 2.5f), ("projectileRadius", 0.3f), ("homingTurnDegrees", 260f)));
            // 0.1: the missiles became burning skulls (the asset keeps its file name, which saves and the run log use).
            Set(missiles, ("displayName", SeekerName), ("description", SeekerText));
            WeaponDefinition cloud = Asset<WeaponDefinition>("Weapons/PoisonCloud", a => Set(a,
                ("displayName", "Poison Cloud"), ("description", "Leaves a choking cloud on the horde."),
                ("pattern", WeaponPattern.Cloud), ("damage", 3f), ("cooldown", 3f), ("projectiles", 1),
                ("targetRange", 9f), ("areaRadius", 1.8f), ("zoneDuration", 4f), ("zoneTickInterval", 0.4f)));

            // Looks (0.0.4 hybrid): the energy is pixelfx art, standing up to the camera in the 3D world, glowing into the
            // bloom and rolled to where it flies on screen: a forked plasma bolt, a spinning golden disc, an ice lance in
            // speed rings, a roiling fireball trailing smoke, a swirling spirit orb, a rocket on a plume of flame. A few
            // voxel sparks trail each one for depth. Hits play the pixelfx hit (the flash and the light) with voxel sparks,
            // ice chunks and embers flying out in 3D; casts and fizzles stay voxel. Then pixelfx bolts from the sky, a holy
            // rune circle on the ground, a scythe's sweep and a poison cloud.
            ProjectileLook(bolt, null, sprite: "ArcBolt", height: 0.55f,
                cast: new VfxCue(Fx("CastArc"), 1f, alignToDirection: true, minInterval: 0.05f),
                impact: new VfxCue(Fx("ZapHit"), 1f, alignToDirection: true, minInterval: 0.03f, sheet: Sheet("ZapHit")),
                expire: new VfxCue(Fx("FizzleArc"), 1f, minInterval: 0.05f),
                trail: new[] { Trail("Fx_Shard_Arc", 0.045f, 0.18f, 0.55f, 0f, scatter: 0.3f, spin: 720f, height: 0.55f) });
            ProjectileLook(nova, null, sprite: "NovaDisc", height: 0.55f,
                cast: new VfxCue(Fx("ManaBurst"), 1f, followPlayer: true, sheet: Sheet("ManaBurst")),
                impact: new VfxCue(Fx("SparkGold"), 1f, alignToDirection: true, minInterval: 0.03f, sheet: Sheet("SparkGold")),
                expire: new VfxCue(Fx("FizzleGold"), 1f, minInterval: 0.02f),
                trail: new[] { Trail("Fx_Shard_Gold", 0.06f, 0.2f, 0.5f, 0f, scatter: 0.25f, spin: 360f, height: 0.55f) });
            ProjectileLook(fan, null, sprite: "IceShard", height: 0.55f,
                cast: new VfxCue(Fx("CastIce"), 1f, alignToDirection: true, minInterval: 0.05f),
                impact: new VfxCue(Fx("SparkIce"), 1f, alignToDirection: true, minInterval: 0.03f, sheet: Sheet("SparkIce")),
                expire: new VfxCue(Fx("FizzleIce"), 1f, minInterval: 0.03f),
                trail: new[] { Trail("Fx_Shard_Ice", 0.05f, 0.3f, 0.5f, 0f, scatter: 0.3f, rise: -0.6f, spin: 540f, height: 0.55f) });
            ProjectileLook(fireball, null, sprite: "Fireball", height: 0.55f,
                cast: new VfxCue(Fx("CastFire"), 1f, alignToDirection: true, minInterval: 0.05f),
                impact: new VfxCue(Fx("FireBlast"), 1f, minInterval: 0.05f, sheet: Sheet("FireBlast")),
                expire: new VfxCue(Fx("FizzleFire"), 1f, minInterval: 0.05f),
                trail: new[] { Trail("Fx_Shard_Fire", 0.04f, 0.32f, 0.6f, 0f, scatter: 0.4f, rise: 1f, spin: 540f, height: 0.55f) });
            ProjectileLook(orbs, null, sprite: "SpiritOrb", height: 0.55f,
                cast: new VfxCue(Fx("CastOrb"), 1f, followPlayer: true, minInterval: 0.2f),
                impact: new VfxCue(Fx("OrbHit"), 1f, alignToDirection: true, minInterval: 0.05f, sheet: Sheet("OrbHit")),
                expire: new VfxCue(Fx("FizzleTeal"), 1f, minInterval: 0.03f),
                trail: new[] { Trail("Fx_Shard_Teal", 0.06f, 0.35f, 0.5f, 0f, scatter: 0.25f, rise: 0.6f, spin: 360f, height: 0.55f) });
            ProjectileLook(strike, null, impact: new VfxCue(Fx("LightningStrike"), 1f, sheet: Sheet("LightningStrike")));
            ZoneLook(aura, "HolyAura");
            ProjectileLook(scythe, null,
                cast: new VfxCue(Fx("ScytheReap"), 1f, followPlayer: true, alignToDirection: true, sheet: Sheet("ScytheReap")));
            ProjectileLook(missiles, "Proj_SeekerSkull", sprite: "SkullFire", height: 0.55f, // a voxel skull, its ghostfire a sprite
                cast: new VfxCue(Fx("CastSkull"), 1f, minInterval: 0.1f),
                impact: new VfxCue(Fx("SkullHit"), 1f, alignToDirection: true, minInterval: 0.03f, sheet: Sheet("SkullHit")),
                expire: new VfxCue(Fx("FizzleViolet"), 1f, minInterval: 0.03f),
                trail: new[] { Trail("Fx_Shard_Violet", 0.06f, 0.3f, 0.5f, 0f, scatter: 0.2f, rise: 0.8f, spin: 360f, height: 0.55f) });
            ZoneLook(cloud, "PoisonCloud");

            // ---- Upgrades ----
            var upgrades = new List<Object>
            {
                Upgrade("Vitality", "Vitality", "+20 max health.", UpgradeKind.MaxHealth, 20f, 5, 1f),
                Upgrade("Mend", "Mend", "Heal 40 health.", UpgradeKind.Heal, 40f, 99, 0.4f),
                Upgrade("Swiftness", "Swiftness", "+10% move speed.", UpgradeKind.MoveSpeed, 10f, 5, 1f),
                Upgrade("Magnet", "Magnet", "+30% pickup radius.", UpgradeKind.PickupRadius, 30f, 4, 0.8f),
                Upgrade("Power", "Power", "+15% damage.", UpgradeKind.Damage, 15f, 8, 1.2f),
                Upgrade("Haste", "Haste", "Weapons fire 8% faster.", UpgradeKind.Cooldown, 8f, 6, 1.2f),
                Upgrade("Multishot", "Multishot", "+1 projectile for every weapon.", UpgradeKind.ExtraProjectile, 1f, 4, 0.7f),
                Upgrade("Piercing", "Piercing", "Projectiles pass through 1 more enemy.", UpgradeKind.Pierce, 1f, 3, 0.7f),
                Upgrade("Velocity", "Velocity", "+15% projectile speed.", UpgradeKind.ProjectileSpeed, 15f, 4, 0.6f),
                Upgrade("Wisdom", "Wisdom", "+10% XP from gems.", UpgradeKind.XpGain, 10f, 5, 0.6f),
                Upgrade("Regeneration", "Regeneration", "Regenerate 0.5 health per second.", UpgradeKind.Regeneration, 0.5f, 4, 0.6f),
                Upgrade("Breadth", "Breadth", "+10% area for area weapons.", UpgradeKind.Area, 10f, 5, 1f), // 0.0.9
                Upgrade("Unlock_NovaRing", "Nova Ring", "New weapon: a burst of bolts all around you.", UpgradeKind.NewWeapon, 0f, 1, 1.5f, nova),
                Upgrade("Unlock_ShardFan", "Shard Fan", "New weapon: shards fanned where you move.", UpgradeKind.NewWeapon, 0f, 1, 1.5f, fan),
            };
            var newWeaponUnlocks = new List<Object>
            {
                Upgrade("Unlock_Fireball", "Fireball", "New weapon: fireballs that burst on impact.", UpgradeKind.NewWeapon, 0f, 1, 1.2f, fireball),
                Upgrade("Unlock_SpiritOrbs", "Spirit Orbs", "New weapon: orbs that circle you.", UpgradeKind.NewWeapon, 0f, 1, 1.2f, orbs),
                Upgrade("Unlock_LightningStrike", "Lightning Strike", "New weapon: bolts from the sky on nearby enemies.", UpgradeKind.NewWeapon, 0f, 1, 1.2f, strike),
                Upgrade("Unlock_HolyAura", "Holy Aura", "New weapon: a ring of light that sears what is near.", UpgradeKind.NewWeapon, 0f, 1, 1.2f, aura),
                Upgrade("Unlock_ScytheReap", "Scythe Reap", "New weapon: a wide reaping arc where you move.", UpgradeKind.NewWeapon, 0f, 1, 1.2f, scythe),
                Upgrade("Unlock_HomingMissiles", SeekerName, SeekerUnlockText, UpgradeKind.NewWeapon, 0f, 1, 1.2f, missiles),
                Upgrade("Unlock_PoisonCloud", "Poison Cloud", "New weapon: choking clouds on the horde.", UpgradeKind.NewWeapon, 0f, 1, 1.2f, cloud),
            };
            upgrades.AddRange(newWeaponUnlocks);
            foreach (Object o in newWeaponUnlocks) // 0.1: the missiles' card, on an asset made before the rename
                if (o is UpgradeDefinition unlock && unlock.name == "Unlock_HomingMissiles") Set(unlock, ("title", SeekerName), ("description", SeekerUnlockText));

            // ---- Run tuning ----
            PlayerConfig player = Asset<PlayerConfig>("Run/PlayerConfig", a => Set(a,
                ("maxHealth", 100f), ("moveSpeed", 5.5f), ("pickupRadius", 2.5f), ("regeneration", 0f),
                ("invulnerabilitySeconds", 0.4f), ("radius", 0.5f)));
            Set(player, ("idleSprite", Sheet("HeroIdle")), ("runSprite", Sheet("HeroRun")), ("rig", Rig("Hero")), ("heroRing", Sheet("HeroRing")));

            ProgressionConfig progression = Asset<ProgressionConfig>("Run/ProgressionConfig", a => Set(a,
                ("baseXp", 5), ("linearGrowth", 6), ("exponentialGrowth", 1.03f), ("choicesPerLevel", 3)));
            PickupConfig pickups = Asset<PickupConfig>("Run/PickupConfig", a => Set(a,
                ("maxGems", 400), ("magnetSpeed", 14f), ("collectRadius", 0.6f), ("bigGemValue", 5)));
            Set(pickups, ("model", Model("XpGem")), ("glow", Sheet("GemGlow")), ("glowRate", 0.7f)); // the light pool (0.1 readability)

            WaveConfig waves = Asset<WaveConfig>("Run/WaveConfig", a =>
            {
                // Spawn past the isometric camera's furthest visible corner (CameraRig.VisibleGroundRadius: 20.1 units at 16:9).
                Set(a, ("maxAliveEnemies", 600), ("spawnDistanceMin", 25f), ("spawnDistanceMax", 29f),
                    ("despawnDistance", 45f), ("separation", 4f), ("gridCellSize", 2f));
                SetWaves(a, new[]
                {
                    new SpawnWave(shambler, 0f, 600f, 0.8f, 5f, 3),
                    new SpawnWave(runner, 45f, 600f, 0.3f, 3.5f),
                    new SpawnWave(brute, 120f, 600f, 0.05f, 0.7f),
                    new SpawnWave(runner, 240f, 250f, 0f, 0f, 30),
                    new SpawnWave(warden, 300f, 0f, 0f, 0f, 1),
                    new SpawnWave(warden, 540f, 0f, 0f, 0f, 2),
                });
            });

            VfxConfig vfx = Asset<VfxConfig>("Run/VfxConfig", a => Set(a, ("maxEffects", 256), ("hurtShake", 3f), ("bossShake", 6f)));
            SetCue(vfx, "levelUp", new VfxCue(Fx("LevelUp"), 1f, followPlayer: true, unscaledTime: true, sheet: Sheet("LevelUp")));
            // No sheet: pixelfx's hit flash draws its own stand-in figure, a 2D man over the voxel hero (0.1). The hero's
            // rig flashes white then red instead (PlayerService), and the voxel shards fly off it.
            SetCue(vfx, "playerHurt", new VfxCue(Fx("HurtFlash"), 1f, followPlayer: true));
            SetCue(vfx, "gemCollected", new VfxCue(Fx("CollectBurst"), 1f, followPlayer: true, minInterval: 0.12f,
                sheet: Sheet("CollectBurst")));

            MapConfig map = Asset<MapConfig>("Run/MapConfig", a => Set(a, ("seed", 7), ("spawnClearing", 5f), ("landmarkClearance", 2.5f)));
            // 0.0.3: the decor is the 3D map's look (voxel props and which sprites stand), so it is refreshed on every build.
            SetDecor(map, StarterDecor());

            RunConfig run = Asset<RunConfig>("Run/RunConfig", a =>
            {
                Set(a, ("runDuration", 600f), ("arenaHalfSize", 150f), ("randomSeed", 0), ("maxProjectiles", 500),
                    ("player", player), ("waves", waves), ("progression", progression), ("pickups", pickups),
                    ("startingWeapon", bolt));
                SetObjectList(a, "upgrades", upgrades);
            });
            // Unlocks added in 0.0.3 join an existing RunConfig's pool; the rest of the pool is left as tuned.
            AddMissing(run, "upgrades", newWeaponUnlocks);
            // References added in 0.0.2: set on every build, so an existing RunConfig picks them up.
            Set(run, ("vfx", vfx), ("map", map), ("shadow", Sheet("Shadow")));

            // One camera for every scene, taken from the lobby's: isometric framing, and fog that starts just past the
            // player so the hero always stands in clear air. Tuning: kept on rebuilds unless Reset Tuning is chosen.
            Asset<CameraConfig>(CameraConfigPath, a => Set(a,
                ("pitch", CameraRig.DefaultPitch), ("yaw", CameraRig.DefaultYaw), ("visibleHeight", CameraRig.DefaultViewHeight),
                ("distance", CameraRig.DefaultDistance), ("drawDistance", 45f), ("sharpness", 8f), ("fogStart", 30f), ("fogEnd", 60f),
                ("focusHeight", 0.8f), ("seeThroughRadius", 1.6f), ("shakeSeconds", 0.25f)));

            // ---- 0.0.4: the lobby and the stages (SurvivorContentBuilder.Stages.cs) ----
            List<SceneSpec> scenes = BuildStages(run, new[] { shambler, runner, brute, warden });

            // ---- 0.0.3/0.0.4: levels, evolutions, chests, elites, bosses, stage monsters, audio (SurvivorContentBuilder.Build.cs) ----
            foreach (EnemyDefinition small in new[] { shambler, runner, brute })
                Put(small, "deathSfx", Sfx(0.3f, 0.05f, 4, "Enemy_Death_1", "Enemy_Death_2", "Enemy_Death_3"));
            BuildStructure(run, new[] { bolt, nova, fan, fireball, orbs, strike, aura, scythe, missiles, cloud },
                new[] { shambler, runner, brute, warden });
            BuildFallingBones();
            BuildMeta(bolt, scythe, aura, fireball); // 0.0.5 and 0.0.9: the shop and the heroes (SurvivorContentBuilder.Meta.cs)
            UiFontBuilder.Build();
            AssetDatabase.SaveAssets();
            RememberLooks();
            string catalogPath = DataDir + "/" + CatalogPath + ".asset";
            foreach (SceneSpec spec in scenes) WireScene(spec, catalogPath);
            SetBuildScenes(scenes);
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(LobbyScenePath, OpenSceneMode.Single);
            GameSceneAutoOpen.Apply(); // Play now starts in the lobby
            Debug.Log($"[Hordebreak] Content built and {scenes.Count} scenes wired (the lobby and every stage). Press Play.");
        }

        // ---------------- Looks ----------------

        private static SpriteSheet Sheet(string name)
        {
            if (sheets.TryGetValue(name, out SpriteSheet sheet)) return sheet;
            throw new InvalidOperationException($"[Hordebreak] No sprite sheet '{name}'. Run: node tools/pixelart/build.mjs");
        }

        /// <summary>A voxel rig by name, or null (with a warning) until tools/voxelart/build.py has made it: the sprite stands in.</summary>
        private static VoxelRig Rig(string name)
        {
            if (rigs.TryGetValue(name, out VoxelRig rig)) return rig;
            Debug.LogWarning($"[Hordebreak] No voxel rig '{name}' yet, so its sprite is drawn. Run: python tools/voxelart/build.py");
            return null;
        }

        private static VoxelModel Model(string name)
        {
            if (models.TryGetValue(name, out VoxelModel model)) return model;
            throw new InvalidOperationException($"[Hordebreak] No voxel model '{name}'. Run: python tools/voxelart/build.py");
        }

        private static void EnemyLook(EnemyDefinition enemy, string sprite, float scale, bool boss, VfxCue death, VfxCue spawn)
        {
            Set(enemy, ("sprite", Sheet(sprite)), ("spriteScale", scale), ("isBoss", boss), ("rig", Rig(sprite)));
            SetCue(enemy, "deathVfx", death);
            SetCue(enemy, "spawnVfx", spawn);
        }

        /// <summary>
        /// Everything a projectile weapon looks like: its energy (a pixelfx sheet, rolled on screen to the flight
        /// direction) and its solid body (a voxel model with extra frames), flight height, spin, roll and swell, its
        /// trail layers, and its cast, impact and fizzle cues. Either look may be null. Unset parts are cleared, so a
        /// rebuild matches this call.
        /// </summary>
        private static void ProjectileLook(WeaponDefinition weapon, string model, string sprite = null, float spriteScale = 1f,
            float height = 0.45f, float spin = 0f, float roll = 0f, string[] frames = null, float frameRate = 12f, float pulse = 0f,
            float pulseRate = 6f, VfxCue cast = null, VfxCue impact = null, VfxCue expire = null,
            (string model, TrailMotion motion)[] trail = null)
        {
            Set(weapon, ("projectileSprite", sprite != null ? Sheet(sprite) : null), ("projectileSpriteScale", spriteScale),
                ("projectileModel", model != null ? Model(model) : null), ("projectileScale", 1f), ("projectileSpin", spin),
                ("projectileHeight", height), ("projectileRoll", roll), ("projectileFrameRate", frameRate),
                ("projectilePulse", pulse), ("projectilePulseRate", pulseRate), ("zoneModel", null), ("zoneSprite", null));
            var so = new SerializedObject(weapon);
            SerializedProperty frameList = so.FindProperty("projectileFrames");
            frames ??= new string[0];
            frameList.arraySize = frames.Length;
            for (int i = 0; i < frames.Length; i++) frameList.GetArrayElementAtIndex(i).objectReferenceValue = Model(frames[i]);
            SerializedProperty trailList = so.FindProperty("trail");
            trail ??= new (string, TrailMotion)[0];
            trailList.arraySize = trail.Length;
            for (int i = 0; i < trail.Length; i++)
            {
                SerializedProperty element = trailList.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("model").objectReferenceValue = Model(trail[i].model);
                WriteFields(element.FindPropertyRelative("motion"), trail[i].motion);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            SetCue(weapon, "castVfx", cast);
            SetCue(weapon, "impactVfx", impact);
            SetCue(weapon, "expireVfx", expire);
        }

        /// <summary>A trail layer: a piece every <paramref name="spacing"/> s of flight, lasting <paramref name="life"/> s.</summary>
        private static (string model, TrailMotion motion) Trail(string model, float spacing, float life, float startSize, float endSize,
            float scatter = 0f, float rise = 0f, float spin = 0f, float height = 0.45f) => (model, new TrailMotion
        {
            Spacing = spacing, Life = life, StartSize = startSize, EndSize = endSize, Scatter = scatter, Rise = rise, Spin = spin,
            Height = height
        });

        /// <summary>
        /// A zone weapon's looping pixelfx sheet, sized to the area, and optionally a voxel model with it (one unit across
        /// the radius) and how fast that turns and how much it swells.
        /// </summary>
        private static void ZoneLook(WeaponDefinition weapon, string sprite, string model = null, float spin = 0f, float pulse = 0f)
        {
            ProjectileLook(weapon, null);
            Set(weapon, ("zoneSprite", Sheet(sprite)), ("zoneModel", model != null ? Model(model) : null), ("zoneSpin", spin),
                ("zonePulse", pulse));
        }

        /// <summary>The graveyard forest in 3D: plots of voxel graves, groves of voxel pines, ruins, rocks and bushes, swaying
        /// grass and flowers, leaves, bones and puddles on the ground, candles, glowing mushrooms, drifting fireflies and
        /// wisps, a forest wall of trees at the edge. Counts are for the 300 x 300 arena.</summary>
        private static List<DecorGroup> StarterDecor()
        {
            DecorGroup M(string name, DecorYaw yaw, DecorRule rule, params string[] voxelModels)
            {
                var list = new List<VoxelModel>();
                foreach (string m in voxelModels) list.Add(Model(m));
                return new DecorGroup(name, new SpriteSheet[0], false, rule, list, yaw);
            }
            DecorRule Scatter(int count, float clearance = 1f) =>
                new DecorRule { Pattern = DecorPattern.Scatter, Count = count, Clearance = clearance, RandomFlip = true };
            DecorRule Clusters(int count, float radius, int min, int max, float clearance = 1.5f) =>
                new DecorRule { Pattern = DecorPattern.Clusters, Count = count, Radius = radius, MinPerGroup = min, MaxPerGroup = max, Clearance = clearance, RandomFlip = true };

            return new List<DecorGroup>
            {
                M("Grass", DecorYaw.Random, Scatter(7000, 0f), "Tuft1", "Tuft2"),
                M("Flowers", DecorYaw.Random, Clusters(500, 2.5f, 3, 7, 0f), "FlowersViolet", "FlowersPale"),
                M("Ground litter", DecorYaw.Random, Scatter(2000, 0f), "LeafLitter", "Bones", "Puddle"),
                M("Grave plots", DecorYaw.FaceCamera, new DecorRule { Pattern = DecorPattern.Plots, Count = 130, MinPerGroup = 3, MaxPerGroup = 7, Spacing = 1.6f, Clearance = 3f, RandomFlip = false },
                    "Headstone1", "Headstone2", "Headstone3", "CrossGrave1", "CrossGrave2", "BrokenSlab"),
                M("Groves", DecorYaw.Random, Clusters(150, 5f, 4, 9, 3f), "Pine1", "Pine2", "Pine1", "DeadTree1"),
                M("Lone trees", DecorYaw.Random, Scatter(380, 3f), "DeadTree1", "DeadTree2", "Pine2"),
                M("Ruins", DecorYaw.Random, Clusters(70, 3.5f, 2, 5, 4f), "Pillar", "PillarBroken", "WallRuin1", "WallRuin2", "Sarcophagus"),
                M("Rocks and bushes", DecorYaw.Random, Scatter(1400, 1.5f), "Rock1", "Rock2", "Bush1", "Bush2"),
                M("Mushrooms", DecorYaw.Random, Clusters(260, 1.5f, 2, 4, 1f), "Mushrooms"),
                M("Candles", DecorYaw.Random, Scatter(90, 3f), "Candles"),
                M("Fireflies", DecorYaw.Random, Clusters(180, 4f, 3, 6, 0f), "Firefly1", "Firefly2"),
                M("Wisps", DecorYaw.Random, Scatter(60, 6f), "Wisp"),
                M("Forest wall", DecorYaw.Random, new DecorRule { Pattern = DecorPattern.Border, Radius = 4f, MinPerGroup = 4, Spacing = 1.9f, RandomFlip = true },
                    "Pine1", "Pine2", "Pine1", "DeadTree2"),
            };
        }

        /// <summary>The ground: one quad the size of the arena plus a margin, its tile repeating at one art pixel per pixel.</summary>
        private static Mesh GroundMesh(float arenaHalfSize, string path)
        {
            SpriteSheet tile = Sheet("GroundTile"); // every stage's tile is the same size
            float size = (arenaHalfSize + 30f) * 2f;
            float pixels = size * PixelGrid.PixelsPerUnit;
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh { name = Path.GetFileNameWithoutExtension(path) };
                AssetDatabase.CreateAsset(mesh, path);
            }
            float repeat = pixels / tile.FrameWidth;
            SpriteSheetLibrary.FillQuad(mesh, pixels, pixels, new Vector2(pixels * 0.5f, pixels * 0.5f), new Vector2(repeat, repeat));
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        // ---------------- Scene ----------------

        /// <summary>
        /// Wires one scene (made if missing): the ground, the landmarks, the moon and fog of its stage, the services, the
        /// player, the camera and its UI. A stage gets every gameplay service and the HUD; the lobby gets its gates and
        /// stage card instead. Everything made earlier is loaded again by path, because opening a scene unloads it.
        /// </summary>
        private static void WireScene(SceneSpec spec, string catalogPath)
        {
            Scene scene = OpenOrCreateScene(spec.ScenePath);
            ReloadLooks();
            var run = AssetDatabase.LoadAssetAtPath<RunConfig>(spec.RunPath);
            var stage = AssetDatabase.LoadAssetAtPath<StageDefinition>(spec.StagePath);
            var catalog = AssetDatabase.LoadAssetAtPath<StageCatalog>(catalogPath);
            var groundMesh = AssetDatabase.LoadAssetAtPath<Mesh>(spec.GroundMeshPath);
            var cameraConfig = AssetDatabase.LoadAssetAtPath<CameraConfig>(DataDir + "/" + CameraConfigPath + ".asset");
            if (run == null || stage == null || catalog == null || groundMesh == null || cameraConfig == null)
                throw new InvalidOperationException("[Hordebreak] Content assets did not reload after opening " + spec.ScenePath);

            // Environment: the ground, the bare clearing at the spawn (stages that have one), and the landmarks.
            GameObject environment = FindOrCreateRoot(scene, "Environment");
            GameObject ground = FindOrCreateChild(environment.transform, "Ground");
            ground.transform.SetPositionAndRotation(new Vector3(0f, PixelGrid.GroundLayer, 0f), Quaternion.identity);
            ground.transform.localScale = Vector3.one;
            MeshVisual(ground, groundMesh, Sheet(spec.GroundSheet).Material, receiveShadows: true);
            Transform oldClearing = environment.transform.Find("Clearing");
            if (spec.ClearingSheet != null)
            {
                GameObject clearing = FindOrCreateChild(environment.transform, "Clearing");
                clearing.transform.SetPositionAndRotation(new Vector3(0f, PixelGrid.DecalLayer, 0f), Quaternion.identity);
                MeshVisual(clearing, Sheet(spec.ClearingSheet).Mesh, Sheet(spec.ClearingSheet).Material, receiveShadows: true);
            }
            else if (oldClearing != null) Object.DestroyImmediate(oldClearing.gameObject);
            GameObject landmarks = FindOrCreateChild(environment.transform, "Landmarks");
            if (landmarks.transform.childCount == 0 && spec.SeedLandmarks != null) spec.SeedLandmarks(landmarks.transform);
            ConvertLandmarks(landmarks.transform);
            List<(StageDefinition stage, Transform anchor)> gates = spec.IsLobby ? WireGates(landmarks.transform, catalog, cameraConfig.Yaw) : null;

            // Camera: the shared CameraConfig (isometric: orthographic, turned 45 degrees, 30 down), the same in every
            // scene; CameraFollow frames it again at run time.
            Vector3 start = new Vector3(spec.PlayerStart.x, 0f, spec.PlayerStart.y);
            Camera camera = Object.FindAnyObjectByType<Camera>();
            if (camera == null)
            {
                var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
                SceneManager.MoveGameObjectToScene(cameraObject, scene);
                camera = cameraObject.AddComponent<Camera>();
                cameraObject.AddComponent<AudioListener>();
            }
            CameraFollow.Frame(camera, cameraConfig);
            camera.allowMSAA = false;
            camera.depth = -1f;
            Vector2 look = CameraFollow.Lead(stage, cameraConfig); // the stage's camera lead, as at run time
            camera.transform.SetPositionAndRotation(start + new Vector3(look.x, 0f, look.y) + CameraRig.Offset(cameraConfig.Pitch, cameraConfig.Yaw, cameraConfig.Distance),
                CameraRig.Rotation(cameraConfig.Pitch, cameraConfig.Yaw));
            Set(GetOrAdd<CameraFollow>(camera.gameObject), ("config", cameraConfig));
            WirePostFx(scene, camera);
            Light moon = WireMoon(scene);
            StageService.ApplyMood(stage.Mood, cameraConfig, moon, camera); // fog, sky and moon in the editor too; again at run time
            EditorUtility.SetDirty(camera);

            // Services: every scene has a session, its stage and its decor.
            GameObject systems = FindOrCreateRoot(scene, "Systems");
            GameObject game = FindOrCreateChild(systems.transform, "Game");
            GetOrAdd<GameBootstrapper>(game);
            Set(GetOrAdd<GameSession>(game), ("config", run));
            Set(GetOrAdd<StageService>(game), ("stage", stage), ("catalog", catalog), ("moon", moon));
            Set(GetOrAdd<MapDecorService>(game), ("landmarksRoot", landmarks.transform));
            Set(GetOrAdd<TerrainService>(game), ("landmarksRoot", landmarks.transform));
            Set(GetOrAdd<SaveService>(game), ("shop", metaShop), ("heroes", heroCatalog));
            GetOrAdd<AudioService>(game);
            GetOrAdd<OptionsService>(game);
            if (spec.IsLobby)
            {
                SetGates(GetOrAdd<LobbyService>(game), gates);
            }
            else
            {
                GetOrAdd<EnemyService>(game);
                GetOrAdd<EnemySpawner>(game);
                GetOrAdd<ProjectileService>(game);
                GetOrAdd<ZoneService>(game);
                GetOrAdd<WeaponService>(game);
                GetOrAdd<PickupService>(game);
                GetOrAdd<ProgressionService>(game);
                GetOrAdd<VfxService>(game);
                GetOrAdd<TerrainFxService>(game);
                GetOrAdd<HostileShotService>(game);
                GetOrAdd<TelegraphService>(game);
                GetOrAdd<BossService>(game);
                GetOrAdd<ChestService>(game);
                GetOrAdd<BreakService>(game);
                GetOrAdd<WeatherService>(game);
                GetOrAdd<KeeperService>(game);
                GetOrAdd<LanternService>(game);
                GetOrAdd<SextonService>(game);
                GetOrAdd<RunLogService>(game);
            }

            // Player: the root moves and PlayerService draws the hero sprite; the 0.0.1 capsule model goes.
            GameObject playerRoot = FindOrCreateRoot(scene, "Player");
            playerRoot.transform.SetPositionAndRotation(start, Quaternion.identity);
            Set(GetOrAdd<PlayerService>(playerRoot), ("body", playerRoot.transform));
            foreach (string old in new[] { "Model", "Nose" })
            {
                Transform child = playerRoot.transform.Find(old);
                if (child != null) Object.DestroyImmediate(child.gameObject);
            }

            // UI: the HUD on a stage, the stage card in the lobby.
            GameObject ui = FindOrCreateRoot(scene, "UI");
            UIDocument sceneDocument;
            if (spec.IsLobby)
            {
                sceneDocument = Document(FindOrCreateChild(ui.transform, "Lobby"), LobbyUxmlPath);
                Set(GetOrAdd<LobbyView>(sceneDocument.gameObject), ("document", sceneDocument));
            }
            else
            {
                sceneDocument = Document(FindOrCreateChild(ui.transform, "Hud"), HudUxmlPath);
                Set(GetOrAdd<HudView>(sceneDocument.gameObject), ("document", sceneDocument));
            }
            // F1 in every scene, Editor and development builds only: save cheats everywhere, run cheats in a stage.
            Set(GetOrAdd<CheatPanel>(sceneDocument.gameObject), ("document", sceneDocument));

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + spec.ScenePath);
        }

        private static Scene OpenOrCreateScene(string path)
        {
            if (File.Exists(path)) return EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            EnsureFolder(Path.GetDirectoryName(path)?.Replace('\\', '/'));
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (!EditorSceneManager.SaveScene(scene, path)) throw new InvalidOperationException("Could not create " + path);
            return scene;
        }

        private static UIDocument Document(GameObject host, string uxmlPath)
        {
            UIDocument document = GetOrAdd<UIDocument>(host);
            document.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(uxmlPath);
            if (document.visualTreeAsset == null) Debug.LogError("[Hordebreak] " + uxmlPath + " did not import.");
            EditorUtility.SetDirty(document);
            return document;
        }

        private static void SetGates(LobbyService lobby, IList<(StageDefinition stage, Transform anchor)> gates)
        {
            var so = new SerializedObject(lobby);
            SerializedProperty list = so.FindProperty("gates");
            list.arraySize = gates.Count;
            for (int i = 0; i < gates.Count; i++)
            {
                SerializedProperty element = list.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("stage").objectReferenceValue = gates[i].stage;
                element.FindPropertyRelative("anchor").objectReferenceValue = gates[i].anchor;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(lobby);
        }

        /// <summary>Where each sheet and model asset lives, so they can be loaded again after a scene change.</summary>
        private static Dictionary<string, string> sheetPaths, modelPaths;

        private static void RememberLooks()
        {
            sheetPaths = new Dictionary<string, string>();
            foreach (KeyValuePair<string, SpriteSheet> pair in sheets) sheetPaths[pair.Key] = AssetDatabase.GetAssetPath(pair.Value);
            modelPaths = new Dictionary<string, string>();
            foreach (KeyValuePair<string, VoxelModel> pair in models) modelPaths[pair.Key] = AssetDatabase.GetAssetPath(pair.Value);
        }

        /// <summary>Loads every sheet and model again by path: cheap, unlike importing them all again.</summary>
        private static void ReloadLooks()
        {
            sheets = new Dictionary<string, SpriteSheet>();
            foreach (KeyValuePair<string, string> pair in sheetPaths)
            {
                var sheet = AssetDatabase.LoadAssetAtPath<SpriteSheet>(pair.Value);
                if (sheet != null) sheets[pair.Key] = sheet;
            }
            models = new Dictionary<string, VoxelModel>();
            foreach (KeyValuePair<string, string> pair in modelPaths)
            {
                var model = AssetDatabase.LoadAssetAtPath<VoxelModel>(pair.Value);
                if (model != null) models[pair.Key] = model;
            }
        }

        private static GameObject FindOrCreateRoot(Scene scene, string name)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == name) return root;
            }
            var created = new GameObject(name);
            SceneManager.MoveGameObjectToScene(created, scene);
            return created;
        }

        private static GameObject FindOrCreateChild(Transform parent, string name)
        {
            Transform found = parent.Find(name);
            if (found != null) return found.gameObject;
            var created = new GameObject(name);
            created.transform.SetParent(parent, false);
            return created;
        }

        private static T GetOrAdd<T>(GameObject host) where T : Component
        {
            T existing = host.GetComponent<T>();
            return existing != null ? existing : host.AddComponent<T>();
        }

        /// <summary>
        /// The moon: the scene's directional light, made if missing, with hard shadows. Its angle, colour and strength
        /// come from the stage's mood (<see cref="StageService.ApplyMood"/>). The voxel props take the moon's light and
        /// shadow; the sprites carry their own light and only take its shadow on the ground.
        /// </summary>
        private static Light WireMoon(Scene scene)
        {
            Light moon = null;
            foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (light.type == LightType.Directional && light.gameObject.scene == scene) moon = light;
            }
            if (moon == null)
            {
                var moonObject = new GameObject("Moon");
                SceneManager.MoveGameObjectToScene(moonObject, scene);
                moon = moonObject.AddComponent<Light>();
                moon.type = LightType.Directional;
            }
            moon.gameObject.name = "Moon";
            moon.shadows = LightShadows.Hard;
            moon.shadowStrength = 1f;
            EditorUtility.SetDirty(moon);
            return moon;
        }

        /// <summary>
        /// Brings the hand-placed landmarks into the 3D map without moving them: a landmark named after a voxel model (a
        /// headstone, a pillar, the mausoleum) becomes that model, lit and casting shadow; a standing sprite (a torch, a
        /// brazier, a candle) drops its old sort height and stands on the ground; flat ones (light pools) stay as they are.
        /// Safe to run again.
        /// </summary>
        internal static void ConvertLandmarks(Transform root)
        {
            int made3D = 0, stood = 0;
            foreach (Transform landmark in root)
            {
                Vector3 at = landmark.position;
                string baseName = landmark.name.Split(' ')[0];
                if (models.TryGetValue(baseName, out VoxelModel model))
                {
                    landmark.SetPositionAndRotation(new Vector3(at.x, 0f, at.z), Quaternion.Euler(0f, DecorLayout.YawFor(new Vector2(at.x, at.z), false, 8f), 0f));
                    landmark.localScale = Vector3.one;
                    MeshVisual(landmark.gameObject, model.Mesh, model.Material, receiveShadows: true, castShadows: model.CastsShadow);
                    made3D++;
                    continue;
                }
                var renderer = landmark.GetComponent<MeshRenderer>();
                Material material = renderer != null ? renderer.sharedMaterial : null;
                if (material != null && material.HasProperty("_Billboard") && material.GetFloat("_Billboard") > 0.5f)
                {
                    landmark.position = new Vector3(at.x, PixelGrid.ActorLayer, at.z);
                    stood++;
                }
            }
            Debug.Log($"[Hordebreak] Landmarks: {made3D} now voxel models, {stood} sprites standing on the ground.");
        }

        /// <summary>A mesh and material on a GameObject. Sprites neither cast nor (except the ground) receive shadows.</summary>
        internal static void MeshVisual(GameObject host, Mesh mesh, Material material, bool receiveShadows = false, bool castShadows = false)
        {
            GetOrAdd<MeshFilter>(host).sharedMesh = mesh;
            MeshRenderer renderer = GetOrAdd<MeshRenderer>(host);
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = receiveShadows;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        // ---------------- Assets ----------------

        private static T Asset<T>(string relativePath, Action<T> fill) where T : ScriptableObject
        {
            string path = DataDir + "/" + relativePath + ".asset";
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            bool created = asset == null;
            if (created)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            if (created || overwriteTuning)
            {
                fill(asset);
                EditorUtility.SetDirty(asset);
            }
            return asset;
        }

        private static UpgradeDefinition Upgrade(string file, string title, string description, UpgradeKind kind,
            float amount, int maxStacks, float weight, WeaponDefinition weapon = null)
        {
            return Asset<UpgradeDefinition>("Upgrades/" + file, a => Set(a,
                ("title", title), ("description", description), ("kind", kind), ("amount", amount),
                ("maxStacks", maxStacks), ("weight", weight), ("weapon", weapon)));
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        // ---------------- Serialized fields (the data classes keep them private) ----------------

        /// <summary>Sets private serialized fields by name. Throws if one is missing, so a rename can't fail silently.</summary>
        internal static void Set(Object target, params (string name, object value)[] values)
        {
            var so = new SerializedObject(target);
            foreach ((string name, object value) in values)
            {
                SerializedProperty property = so.FindProperty(name);
                if (property == null) throw new InvalidOperationException($"{target.GetType().Name} has no serialized field '{name}'.");
                Assign(property, value);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }

        private static void Assign(SerializedProperty property, object value)
        {
            switch (value)
            {
                case null: property.objectReferenceValue = null; break;
                case float f: property.floatValue = f; break;
                case int i: property.intValue = i; break;
                case bool b: property.boolValue = b; break;
                case string s: property.stringValue = s; break;
                case Vector2 v2: property.vector2Value = v2; break;
                case Vector3 v: property.vector3Value = v; break;
                case Color c: property.colorValue = c; break;
                case Enum e: property.intValue = Convert.ToInt32(e); break;
                case Object o: property.objectReferenceValue = o; break;
                default: throw new InvalidOperationException("Unsupported value type " + value.GetType().Name);
            }
        }

        /// <summary>Copies a cue into a VfxCue field (null clears it).</summary>
        private static void SetCue(Object target, string field, VfxCue cue)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            if (p == null) throw new InvalidOperationException($"{target.GetType().Name} has no serialized field '{field}'.");
            cue ??= new VfxCue();
            p.FindPropertyRelative("sheet").objectReferenceValue = cue.Sheet;
            p.FindPropertyRelative("sheetScale").floatValue = cue.SheetScale;
            p.FindPropertyRelative("effect").objectReferenceValue = cue.Effect;
            p.FindPropertyRelative("scale").floatValue = cue.Scale;
            p.FindPropertyRelative("followPlayer").boolValue = cue.FollowPlayer;
            p.FindPropertyRelative("alignToDirection").boolValue = cue.AlignToDirection;
            p.FindPropertyRelative("minInterval").floatValue = cue.MinInterval;
            p.FindPropertyRelative("unscaledTime").boolValue = cue.UnscaledTime;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }

        private static void SetDecor(MapConfig target, IList<DecorGroup> groups)
        {
            var so = new SerializedObject(target);
            SerializedProperty list = so.FindProperty("groups");
            list.arraySize = groups.Count;
            for (int i = 0; i < groups.Count; i++)
            {
                SerializedProperty element = list.GetArrayElementAtIndex(i);
                DecorGroup group = groups[i];
                element.FindPropertyRelative("name").stringValue = group.Name;
                element.FindPropertyRelative("flat").boolValue = group.Flat;
                element.FindPropertyRelative("yaw").intValue = (int)group.Yaw;
                SerializedProperty sprites = element.FindPropertyRelative("sprites");
                sprites.arraySize = group.Sprites.Count;
                for (int s = 0; s < group.Sprites.Count; s++) sprites.GetArrayElementAtIndex(s).objectReferenceValue = group.Sprites[s];
                SerializedProperty voxels = element.FindPropertyRelative("models");
                voxels.arraySize = group.Models.Count;
                for (int m = 0; m < group.Models.Count; m++) voxels.GetArrayElementAtIndex(m).objectReferenceValue = group.Models[m];
                DecorRule rule = group.Rule;
                SerializedProperty r = element.FindPropertyRelative("rule");
                r.FindPropertyRelative("Pattern").intValue = (int)rule.Pattern;
                r.FindPropertyRelative("Count").intValue = rule.Count;
                r.FindPropertyRelative("Variants").intValue = rule.Variants;
                r.FindPropertyRelative("Radius").floatValue = rule.Radius;
                r.FindPropertyRelative("MinPerGroup").intValue = rule.MinPerGroup;
                r.FindPropertyRelative("MaxPerGroup").intValue = rule.MaxPerGroup;
                r.FindPropertyRelative("Spacing").floatValue = rule.Spacing;
                r.FindPropertyRelative("Clearance").floatValue = rule.Clearance;
                r.FindPropertyRelative("RandomFlip").boolValue = rule.RandomFlip;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Appends each item the list does not hold yet; keeps everything already there, in order.</summary>
        private static void AddMissing(Object target, string name, IList<Object> items)
        {
            var so = new SerializedObject(target);
            SerializedProperty list = so.FindProperty(name);
            var have = new HashSet<Object>();
            for (int i = 0; i < list.arraySize; i++) have.Add(list.GetArrayElementAtIndex(i).objectReferenceValue);
            foreach (Object item in items)
            {
                if (item == null || have.Contains(item)) continue;
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = item;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetObjectList(Object target, string name, IList<Object> items)
        {
            var so = new SerializedObject(target);
            SerializedProperty list = so.FindProperty(name);
            list.arraySize = items.Count;
            for (int i = 0; i < items.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetWaves(WaveConfig target, IList<SpawnWave> waves)
        {
            var so = new SerializedObject(target);
            SerializedProperty list = so.FindProperty("waves");
            list.arraySize = waves.Count;
            for (int i = 0; i < waves.Count; i++)
            {
                SerializedProperty element = list.GetArrayElementAtIndex(i);
                SpawnWave wave = waves[i];
                element.FindPropertyRelative("enemy").objectReferenceValue = wave.Enemy;
                element.FindPropertyRelative("startTime").floatValue = wave.StartTime;
                element.FindPropertyRelative("endTime").floatValue = wave.EndTime;
                element.FindPropertyRelative("rateAtStart").floatValue = wave.RateAtStart;
                element.FindPropertyRelative("rateAtEnd").floatValue = wave.RateAtEnd;
                element.FindPropertyRelative("burstCount").intValue = wave.BurstCount;
                element.FindPropertyRelative("elites").intValue = wave.Elites;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
