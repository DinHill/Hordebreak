using System;
using System.Collections.Generic;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hordebreak.EditorTools
{
    /// <summary>
    /// 0.0.4: the lobby and the four new stages (GDD, "Stages" and "Lobby"). Each stage is its own scene with its own
    /// run: the graveyard forest's player, weapons, upgrades and wave timing, its own recoloured monsters, map, ground and
    /// night. The lobby is a small courtyard with one gate per stage. The stage catalog lists them all.
    /// </summary>
    public static partial class SurvivorContentBuilder
    {
        private const string ScenesDir = Root + "/Scenes";
        private const string LobbyScenePath = ScenesDir + "/Lobby.unity";
        private const string LobbyUxmlPath = Root + "/UI/Lobby.uxml";
        private const string StageArtDir = Root + "/Art/Stages";
        private const string CatalogPath = "Stages/StageCatalog";

        /// <summary>The lobby: a courtyard 32 units across, its gates on a ring round the hero's start.</summary>
        private const float LobbyHalfSize = 16f;
        /// <summary>The ring's radius round the plaza's centre, in units (the plaza's edge).</summary>
        private const float GateRing = 10f;
        /// <summary>0.1: the arc of the ring the gates stand on, in degrees, centred on the back of the screen.</summary>
        private const float GateArc = 160f;
        /// <summary>
        /// 0.1: how far a gate turns from the centre towards the camera (0: faces the centre, 1: halfway). At 1 the back gate
        /// faces the camera and the outer ones turn about 40 degrees from it, so none is seen edge on.
        /// </summary>
        private const float GateFaceCamera = 1f;
        /// <summary>World units from a gate's foot to the top of its threshold step, where the veil stands (3 voxels).</summary>
        private const float GateThreshold = 0.25f;
        /// <summary>The doorstep ring's height: just over the lobby plaza's flagstones (one voxel, 1/12 unit), not under them.</summary>
        private const float DoorstepHeight = 0.1f;
        /// <summary>0.1: the hero starts in the middle of the ring of gates (and the title screen centres there).</summary>
        private static readonly Vector2 LobbyStart = Vector2.zero;
        /// <summary>
        /// 0.1: how far past the hero the lobby camera looks, in ground units up the screen (StageDefinition.CameraLead),
        /// so the whole ring of gates is in view at the start and the empty courtyard in front of the hero is not.
        /// </summary>
        private const float LobbyCameraLead = 6f;
        /// <summary>0.1 polish: the lobby plaza's top (one voxel at 2 art px a voxel, 24 px a unit): the hero's ring and shadow lie on it.</summary>
        private const float LobbyFloorHeight = 2f / 24f;
        /// <summary>
        /// 0.1: the benches and lamp posts on the open side of the ring (towards the camera), in degrees either side of
        /// it and units from the centre.
        /// </summary>
        private const float BenchSpread = 55f, BenchRadius = 5.5f, LampSpread = 25f, LampRadius = 7.5f;

        /// <summary>The graveyard forest's night (0.0.3's moon and fog), the stage every other stage is measured against.</summary>
        private static StageMood GraveyardMood() =>
            new StageMood(BackgroundColor, FogColor, MoonColor, MoonAngles, MoonIntensity, Hex("#56c9c0"));

        private sealed class StageRecipe
        {
            public string Id, Name, Tagline, Hazard, Suffix, Scene, Emblem;
            public string[] EnemyNames; // shambler, runner, brute, Warden (the stage boss is its own asset, named in Roster)
            public int Seed;
            public StageMood Mood;
            public Func<List<DecorGroup>> Decor;
            public Func<TerrainRule[]> Terrain;
            public Action<Transform> Landmarks;
        }

        private sealed class SceneSpec
        {
            public string ScenePath, RunPath, StagePath, GroundMeshPath, GroundSheet, ClearingSheet;
            public bool IsLobby;
            public Vector2 PlayerStart;
            public Action<Transform> SeedLandmarks;
        }

        private static StageRecipe[] StageRecipes() => new[]
        {
            new StageRecipe
            {
                Id = "DrownedChapel", Name = "Drowned Chapel", Suffix = "Drowned", Scene = "DrownedChapel", Seed = 11, Emblem = "FallenBell",
                Tagline = "A flooded chapel yard where the bells still toll under the water.",
                Hazard = "Shallow water slows everyone by 30%.",
                EnemyNames = new[] { "Bog Slime", "Drowned Bat", "Mire Eye", "Drowned Warden" },
                Mood = new StageMood(Hex("#070d10"), Hex("#0f1c20"), Hex("#9fd2d6"), new Vector3(52f, 30f, 0f), 1.0f, Hex("#4fb0a0")),
                Decor = DrownedDecor,
                Terrain = DrownedTerrain,
                Landmarks = root =>
                {
                    PlaceModel(root, "ChapelArch", 0f, 7f);
                    PlaceModel(root, "Pew", -3f, 4.5f);
                    PlaceModel(root, "Pew", 3.2f, 4.2f);
                    PlaceModel(root, "FallenBell", 6f, 6.5f);
                    PlaceModel(root, "LampPost", -5f, 7.5f);
                    PlaceModel(root, "LampPost", 4.5f, 9f);
                },
            },
            new StageRecipe
            {
                Id = "OssuaryHills", Name = "Ossuary Hills", Suffix = "Ossuary", Scene = "OssuaryHills", Seed = 12, Emblem = "SkullCairn",
                Tagline = "Bone-dry hills where the dead were stacked in heaps and the cliffs close in.",
                Hazard = "Cliffs block the way: fight through the narrow passes.",
                EnemyNames = new[] { "Ochre Slime", "Carrion Bat", "Bone Eye", "Ossuary Warden" },
                Mood = new StageMood(Hex("#0d0b09"), Hex("#1c1712"), Hex("#ecdcbc"), new Vector3(58f, 40f, 0f), 1.15f, Hex("#d4a040")),
                Decor = OssuaryDecor,
                Terrain = OssuaryTerrain,
                Landmarks = root =>
                {
                    PlaceModel(root, "RibArch", 0f, 8f);
                    PlaceModel(root, "SkullCairn", -5f, 5f);
                    PlaceModel(root, "BonePile", 4.5f, 5.5f);
                    PlaceModel(root, "CliffRock1", -9f, 10f);
                    PlaceModel(root, "CliffRock2", 9f, 9f);
                },
            },
            new StageRecipe
            {
                Id = "AshenAbbey", Name = "Ashen Abbey", Suffix = "Ashen", Scene = "AshenAbbey", Seed = 13, Emblem = "CharredTree1",
                Tagline = "A burnt-out abbey whose ground has never stopped smouldering.",
                Hazard = "Burning ash hurts anyone standing in it, the horde too.",
                EnemyNames = new[] { "Cinder Slime", "Ash Bat", "Ember Eye", "Ashen Warden" },
                Mood = new StageMood(Hex("#0c0607"), Hex("#1c0e0b"), Hex("#ffa070"), new Vector3(50f, 28f, 0f), 0.95f, Hex("#ff8a30")),
                Decor = AshenDecor,
                Terrain = AshenTerrain,
                Landmarks = root =>
                {
                    PlaceModel(root, "BellTower", 0f, 9f);
                    PlaceModel(root, "AbbeyWall", -6f, 7f);
                    PlaceModel(root, "BurntBeam", 5f, 6f);
                    PlaceSprite(root, "LightPool", -2.5f, 5f, PixelGrid.LightLayer);
                    PlaceSprite(root, "LightPool", 2.5f, 5f, PixelGrid.LightLayer);
                    PlaceModel(root, "Brazier", -2.5f, 5f);
                    PlaceModel(root, "Brazier", 2.5f, 5f);
                },
            },
            new StageRecipe
            {
                Id = "FrostfellBarrows", Name = "Frostfell Barrows", Suffix = "Frost", Scene = "FrostfellBarrows", Seed = 14, Emblem = "StandingStone2",
                Tagline = "A frozen moor of old kings' barrows, where the dead walk out of the snow.",
                Hazard = "Ice patches: everyone slides and turns slowly on them.",
                EnemyNames = new[] { "Rime Slime", "Frost Bat", "Ice Eye", "Frost Warden" },
                Mood = new StageMood(Hex("#0b1018"), Hex("#2a3442"), Hex("#c8e0ff"), new Vector3(56f, 32f, 0f), 1.25f, Hex("#8ac4f0")),
                Decor = FrostDecor,
                Terrain = FrostTerrain,
                Landmarks = root =>
                {
                    PlaceModel(root, "BarrowMound", 0f, 9f);
                    PlaceModel(root, "StandingStone1", -5f, 6f);
                    PlaceModel(root, "StandingStone1", 5f, 6f);
                    PlaceModel(root, "StandingStone2", -7.5f, 9f);
                    PlaceModel(root, "StandingStone2", 7.5f, 9f);
                },
            },
        };

        /// <summary>
        /// Makes every stage's assets (monsters, waves, map, run, stage) and the lobby's, then the catalog. Returns the
        /// scenes to wire: the lobby first, then the graveyard forest (Game.unity), then the new stages.
        /// </summary>
        private static List<SceneSpec> BuildStages(RunConfig graveRun, EnemyDefinition[] graveEnemies)
        {
            EnsureFolder(DataDir + "/Stages");
            EnsureFolder(StageArtDir);
            var specs = new List<SceneSpec>();
            var stages = new List<Object>();

            // The graveyard forest: 0.0.3's run, now a stage of its own.
            StageDefinition graveyard = Asset<StageDefinition>("Stages/GraveyardForest", a =>
            {
                Set(a, ("displayName", "Graveyard Forest"), ("tagline", "Where it began: an old forest of graves under the moon."), ("hazard", ""));
                SetMood(a, GraveyardMood());
            });
            Set(graveyard, ("sceneName", "Game"), ("run", graveRun));
            stages.Add(graveyard);
            Mesh arenaGround = GroundMesh(graveRun.ArenaHalfSize, GroundMeshPath);
            var graveSpec = new SceneSpec
            {
                ScenePath = ScenePath, RunPath = AssetDatabase.GetAssetPath(graveRun), StagePath = AssetDatabase.GetAssetPath(graveyard),
                GroundMeshPath = AssetDatabase.GetAssetPath(arenaGround), GroundSheet = "GroundTile", ClearingSheet = "Clearing",
                PlayerStart = Vector2.zero,
            };

            var stageSpecs = new List<SceneSpec>();
            foreach (StageRecipe recipe in StageRecipes())
            {
                StageDefinition stage = BuildStage(recipe, graveRun, graveEnemies, out RunConfig run);
                stages.Add(stage);
                stageSpecs.Add(new SceneSpec
                {
                    ScenePath = ScenesDir + "/" + recipe.Scene + ".unity", RunPath = AssetDatabase.GetAssetPath(run),
                    StagePath = AssetDatabase.GetAssetPath(stage), GroundMeshPath = AssetDatabase.GetAssetPath(arenaGround),
                    GroundSheet = "GroundTile_" + recipe.Suffix, PlayerStart = Vector2.zero, SeedLandmarks = recipe.Landmarks,
                });
            }

            // The lobby: endless, no waves, no pause; a small map of its own.
            EnsureFolder(DataDir + "/Stages/Lobby");
            MapConfig lobbyMap = Asset<MapConfig>("Stages/Lobby/MapConfig", a => Set(a, ("seed", 5), ("spawnClearing", 4f), ("landmarkClearance", 2.5f)));
            SetDecor(lobbyMap, LobbyDecor());
            RunConfig lobbyRun = Asset<RunConfig>("Stages/Lobby/RunConfig", a => Set(a,
                ("runDuration", 0f), ("arenaHalfSize", LobbyHalfSize), ("randomSeed", 0), ("allowPause", false)));
            Set(lobbyRun, ("player", graveRun.Player), ("progression", graveRun.Progression), ("pickups", graveRun.Pickups),
                ("vfx", graveRun.Vfx), ("map", lobbyMap), ("shadow", Sheet("Shadow")), ("waves", null), ("startingWeapon", null));
            StageDefinition lobby = Asset<StageDefinition>("Stages/Lobby", a =>
            {
                Set(a, ("displayName", "The Lantern Yard"), ("tagline", "A last lit courtyard before the night."), ("hazard", ""));
                SetMood(a, new StageMood(BackgroundColor, Hex("#101418"), MoonColor, MoonAngles, MoonIntensity, Hex("#f0b424")));
            });
            Set(lobby, ("sceneName", "Lobby"), ("run", lobbyRun), ("cameraLead", LobbyCameraLead), ("floorHeight", LobbyFloorHeight));

            StageCatalog catalog = Asset<StageCatalog>(CatalogPath, a => { });
            Set(catalog, ("lobby", lobby));
            SetObjectList(catalog, "stages", stages);
            EditorUtility.SetDirty(catalog);

            Mesh lobbyGround = GroundMesh(LobbyHalfSize, StageArtDir + "/GroundMesh_Lobby.asset");
            specs.Add(new SceneSpec
            {
                ScenePath = LobbyScenePath, RunPath = AssetDatabase.GetAssetPath(lobbyRun), StagePath = AssetDatabase.GetAssetPath(lobby),
                GroundMeshPath = AssetDatabase.GetAssetPath(lobbyGround), GroundSheet = "GroundTile", IsLobby = true,
                PlayerStart = LobbyStart, SeedLandmarks = SeedLobby,
            });
            specs.Add(graveSpec);
            specs.AddRange(stageSpecs);
            return specs;
        }

        private static StageDefinition BuildStage(StageRecipe recipe, RunConfig graveRun, EnemyDefinition[] graveEnemies, out RunConfig run)
        {
            string dir = "Stages/" + recipe.Id;
            EnsureFolder(DataDir + "/" + dir);
            EnsureFolder(DataDir + "/Enemies/" + recipe.Id);

            // Monsters: the graveyard's four, recoloured, with the same numbers to start from.
            string[] sprites = { "Slime", "Bat", "Eyeball", "FlameSkull" };
            var remap = new Dictionary<EnemyDefinition, EnemyDefinition>();
            for (int i = 0; i < graveEnemies.Length; i++)
            {
                EnemyDefinition source = graveEnemies[i];
                EnemyDefinition enemy = Asset<EnemyDefinition>($"Enemies/{recipe.Id}/{source.name}", a => Set(a,
                    ("displayName", recipe.EnemyNames[i]), ("maxHealth", source.MaxHealth), ("moveSpeed", source.MoveSpeed),
                    ("contactDamage", source.ContactDamage), ("radius", source.Radius), ("xpDrop", source.XpDrop)));
                string look = sprites[i] + "_" + recipe.Suffix;
                Set(enemy, ("sprite", Sheet(look)), ("spriteScale", source.SpriteScale), ("isBoss", source.IsBoss), ("rig", Rig(look)));
                SetCue(enemy, "deathVfx", source.DeathVfx);
                SetCue(enemy, "spawnVfx", source.SpawnVfx);
                remap[source] = enemy;
            }

            // Waves: the graveyard's timing with this stage's monsters, so the stages start out equally hard.
            WaveConfig waves = Asset<WaveConfig>(dir + "/WaveConfig", a =>
            {
                WaveConfig src = graveRun.Waves;
                Set(a, ("maxAliveEnemies", src.MaxAliveEnemies), ("spawnDistanceMin", src.SpawnDistanceMin),
                    ("spawnDistanceMax", src.SpawnDistanceMax), ("despawnDistance", src.DespawnDistance),
                    ("spawnViewMargin", src.SpawnViewMargin),
                    ("separation", src.Separation), ("gridCellSize", src.GridCellSize));
                var list = new List<SpawnWave>();
                foreach (SpawnWave w in src.Waves)
                {
                    EnemyDefinition e = w.Enemy != null && remap.TryGetValue(w.Enemy, out EnemyDefinition mapped) ? mapped : w.Enemy;
                    list.Add(new SpawnWave(e, w.StartTime, w.EndTime, w.RateAtStart, w.RateAtEnd, w.BurstCount, w.Elites));
                }
                SetWaves(a, list);
            });

            MapConfig map = Asset<MapConfig>(dir + "/MapConfig", a => Set(a, ("seed", recipe.Seed), ("spawnClearing", 5f), ("landmarkClearance", 2.5f)));
            SetDecor(map, recipe.Decor());

            run = Asset<RunConfig>(dir + "/RunConfig", a => Set(a,
                ("runDuration", graveRun.RunDuration), ("arenaHalfSize", graveRun.ArenaHalfSize), ("randomSeed", 0),
                ("maxProjectiles", graveRun.MaxProjectiles), ("maxZones", graveRun.MaxZones)));
            Set(run, ("player", graveRun.Player), ("waves", waves), ("progression", graveRun.Progression), ("pickups", graveRun.Pickups),
                ("vfx", graveRun.Vfx), ("map", map), ("shadow", graveRun.Shadow), ("startingWeapon", graveRun.StartingWeapon),
                ("terrain", BuildTerrain(dir, recipe.Terrain)));
            var pool = new List<Object>();
            foreach (UpgradeDefinition u in graveRun.Upgrades) pool.Add(u);
            AddMissing(run, "upgrades", pool);

            StageDefinition stage = Asset<StageDefinition>("Stages/" + recipe.Id, a =>
            {
                Set(a, ("displayName", recipe.Name), ("tagline", recipe.Tagline), ("hazard", recipe.Hazard));
                SetMood(a, recipe.Mood);
            });
            Set(stage, ("sceneName", recipe.Scene), ("run", run));
            return stage;
        }

        // ---------------- Decor ----------------

        private static DecorGroup ModelGroup(string name, DecorYaw yaw, DecorRule rule, params string[] voxelModels)
        {
            var list = new List<VoxelModel>();
            foreach (string m in voxelModels) list.Add(Model(m));
            return new DecorGroup(name, new SpriteSheet[0], false, rule, list, yaw);
        }

        private static DecorRule Scatter(int count, float clearance = 1f) =>
            new DecorRule { Pattern = DecorPattern.Scatter, Count = count, Clearance = clearance, RandomFlip = true };

        private static DecorRule Clusters(int count, float radius, int min, int max, float clearance = 1.5f) =>
            new DecorRule { Pattern = DecorPattern.Clusters, Count = count, Radius = radius, MinPerGroup = min, MaxPerGroup = max, Clearance = clearance, RandomFlip = true };

        private static DecorRule Plots(int count, int min, int max) =>
            new DecorRule { Pattern = DecorPattern.Plots, Count = count, MinPerGroup = min, MaxPerGroup = max, Spacing = 1.6f, Clearance = 3f, RandomFlip = false };

        private static DecorRule Border(float spacing = 1.9f) =>
            new DecorRule { Pattern = DecorPattern.Border, Radius = 4f, MinPerGroup = 4, Spacing = spacing, RandomFlip = true };

        /// <summary>A flooded chapel yard: reeds and lily pads in the mire, willows, sunken graves, broken arches and pews.</summary>
        private static List<DecorGroup> DrownedDecor() => new List<DecorGroup>
        {
            ModelGroup("Mire grass", DecorYaw.Random, Scatter(6000, 0f), "Tuft_Drowned"),
            ModelGroup("Reeds", DecorYaw.Random, Clusters(600, 2.5f, 3, 8, 0f), "Reeds"),
            ModelGroup("Pools", DecorYaw.Random, Scatter(1800, 0f), "Puddle", "LilyPads", "Puddle"),
            ModelGroup("Sunken graves", DecorYaw.FaceCamera, Plots(60, 3, 6), "Headstone1", "Headstone3", "CrossGrave1", "BrokenSlab"),
            ModelGroup("Chapel ruins", DecorYaw.Random, Clusters(70, 4f, 2, 5, 4f), "ChapelArch", "Pew", "FallenBell", "Pew", "PillarBroken"),
            ModelGroup("Willow groves", DecorYaw.Random, Clusters(110, 5f, 3, 7, 3f), "Willow", "DeadTree2", "Willow"),
            ModelGroup("Lone trees", DecorYaw.Random, Scatter(260, 3f), "Willow", "DeadTree1"),
            ModelGroup("Bog rocks", DecorYaw.Random, Scatter(1000, 1.5f), "BogRock", "Rock1", "Bush2"),
            ModelGroup("Lanterns", DecorYaw.FaceCamera, Scatter(60, 8f), "LampPost"),
            ModelGroup("Candles", DecorYaw.Random, Scatter(70, 3f), "Candles"),
            ModelGroup("Fireflies", DecorYaw.Random, Clusters(220, 4f, 3, 6, 0f), "Firefly1", "Firefly2"),
            ModelGroup("Wisps", DecorYaw.Random, Scatter(80, 6f), "Wisp"),
            ModelGroup("Forest wall", DecorYaw.Random, Border(), "Willow", "DeadTree2", "Pine2", "Willow"),
        };

        /// <summary>Bone-dry hills: dry grass, bone chips, cliff rocks, bone piles, skull cairns and a giant's ribs.</summary>
        private static List<DecorGroup> OssuaryDecor() => new List<DecorGroup>
        {
            ModelGroup("Dry grass", DecorYaw.Random, Scatter(4500, 0f), "Tuft_Ossuary"),
            ModelGroup("Bone litter", DecorYaw.Random, Scatter(2200, 0f), "Bones", "Pebbles", "Pebbles"),
            ModelGroup("Cliffs", DecorYaw.Random, Clusters(90, 6f, 2, 5, 4f), "CliffRock1", "CliffRock2"),
            ModelGroup("Bone heaps", DecorYaw.Random, Clusters(120, 4f, 2, 4, 2f), "BonePile", "SkullCairn", "BonePile"),
            ModelGroup("Giant ribs", DecorYaw.Random, Scatter(40, 10f), "RibArch"),
            ModelGroup("Thorns and rocks", DecorYaw.Random, Scatter(900, 1.5f), "ThornBush", "Rock2", "ThornBush"),
            ModelGroup("Dead trees", DecorYaw.Random, Scatter(160, 3f), "DeadTree1", "DeadTree2"),
            ModelGroup("Old graves", DecorYaw.FaceCamera, Plots(50, 3, 5), "CrossGrave1", "CrossGrave2", "BrokenSlab"),
            ModelGroup("Torches", DecorYaw.Random, Scatter(70, 6f), "Torch"),
            ModelGroup("Wisps", DecorYaw.Random, Scatter(50, 6f), "Wisp"),
            ModelGroup("Cliff wall", DecorYaw.Random, Border(2.4f), "CliffRock1", "CliffRock2"),
        };

        /// <summary>A burnt abbey: ash-grey grass, scorch marks, drifting embers, soot-black ruins, charred trees, braziers.</summary>
        private static List<DecorGroup> AshenDecor() => new List<DecorGroup>
        {
            ModelGroup("Ash grass", DecorYaw.Random, Scatter(4000, 0f), "Tuft_Ashen"),
            ModelGroup("Scorch", DecorYaw.Random, Scatter(900, 0f), "Scorch", "Scorch", "Bones"),
            ModelGroup("Embers", DecorYaw.Random, Clusters(300, 3f, 2, 5, 0f), "Embers"),
            ModelGroup("Abbey ruins", DecorYaw.Random, Clusters(90, 4f, 2, 5, 4f), "AbbeyWall", "PillarBroken", "BurntBeam", "Sarcophagus"),
            ModelGroup("Bell towers", DecorYaw.Random, Scatter(25, 12f), "BellTower"),
            ModelGroup("Charred groves", DecorYaw.Random, Clusters(140, 5f, 3, 8, 3f), "CharredTree1", "CharredTree2"),
            ModelGroup("Ash rocks", DecorYaw.Random, Scatter(900, 1.5f), "AshRock", "Rock1"),
            ModelGroup("Monks' graves", DecorYaw.FaceCamera, Plots(70, 3, 6), "Headstone2", "CrossGrave2", "BrokenSlab"),
            ModelGroup("Braziers", DecorYaw.Random, Scatter(80, 8f), "Brazier"),
            ModelGroup("Forest wall", DecorYaw.Random, Border(), "CharredTree1", "CharredTree2", "DeadTree2"),
        };

        /// <summary>A frozen moor: frosted grass, drifts and ice, snowy pines, standing stones and barrows.</summary>
        private static List<DecorGroup> FrostDecor() => new List<DecorGroup>
        {
            ModelGroup("Frost grass", DecorYaw.Random, Scatter(4000, 0f), "Tuft_Frost"),
            ModelGroup("Snow and ice", DecorYaw.Random, Scatter(1200, 0f), "SnowDrift", "IcePatch", "SnowDrift"),
            ModelGroup("Pine groves", DecorYaw.Random, Clusters(150, 5f, 4, 9, 3f), "SnowPine1", "SnowPine2", "SnowPine1"),
            ModelGroup("Lone trees", DecorYaw.Random, Scatter(300, 3f), "SnowPine2", "DeadTree2"),
            ModelGroup("Stone rings", DecorYaw.Random, Clusters(90, 4f, 3, 7, 3f), "StandingStone1", "StandingStone2"),
            ModelGroup("Barrows", DecorYaw.Random, Scatter(45, 10f), "BarrowMound"),
            ModelGroup("Ice rocks", DecorYaw.Random, Scatter(1000, 1.5f), "IceRock", "Rock2"),
            ModelGroup("Frozen graves", DecorYaw.FaceCamera, Plots(60, 3, 6), "CrossGrave1", "CrossGrave2", "Headstone2"),
            ModelGroup("Torches", DecorYaw.Random, Scatter(50, 6f), "Torch"),
            ModelGroup("Wisps", DecorYaw.Random, Scatter(90, 6f), "Wisp"),
            ModelGroup("Forest wall", DecorYaw.Random, Border(), "SnowPine1", "SnowPine2", "SnowPine1"),
        };

        /// <summary>The lobby's grass, flowers and bushes round the plaza, and a ring of trees at its edge.</summary>
        private static List<DecorGroup> LobbyDecor() => new List<DecorGroup>
        {
            ModelGroup("Grass", DecorYaw.Random, Scatter(500, 0f), "Tuft1", "Tuft2"),
            ModelGroup("Flowers", DecorYaw.Random, Clusters(30, 2f, 3, 6, 0f), "FlowersViolet", "FlowersPale"),
            ModelGroup("Rocks and bushes", DecorYaw.Random, Scatter(25, 1.5f), "Rock1", "Bush1", "Bush2"),
            ModelGroup("Fireflies", DecorYaw.Random, Clusters(14, 3f, 3, 6, 0f), "Firefly1", "Firefly2"),
            ModelGroup("Forest wall", DecorYaw.Random, Border(), "Pine1", "Pine2", "Pine1", "DeadTree2"),
        };

        // ---------------- The lobby's gates ----------------

        /// <summary>The lobby's set pieces, placed once: the plaza, benches and lamps (placed again by WireLobbyCentre).</summary>
        private static void SeedLobby(Transform root)
        {
            PlaceModel(root, "Plaza", 0f, 0f);
            PlaceModel(root, "StoneBench", -3.2f, -0.6f);
            PlaceModel(root, "StoneBench", 3.2f, -0.6f);
            PlaceModel(root, "LampPost", -6f, -5f);
            PlaceModel(root, "LampPost", 6f, -5f);
        }

        /// <summary>
        /// One gate per stage, each its stage's own model, with a portal in the stage's colour on its doorstep and one of
        /// the stage's props behind it, on a ring round the hero's start. 0.1: the ring's arc is centred on the back of
        /// the screen (the camera's yaw), stage 1 on the left, and each gate turns from the centre towards the camera
        /// (<see cref="GateFaceCamera"/>): on the old ring, centred off the camera's axis and facing the campfire, the gates
        /// on the left were seen edge on. Returns the gates in catalog order.
        /// </summary>
        private static List<(StageDefinition stage, Transform anchor)> WireGates(Transform landmarks, StageCatalog catalog, float cameraYaw)
        {
            // The camera looks along its yaw: "away" is into the screen along the ground, its angle the ring's middle.
            float yawRad = cameraYaw * Mathf.Deg2Rad;
            var away = new Vector3(Mathf.Sin(yawRad), 0f, Mathf.Cos(yawRad));
            float back = Mathf.Atan2(away.z, away.x) * Mathf.Rad2Deg;
            float step = catalog.Stages.Count > 1 ? GateArc / (catalog.Stages.Count - 1) : 0f;

            var gates = new List<(StageDefinition, Transform)>();
            Dictionary<string, string> emblems = new Dictionary<string, string> { { "GraveyardForest", "Headstone1" } };
            foreach (StageRecipe r in StageRecipes()) emblems[r.Id] = r.Emblem;

            for (int i = 0; i < catalog.Stages.Count; i++)
            {
                StageDefinition stage = catalog.Stages[i];
                string gateName = "StageGate " + (i + 1);
                Transform gate = landmarks.Find(gateName);
                if (gate == null)
                {
                    gate = PlaceModel(landmarks, "StageGate", 0f, 0f).transform;
                    gate.name = gateName;
                }
                // Stage 1 at the left end of the arc (the larger angle: the screen's left is the camera's yaw + 90).
                float angle = (back + GateArc * 0.5f - i * step) * Mathf.Deg2Rad;
                var at = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * GateRing;
                // Turned between the centre and the camera; a voxel prop's front is -z at yaw 0.
                Vector3 face = (-at.normalized - away * GateFaceCamera).normalized;
                float yaw = Mathf.Atan2(-face.x, -face.z) * Mathf.Rad2Deg;
                gate.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));

                // 0.1: each stage's own gate, dressed as its map (tools/voxelart: Gate_<stage>, built round the plain
                // gate's opening, so the veil and the doorstep below still fit); the plain StageGate if it has none.
                VoxelModel look = models.TryGetValue(GateModelPrefix + stage.name, out VoxelModel themed) ? themed : Model("StageGate");
                MeshVisual(gate.gameObject, look.Mesh, look.Material, receiveShadows: true, castShadows: look.CastsShadow);

                // The doorstep: a rune ring in the stage's colour, lying where the hero stands to pick it (in front: -z).
                GameObject portal = FindOrCreateChild(gate, Hordebreak.Gameplay.LobbyGate.DoorstepChild);
                portal.transform.localPosition = new Vector3(0f, DoorstepHeight, -1.3f);
                portal.transform.localRotation = Quaternion.identity;
                SpriteSheet swirl = Sheet("GateSwirl");
                MeshVisual(portal, swirl.Mesh, PortalMaterial(stage, swirl, "M_Portal_"), receiveShadows: false);

                // The veil: a sheet of light in the arch, stood upright in its plane (the flat quad turned up about x, so
                // its art's up is world up), on the threshold step. LobbyService dims it while the stage is locked.
                GameObject veil = FindOrCreateChild(gate, Hordebreak.Gameplay.LobbyGate.VeilChild);
                veil.transform.localPosition = new Vector3(0f, GateThreshold, 0f);
                veil.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                SpriteSheet light = Sheet("GateVeil");
                MeshVisual(veil, light.Mesh, PortalMaterial(stage, light, "M_Veil_"), receiveShadows: false);

                // The emblem: one of the stage's own props, behind the gate, seen through the arch.
                string emblem = emblems.TryGetValue(stage.name, out string e) ? e : "Headstone1";
                GameObject sign = FindOrCreateChild(gate, "Emblem");
                sign.transform.localPosition = new Vector3(0f, 0f, 1.8f);
                sign.transform.localRotation = Quaternion.identity;
                VoxelModel model = Model(emblem);
                MeshVisual(sign, model.Mesh, model.Material, receiveShadows: true, castShadows: true);
                gates.Add((stage, gate));
            }
            WireLobbyCentre(landmarks, back);
            return gates;
        }

        /// <summary>The prefix of a stage's own gate model: Gate_ + the stage asset's name (tools/voxelart, GATE_MODELS).</summary>
        private const string GateModelPrefix = "Gate_";

        /// <summary>
        /// The plaza's centre (0.1) is the hero's start, open: the campfire, its ring of stones and the flat glow under it
        /// are removed (they read as an odd circle). The benches and lamp posts move to the ring's open side, towards the
        /// camera, the benches facing the centre. Runs on every build, so lobbies seeded before it change too.
        /// </summary>
        private static void WireLobbyCentre(Transform landmarks, float back)
        {
            var old = new List<GameObject>();
            var benches = new List<Transform>();
            var lamps = new List<Transform>();
            foreach (Transform child in landmarks)
            {
                string baseName = child.name.Split(' ')[0];
                if (baseName == "Campfire" || baseName == "FireRing" || baseName == "LightPool" || baseName == "CentreRunes"
                    || baseName == "Hearth")
                    old.Add(child.gameObject);
                else if (baseName == "StoneBench") benches.Add(child);
                else if (baseName == "LampPost") lamps.Add(child);
            }
            foreach (GameObject o in old) Object.DestroyImmediate(o);

            float front = back + 180f;
            for (int i = 0; i < benches.Count && i < 2; i++)
            {
                Vector3 at = OnRing(front + (i == 0 ? BenchSpread : -BenchSpread), BenchRadius);
                benches[i].SetPositionAndRotation(at, Quaternion.Euler(0f, Mathf.Atan2(at.x, at.z) * Mathf.Rad2Deg, 0f));
            }
            for (int i = 0; i < lamps.Count && i < 2; i++)
                lamps[i].SetPositionAndRotation(OnRing(front + (i == 0 ? LampSpread : -LampSpread), LampRadius), Quaternion.identity);
        }

        /// <summary>A point on the ground at <paramref name="degrees"/> (from +x towards +z) and <paramref name="radius"/> from the centre.</summary>
        private static Vector3 OnRing(float degrees, float radius)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
        }

        /// <summary>
        /// A copy of a gate sheet's material (<paramref name="prefix"/> + the stage, in Art/Stages) in the stage's accent
        /// colour, playing on its own.
        /// </summary>
        private static Material PortalMaterial(StageDefinition stage, SpriteSheet swirl, string prefix)
        {
            string path = StageArtDir + "/" + prefix + stage.name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(swirl.Material);
                AssetDatabase.CreateAsset(material, path);
            }
            material.CopyPropertiesFromMaterial(swirl.Material);
            material.shader = swirl.Material.shader;
            material.name = prefix + stage.name;
            material.SetColor("_Tint", stage.Mood.Accent);
            material.SetFloat("_AnimateByTime", 1f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        // ---------------- Placing set pieces ----------------

        private static GameObject PlaceModel(Transform root, string modelName, float x, float z)
        {
            VoxelModel model = Model(modelName);
            var go = new GameObject(UniqueName(root, modelName));
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(new Vector3(x, 0f, z), Quaternion.identity);
            MeshVisual(go, model.Mesh, model.Material, receiveShadows: true, castShadows: model.CastsShadow);
            return go;
        }

        private static GameObject PlaceSprite(Transform root, string sheetName, float x, float z, float height)
        {
            SpriteSheet sheet = Sheet(sheetName);
            var go = new GameObject(UniqueName(root, sheetName));
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(new Vector3(x, height, z), Quaternion.identity);
            MeshVisual(go, sheet.Mesh, sheet.Material, receiveShadows: height <= PixelGrid.ShadowLayer);
            return go;
        }

        private static string UniqueName(Transform root, string baseName)
        {
            for (int n = 1; ; n++)
            {
                string name = baseName + " " + n;
                if (root.Find(name) == null) return name;
            }
        }

        // ---------------- Helpers ----------------

        private static void SetMood(StageDefinition stage, StageMood mood)
        {
            Set(stage, ("mood.sky", mood.Sky), ("mood.fog", mood.Fog),
                ("mood.moonColor", mood.MoonColor), ("mood.moonAngles", mood.MoonAngles), ("mood.moonIntensity", mood.MoonIntensity),
                ("mood.accent", mood.Accent));
        }

        private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;

        /// <summary>The build's scene list: the lobby first (where the game starts), then every stage; other scenes kept after.</summary>
        private static void SetBuildScenes(IList<SceneSpec> specs)
        {
            var list = new List<EditorBuildSettingsScene>();
            var paths = new HashSet<string>();
            foreach (SceneSpec spec in specs)
            {
                if (paths.Add(spec.ScenePath)) list.Add(new EditorBuildSettingsScene(spec.ScenePath, true));
            }
            foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
            {
                if (paths.Add(existing.path)) list.Add(existing);
            }
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
