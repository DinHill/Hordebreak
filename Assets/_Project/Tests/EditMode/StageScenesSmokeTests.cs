using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using Hordebreak.Gameplay;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hordebreak.Tests
{
    /// <summary>
    /// Starts the lobby and each 0.0.4 stage scene's real services without Play Mode (GDD, "Stages" and "Lobby").
    /// Catches wiring errors: a missing service, gate or stage, a stage with no monsters or no decor. Needs the scenes
    /// that Tools > Hordebreak > Build Survivor Content makes.
    /// </summary>
    public sealed class StageScenesSmokeTests
    {
        // The scene's SaveService would load the developer's own save (its hero and shop); every test here runs on a fresh one.
        [SetUp]
        public void SetUp() => FreshSave.Begin();

        [TearDown]
        public void TearDown() => FreshSave.End();

        private const string ScenesDir = "Assets/_Project/Scenes/";
        private const float FrameTime = 1f / 60f;
        private const int StageFrames = 60 * 20;
        private const int LobbyFrames = 60;

        private static readonly string[] StageScenes = { "DrownedChapel", "OssuaryHills", "AshenAbbey", "FrostfellBarrows" };

        [Test]
        public void Lobby_HasAGatePerStage_AndStartsWithNoneSelected()
        {
            RunScene(ScenesDir + "Lobby.unity", (runner, session) =>
            {
                var lobby = runner.Registry.Get<LobbyService>();
                var stages = runner.Registry.Get<StageService>();
                for (int frame = 0; frame < LobbyFrames; frame++) Step(runner);

                Assert.IsTrue(stages.IsLobby, "The lobby scene's stage should be the catalog's lobby.");
                Assert.AreEqual(stages.Catalog.Stages.Count, lobby.Gates.Count, "One gate per stage.");
                for (int i = 0; i < lobby.Gates.Count; i++)
                {
                    Assert.IsNotNull(lobby.Gates[i].Anchor, $"Gate {i + 1} needs its arch.");
                    Assert.AreSame(stages.Catalog.Stages[i], lobby.Gates[i].Stage, $"Gate {i + 1} should lead to stage {i + 1}.");
                }
                Assert.AreEqual(-1, lobby.Selected, "The hero starts away from every gate.");
                Assert.AreEqual(RunPhase.Playing, session.Phase, "The lobby never ends on its own.");
                Assert.Greater(runner.Registry.Get<MapDecorService>().PlacedCount, 0, "The lobby should lay out its decor.");
            });
        }

        [TestCaseSource(nameof(StageScenes))]
        public void Stage_SpawnsItsMonstersAndLaysOutItsMap(string sceneName)
        {
            RunScene(ScenesDir + sceneName + ".unity", (runner, session) =>
            {
                var enemies = runner.Registry.Get<EnemyService>();
                var progression = runner.Registry.Get<ProgressionService>();
                var stages = runner.Registry.Get<StageService>();
                int maxAlive = 0;
                for (int frame = 0; frame < StageFrames && !RunPhaseRules.IsOver(session.Phase); frame++)
                {
                    if (session.Phase == RunPhase.LevelUp) progression.Choose(0);
                    Step(runner);
                    maxAlive = Mathf.Max(maxAlive, enemies.AliveCount);
                }

                Assert.IsFalse(stages.IsLobby);
                Assert.AreEqual(sceneName, stages.Stage.SceneName, "The scene's stage should name this scene.");
                Assert.AreSame(stages.Stage.Run, session.Config, "The session should play the stage's own run.");
                Assert.Greater(maxAlive, 0, "The stage's monsters should spawn.");
                Assert.Greater(runner.Registry.Get<MapDecorService>().PlacedCount, 0, "The stage should lay out its decor.");
            });
        }

        [TestCaseSource(nameof(StageScenes))]
        [TestCase("Game")]
        public void Stage_UsesTheLobbysCamera(string sceneName)
        {
            // Arrange: the lobby's camera settings are the source every stage shares (GDD, "Camera").
            CameraConfig lobbyCamera = SceneCamera(ScenesDir + "Lobby.unity");

            // Act
            CameraConfig stageCamera = SceneCamera(ScenesDir + sceneName + ".unity");

            // Assert
            Assert.IsNotNull(lobbyCamera, "The lobby's CameraFollow should have a CameraConfig.");
            Assert.AreSame(lobbyCamera, stageCamera, sceneName + " should frame the player with the lobby's camera.");
        }

        /// <summary>The CameraConfig the scene's CameraFollow points at, read without starting the scene.</summary>
        private static CameraConfig SceneCamera(string path)
        {
            Assert.IsTrue(File.Exists(path), path + " is missing: run Tools > Hordebreak > Build Survivor Content.");
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                CameraFollow follow = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<CameraFollow>(true))
                    .Single();
                return new UnityEditor.SerializedObject(follow).FindProperty("config").objectReferenceValue as CameraConfig;
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void RunScene(string path, System.Action<ServiceRunner, GameSession> body)
        {
            Assert.IsTrue(File.Exists(path), path + " is missing: run Tools > Hordebreak > Build Survivor Content.");
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                List<IGameService> services = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true))
                    .OfType<IGameService>()
                    .ToList();
                var runner = new ServiceRunner();
                runner.Start(services);
                body(runner, runner.Registry.Get<GameSession>());
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                Time.timeScale = 1f;
            }
        }

        private static void Step(ServiceRunner runner)
        {
            runner.Tick(FrameTime);
            runner.LateTick(FrameTime);
        }
    }
}
