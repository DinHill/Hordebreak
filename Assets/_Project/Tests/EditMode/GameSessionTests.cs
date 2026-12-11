using System.Collections.Generic;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using NUnit.Framework;
using UnityEngine;

namespace Hordebreak.Tests
{
    public class GameSessionTests
    {
        private GameObject host;
        private GameSession session;

        [SetUp]
        public void SetUp()
        {
            host = new GameObject("Session");
            session = host.AddComponent<GameSession>();
            session.Initialize(new ServiceRegistry());
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(host);
            Time.timeScale = 1f;
        }

        [Test]
        public void Initialize_StartsUnpaused()
        {
            Assert.IsFalse(session.IsPaused);
            Assert.AreEqual(1f, Time.timeScale);
        }

        [Test]
        public void SetPaused_FreezesAndRestoresTime()
        {
            session.SetPaused(true);
            Assert.IsTrue(session.IsPaused);
            Assert.AreEqual(0f, Time.timeScale);

            session.SetPaused(false);
            Assert.IsFalse(session.IsPaused);
            Assert.AreEqual(1f, Time.timeScale);
        }

        [Test]
        public void SetPaused_RaisesEventOnlyOnChange()
        {
            var events = new List<bool>();
            session.OnPauseChanged += events.Add;

            session.SetPaused(true);
            session.SetPaused(true);
            session.SetPaused(false);

            CollectionAssert.AreEqual(new[] { true, false }, events);
        }

        [Test]
        public void SetPhase_LevelUp_FreezesTimeUntilPlayResumes()
        {
            Assert.IsTrue(session.SetPhase(RunPhase.LevelUp));
            Assert.AreEqual(0f, Time.timeScale);
            Assert.IsFalse(session.IsRunning);

            Assert.IsTrue(session.SetPhase(RunPhase.Playing));
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsTrue(session.IsRunning);
        }

        [Test]
        public void EndRun_IsFinal_AndRaisesThePhaseOnce()
        {
            var phases = new List<RunPhase>();
            session.OnPhaseChanged += phases.Add;

            session.EndRun(false);
            session.EndRun(true);
            session.SetPhase(RunPhase.Playing);

            Assert.AreEqual(RunPhase.Lost, session.Phase);
            CollectionAssert.AreEqual(new[] { RunPhase.Lost }, phases);
            Assert.AreEqual(0f, Time.timeScale);
        }

        [Test]
        public void SetCheatSpeed_LastsThroughPauseAndLevelUp()
        {
            session.SetCheatSpeed(4f);

            session.SetPaused(true);
            session.SetPaused(false);
            Assert.AreEqual(4f, Time.timeScale);

            session.SetPhase(RunPhase.LevelUp);
            session.SetPhase(RunPhase.Playing);
            Assert.AreEqual(4f, Time.timeScale);
        }

        [Test]
        public void SetCheatSpeed_MultipliesSlowMode()
        {
            session.SetSpeed(0.5f);

            session.SetCheatSpeed(2f);

            Assert.AreEqual(1f, Time.timeScale);
        }

        [Test]
        public void SetBreakSlow_MultipliesSlowModeAndCheatSpeed_AndSurvivesAPause()
        {
            session.SetSpeed(0.5f);
            session.SetCheatSpeed(2f);

            session.SetBreakSlow(0.3f);
            session.SetPaused(true);
            session.SetPaused(false);

            Assert.AreEqual(0.3f, Time.timeScale, 1e-5f);

            session.SetBreakSlow(1f);
            Assert.AreEqual(1f, Time.timeScale, 1e-5f);
        }

        [Test]
        public void AddKill_CountsKills()
        {
            session.AddKill();
            session.AddKill();

            Assert.AreEqual(2, session.Kills);
        }

        [Test]
        public void DefaultPriorities_StartAndTickFirst()
        {
            Assert.AreEqual(ServicePriorities.StartCore, session.StartPriority);
            Assert.AreEqual(ServicePriorities.TickCore, session.TickPriority);
        }
    }
}
