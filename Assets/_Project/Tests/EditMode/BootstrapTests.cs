using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Hordebreak.Bootstrap;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Hordebreak.Tests
{
    public class BootstrapTests
    {
        // ---- Fakes: plain classes, so no GameObjects are needed. Each type name sorts in a known order. ----

        private abstract class FakeService : IGameService, ITickService, ILateTickService
        {
            private readonly List<string> log;

            protected FakeService(List<string> log, int start, int tick = 0, int lateTick = 0)
            {
                this.log = log;
                StartPriority = start;
                TickPriority = tick;
                LateTickPriority = lateTick;
            }

            public int StartPriority { get; }
            public int TickPriority { get; }
            public int LateTickPriority { get; }
            public Action<ServiceRegistry> OnInitialize;
            public bool ThrowOnTick;

            private string Name => GetType().Name;

            public void Initialize(ServiceRegistry services)
            {
                log.Add("init " + Name);
                OnInitialize?.Invoke(services);
            }

            public void Tick(float deltaTime)
            {
                log.Add("tick " + Name);
                if (ThrowOnTick) throw new InvalidOperationException("tick failed in " + Name);
            }

            public void LateTick(float deltaTime) => log.Add("late " + Name);
        }

        private sealed class Alpha : FakeService
        {
            public Alpha(List<string> log, int start, int tick = 0, int lateTick = 0) : base(log, start, tick, lateTick) { }
        }

        private sealed class Bravo : FakeService
        {
            public Bravo(List<string> log, int start, int tick = 0, int lateTick = 0) : base(log, start, tick, lateTick) { }
        }

        private sealed class Charlie : FakeService
        {
            public Charlie(List<string> log, int start, int tick = 0, int lateTick = 0) : base(log, start, tick, lateTick) { }
        }

        /// <summary>Start-only: proves a service need not implement the tick interfaces.</summary>
        private sealed class StartOnly : IGameService
        {
            public int StartPriority => 0;
            public bool Initialized;
            public void Initialize(ServiceRegistry services) => Initialized = true;
        }

        private readonly List<string> log = new List<string>();

        [SetUp]
        public void ClearLog() => log.Clear();

        private List<string> Entries(string prefix) => log.Where(e => e.StartsWith(prefix)).ToList();

        [Test]
        public void Start_InitialisesLowestPriorityFirst()
        {
            var runner = new ServiceRunner();
            runner.Start(new IGameService[] { new Charlie(log, 300), new Alpha(log, 200), new Bravo(log, 100) });

            CollectionAssert.AreEqual(new[] { "init Bravo", "init Alpha", "init Charlie" }, log);
        }

        [Test]
        public void Start_EqualPrioritiesFallBackToTypeName()
        {
            var runner = new ServiceRunner();
            runner.Start(new IGameService[] { new Charlie(log, 5), new Bravo(log, 5), new Alpha(log, 5) });

            CollectionAssert.AreEqual(new[] { "init Alpha", "init Bravo", "init Charlie" }, log);
        }

        [Test]
        public void Start_RegistersEveryServiceBeforeAnyInitialises()
        {
            Charlie found = null;
            var first = new Alpha(log, 0) { OnInitialize = services => found = services.Get<Charlie>() };
            var last = new Charlie(log, 999);

            new ServiceRunner().Start(new IGameService[] { last, first });

            Assert.AreSame(last, found, "A service that starts early can still look up one that starts later.");
        }

        [Test]
        public void Tick_FollowsTickPriorityNotStartPriority()
        {
            var runner = new ServiceRunner();
            runner.Start(new IGameService[] { new Alpha(log, 0, tick: 30), new Bravo(log, 10, tick: 10), new Charlie(log, 20, tick: 20) });
            log.Clear();

            runner.Tick(0.016f);

            CollectionAssert.AreEqual(new[] { "tick Bravo", "tick Charlie", "tick Alpha" }, log);
        }

        [Test]
        public void LateTick_UsesItsOwnPriority()
        {
            var runner = new ServiceRunner();
            runner.Start(new IGameService[] { new Alpha(log, 0, tick: 0, lateTick: 50), new Bravo(log, 0, tick: 99, lateTick: 1) });
            log.Clear();

            runner.LateTick(0.016f);

            CollectionAssert.AreEqual(new[] { "late Bravo", "late Alpha" }, log);
        }

        [Test]
        public void Start_ServiceWithoutTickInterfacesIsStartedButNotTicked()
        {
            var startOnly = new StartOnly();
            var runner = new ServiceRunner();
            runner.Start(new IGameService[] { startOnly, new Alpha(log, 1) });

            Assert.IsTrue(startOnly.Initialized);
            Assert.AreEqual(2, runner.StartOrder.Count);
            Assert.AreEqual(1, runner.TickOrder.Count);
        }

        [Test]
        public void Start_AFailingServiceDoesNotStopTheOthers()
        {
            var broken = new Bravo(log, 10) { OnInitialize = _ => throw new InvalidOperationException("boom") };
            LogAssert.Expect(LogType.Exception, new Regex("boom"));

            new ServiceRunner().Start(new IGameService[] { new Alpha(log, 0), broken, new Charlie(log, 20) });

            CollectionAssert.AreEqual(new[] { "init Alpha", "init Bravo", "init Charlie" }, Entries("init"));
        }

        [Test]
        public void Tick_AFailingServiceDoesNotStopTheOthers()
        {
            var runner = new ServiceRunner();
            runner.Start(new IGameService[] { new Alpha(log, 0, tick: 0) { ThrowOnTick = true }, new Bravo(log, 0, tick: 1) });
            log.Clear();
            LogAssert.Expect(LogType.Exception, new Regex("tick failed in Alpha"));

            runner.Tick(0.016f);

            CollectionAssert.AreEqual(new[] { "tick Alpha", "tick Bravo" }, log);
        }

        [Test]
        public void Start_SecondServiceOfATypeIsReportedAndLeftOut()
        {
            var kept = new Alpha(log, 0);
            var duplicate = new Alpha(log, 50);
            LogAssert.Expect(LogType.Exception, new Regex("already registered"));

            var runner = new ServiceRunner();
            runner.Start(new IGameService[] { duplicate, kept });

            Assert.AreEqual(1, runner.StartOrder.Count);
            Assert.AreSame(kept, runner.Registry.Get<Alpha>(), "The one that starts first is kept.");
            Assert.AreEqual(1, Entries("init").Count);
        }

        [Test]
        public void Start_CannotRunTwice()
        {
            var runner = new ServiceRunner();
            runner.Start(new IGameService[] { new Alpha(log, 0) });

            Assert.Throws<InvalidOperationException>(() => runner.Start(Array.Empty<IGameService>()));
        }

        [Test]
        public void Registry_GetMissingServiceThrowsWithItsName()
        {
            var registry = new ServiceRegistry();
            var error = Assert.Throws<InvalidOperationException>(() => registry.Get<Alpha>());
            StringAssert.Contains("Alpha", error.Message);
            Assert.IsFalse(registry.TryGet(out Alpha _));
        }

        [Test]
        public void Preview_ListsOrderWithoutInitialising()
        {
            string text = ServiceRunner.Preview(new IGameService[] { new Bravo(log, 2), new Alpha(log, 1) });

            Assert.IsEmpty(log, "Preview must not start anything.");
            Assert.Less(text.IndexOf("Alpha", StringComparison.Ordinal), text.IndexOf("Bravo", StringComparison.Ordinal));
        }

        // ---- The real scene: catches a missing bootstrapper or service after scene edits. ----

        private const string GameScenePath = "Assets/_Project/Scenes/Game.unity";

        [Test]
        public void GameScene_BootstrapperFindsEveryService()
        {
            Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);
            try
            {
                GameBootstrapper[] bootstrappers = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<GameBootstrapper>(true)).ToArray();
                Assert.AreEqual(1, bootstrappers.Length, "Game.unity needs exactly one GameBootstrapper.");

                var names = bootstrappers[0].CollectServices().Select(s => s.GetType().Name).ToList();
                // Add each new service here as the game grows, so a scene edit that loses one fails this test.
                string[] expected =
                {
                    "GameSession", "PlayerService", "EnemyService", "EnemySpawner", "ProjectileService", "WeaponService",
                    "PickupService", "ProgressionService", "CameraFollow", "HudView"
                };
                CollectionAssert.IsSubsetOf(expected, names);

                // The default priorities start the session first.
                List<IGameService> order = ServiceRunner.SortForStart(bootstrappers[0].CollectServices()).ToList();
                Assert.AreEqual("GameSession", order.First().GetType().Name);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
