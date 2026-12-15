using Hordebreak.Core;
using NUnit.Framework;

namespace Hordebreak.Tests
{
    public sealed class RunPhaseRulesTests
    {
        [TestCase(RunPhase.Playing, RunPhase.LevelUp, true)]
        [TestCase(RunPhase.LevelUp, RunPhase.Playing, true)]
        [TestCase(RunPhase.Playing, RunPhase.Won, true)]
        [TestCase(RunPhase.LevelUp, RunPhase.Lost, true)]
        [TestCase(RunPhase.Playing, RunPhase.Playing, false)]
        [TestCase(RunPhase.Won, RunPhase.Playing, false)]
        [TestCase(RunPhase.Lost, RunPhase.Won, false)]
        [TestCase(RunPhase.Playing, RunPhase.Dawn, true)]
        [TestCase(RunPhase.Dawn, RunPhase.Won, true)]
        [TestCase(RunPhase.Dawn, RunPhase.Playing, true)]
        [TestCase(RunPhase.Dawn, RunPhase.Lost, false)]
        [TestCase(RunPhase.Dawn, RunPhase.LevelUp, false)]
        [TestCase(RunPhase.Won, RunPhase.Dawn, false)]
        public void CanChange_FollowsTheTransitionTable(RunPhase from, RunPhase to, bool expected)
        {
            Assert.AreEqual(expected, RunPhaseRules.CanChange(from, to));
        }

        [Test]
        public void IsOver_OnlyForWonAndLost()
        {
            Assert.IsFalse(RunPhaseRules.IsOver(RunPhase.Playing));
            Assert.IsFalse(RunPhaseRules.IsOver(RunPhase.LevelUp));
            Assert.IsTrue(RunPhaseRules.IsOver(RunPhase.Won));
            Assert.IsTrue(RunPhaseRules.IsOver(RunPhase.Lost));
        }

        [Test]
        public void IsOver_Dawn_IsNotOver()
        {
            Assert.IsFalse(RunPhaseRules.IsOver(RunPhase.Dawn));
        }
    }
}
