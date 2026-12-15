using System.Collections.Generic;
using System.Linq;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using Hordebreak.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hordebreak.Tests
{
    /// <summary>
    /// Runs the real Game.unity services for a simulated minute without Play Mode, with no input
    /// (the player stands still and the auto-weapon does the work). Catches wiring and runtime errors
    /// across the whole loop: spawning, shooting, kills, gems, XP and level-ups, plus the pixel art presentation
    /// (effects playing on hits and kills, the map's decor laid out).
    /// </summary>
    public sealed class GameSceneSmokeTests
    {
        // The scene's SaveService would load the developer's own save (its hero and shop); every test here runs on a fresh one.
        [SetUp]
        public void SetUp() => FreshSave.Begin();

        [TearDown]
        public void TearDown() => FreshSave.End();

        private const string GameScenePath = "Assets/_Project/Scenes/Game.unity";
        private const float FrameTime = 1f / 60f;
        private const int Frames = 60 * 60;
        // The runs are seeded, so they play out the same way every time (the scene's RunConfig takes a new seed per run).
        private const int RunSeed = 2;
        private const string TargetEnemyPath = "Assets/_Project/ScriptableObjects/Enemies/Shambler.asset";
        private const float TargetReach = 5f;
        private static readonly Vector2 TargetOffset = new Vector2(4f, 0f);

        [Test]
        public void SimulatedMinute_SpawnsKillsAndLevelsUp()
        {
            Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);
            try
            {
                // Arrange: start the scene's services the way the bootstrapper does.
                List<IGameService> services = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true))
                    .OfType<IGameService>()
                    .ToList();
                var runner = new ServiceRunner();
                runner.Start(services);
                var session = runner.Registry.Get<GameSession>();
                session.Reseed(RunSeed);
                var progression = runner.Registry.Get<ProgressionService>();
                var enemies = runner.Registry.Get<EnemyService>();
                var vfx = runner.Registry.Get<VfxService>();
                var decor = runner.Registry.Get<MapDecorService>();
                int maxAlive = 0;
                int maxEffects = 0;
                int levelUps = 0;

                // Act: tick a minute of frames, taking the first offer at every level-up.
                for (int frame = 0; frame < Frames && !RunPhaseRules.IsOver(session.Phase); frame++)
                {
                    if (session.Phase == RunPhase.LevelUp)
                    {
                        progression.Choose(0);
                        levelUps++;
                    }
                    runner.Tick(FrameTime);
                    runner.LateTick(FrameTime);
                    maxAlive = Mathf.Max(maxAlive, enemies.AliveCount);
                    maxEffects = Mathf.Max(maxEffects, vfx.ActiveCount);
                }

                // Assert
                Assert.Greater(maxAlive, 0, "Enemies should spawn.");
                Assert.Greater(session.Kills, 0, "The starting weapon should kill enemies.");
                Assert.Greater(progression.Level, 1, "Collected XP should level the player up.");
                Assert.AreEqual(progression.Level - 1, levelUps, "Every level gained should open one level-up.");
                Assert.Greater(session.Elapsed, 10f, "The run clock should advance.");
                Assert.Greater(maxEffects, 0, "Hits and kills should play effects.");
                Assert.Greater(decor.PlacedCount, 0, "The map should lay out its decor.");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                Time.timeScale = 1f;
            }
        }

        [Test]
        public void EveryWeapon_FiresForHalfAMinuteWithoutErrors()
        {
            Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);
            try
            {
                // Arrange: start the services, then equip every weapon the upgrade pool can grant.
                List<IGameService> services = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true))
                    .OfType<IGameService>()
                    .ToList();
                var runner = new ServiceRunner();
                runner.Start(services);
                var session = runner.Registry.Get<GameSession>();
                session.Reseed(RunSeed);
                var progression = runner.Registry.Get<ProgressionService>();
                var weapons = runner.Registry.Get<WeaponService>();
                var zones = runner.Registry.Get<ZoneService>();
                var projectiles = runner.Registry.Get<ProjectileService>();
                var enemies = runner.Registry.Get<EnemyService>();
                var player = runner.Registry.Get<PlayerService>();
                // The full arsenal kills monsters before most come near, and the poison cloud only aims at one in
                // range: keep a monster within reach so every aimed weapon has a target.
                var target = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(TargetEnemyPath);
                Assert.IsNotNull(target, "The smoke test's target monster should exist.");
                foreach (UpgradeDefinition upgrade in session.Config.Upgrades)
                {
                    if (upgrade != null && upgrade.Kind == UpgradeKind.NewWeapon) weapons.AddWeapon(upgrade.Weapon);
                }
                int maxZones = 0;
                int maxProjectiles = 0;

                // Act: tick half a minute (Logged errors and exceptions fail the test on their own.)
                for (int frame = 0; frame < Frames / 2 && !RunPhaseRules.IsOver(session.Phase); frame++)
                {
                    if (session.Phase == RunPhase.LevelUp) progression.Choose(0);
                    if (enemies.FindNearest(player.Position, TargetReach) == null) enemies.Spawn(target, player.Position + TargetOffset);
                    runner.Tick(FrameTime);
                    runner.LateTick(FrameTime);
                    maxZones = Mathf.Max(maxZones, zones.ActiveCount);
                    maxProjectiles = Mathf.Max(maxProjectiles, projectiles.ActiveCount);
                }

                // Assert
                Assert.GreaterOrEqual(weapons.Owned.Count, 10, "The starting weapon and every unlock should be equipped.");
                Assert.GreaterOrEqual(maxZones, 2, "The holy aura and at least one poison cloud should be on the ground.");
                Assert.Greater(maxProjectiles, 0, "Projectile weapons should fire.");
                Assert.Greater(session.Kills, 0, "The arsenal should kill enemies.");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                Time.timeScale = 1f;
            }
        }
    }
}
