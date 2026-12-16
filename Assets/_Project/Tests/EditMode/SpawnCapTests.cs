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
    /// The horde's cap against the wave table, on the real Game.unity services: a boss burst that opens while the horde
    /// is full still spawns (GDD: bosses never fall to the cap). Regression for 0.1: an ordinary wave earlier in the table
    /// failing at the cap ended the whole frame, and the boss wave's one burst was spent with nothing spawned.
    /// </summary>
    public sealed class SpawnCapTests
    {
        [SetUp]
        public void SetUp() => FreshSave.Begin();

        [TearDown]
        public void TearDown() => FreshSave.End();

        private const string GameScenePath = "Assets/_Project/Scenes/Game.unity";
        private const string FillerPath = "Assets/_Project/ScriptableObjects/Enemies/Shambler.asset";
        private const int RunSeed = 2;
        // Just before the first Warden (5:00 in the wave table), and a step long enough that the opening waves owe spawns.
        private const float BeforeBoss = 299.5f;
        private const float Step = 1f;
        private const int Steps = 3;
        // Far outside the weapons' reach, so the filler stays alive while the frames run.
        private const float FillerDistance = 30f;

        [Test]
        public void BossBurst_AtTheCap_StillSpawns()
        {
            Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);
            try
            {
                // Arrange: the services as the bootstrapper starts them, the clock just before the boss, the horde full.
                List<IGameService> services = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true))
                    .OfType<IGameService>()
                    .ToList();
                var runner = new ServiceRunner();
                runner.Start(services);
                var session = runner.Registry.Get<GameSession>();
                session.Reseed(RunSeed);
                var enemies = runner.Registry.Get<EnemyService>();
                var player = runner.Registry.Get<PlayerService>();
                var filler = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(FillerPath);
                Assert.IsNotNull(filler, "The filler monster should exist.");
                int cap = session.Config.Waves.MaxAliveEnemies;
                session.CheatSkipTo(BeforeBoss);

                // Act: keep the horde at its cap while the clock crosses 5:00.
                for (int step = 0; step < Steps; step++)
                {
                    for (int n = 0; enemies.AliveCount < cap; n++)
                        enemies.Spawn(filler, player.Position + GroundPlane.Direction(n * 7.3f) * FillerDistance);
                    if (session.Phase == RunPhase.LevelUp) runner.Registry.Get<ProgressionService>().Choose(0);
                    runner.Tick(Step);
                    runner.LateTick(Step);
                }

                // Assert
                Assert.Greater(session.Elapsed, 300f, "The clock should have passed the first boss.");
                Assert.IsTrue(enemies.Active.Any(e => e.Definition.IsBoss), "The boss should spawn even with the horde at its cap.");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                Time.timeScale = 1f;
            }
        }
    }
}
