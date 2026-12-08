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
        public void DefaultPriorities_StartAndTickFirst()
        {
            Assert.AreEqual(ServicePriorities.StartCore, session.StartPriority);
            Assert.AreEqual(ServicePriorities.TickCore, session.TickPriority);
        }
    }
}
