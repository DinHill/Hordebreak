using System;
using Hordebreak.Core;
using NUnit.Framework;

namespace Hordebreak.Tests.EditMode
{
    /// <summary>Breakable lanterns, floor food and the Vacuum (GDD 1.19: "XP gems and pickups", Planned pickups).</summary>
    public class LanternRulesTests
    {
        private const int Rolls = 20000;
        private static readonly LanternOdds Odds = LanternOdds.Default;

        [Test]
        public void ShouldLight_OnlyBelowTheMaxAndAfterTheInterval()
        {
            Assert.IsTrue(LanternRules.ShouldLight(0, Odds.Interval, Odds));
            Assert.IsFalse(LanternRules.ShouldLight(0, Odds.Interval - 0.01f, Odds));
            Assert.IsFalse(LanternRules.ShouldLight(Odds.MaxStanding, 999f, Odds));
        }

        [Test]
        public void VacuumAllowed_NotBeforeThreeMinutes_NorWithinThreeMinutesOfTheLast()
        {
            Assert.IsFalse(LanternRules.VacuumAllowed(179f, LanternRules.NeverDropped, Odds));
            Assert.IsTrue(LanternRules.VacuumAllowed(180f, LanternRules.NeverDropped, Odds));
            Assert.IsFalse(LanternRules.VacuumAllowed(300f, 200f, Odds));
            Assert.IsTrue(LanternRules.VacuumAllowed(380f, 200f, Odds));
        }

        [Test]
        public void Roll_EarlyInTheRun_NeverAVacuum_FoodTakesItsPlace()
        {
            var random = new Random(7);
            int food = 0;
            for (int i = 0; i < Rolls; i++)
            {
                LanternDrop drop = LanternRules.Roll(random, 120f, LanternRules.NeverDropped, Odds);
                Assert.AreNotEqual(LanternDrop.Vacuum, drop);
                if (drop == LanternDrop.Food) food++;
            }
            // Food's 60% plus the Vacuum's 10%.
            Assert.AreEqual(0.7, food / (double)Rolls, 0.02);
        }

        [Test]
        public void Roll_LaterInTheRun_MatchesTheWeights()
        {
            var random = new Random(11);
            int food = 0, gold = 0, vacuum = 0;
            for (int i = 0; i < Rolls; i++)
            {
                switch (LanternRules.Roll(random, 400f, LanternRules.NeverDropped, Odds))
                {
                    case LanternDrop.Food: food++; break;
                    case LanternDrop.Gold: gold++; break;
                    default: vacuum++; break;
                }
            }
            Assert.AreEqual(0.6, food / (double)Rolls, 0.02);
            Assert.AreEqual(0.3, gold / (double)Rolls, 0.02);
            Assert.AreEqual(0.1, vacuum / (double)Rolls, 0.02);
        }

        [Test]
        public void Roll_RightAfterAVacuum_NoSecondOne()
        {
            var random = new Random(3);
            for (int i = 0; i < Rolls; i++)
                Assert.AreNotEqual(LanternDrop.Vacuum, LanternRules.Roll(random, 400f, 300f, Odds));
        }

        [Test]
        public void Roll_SameSeed_SameDrops()
        {
            Random a = new Random(42), b = new Random(42);
            for (int i = 0; i < 100; i++)
                Assert.AreEqual(LanternRules.Roll(a, 400f, LanternRules.NeverDropped, Odds),
                    LanternRules.Roll(b, 400f, LanternRules.NeverDropped, Odds));
        }

        [Test]
        public void Roll_EveryWeightZero_StillDropsFood()
        {
            var none = new LanternOdds { MaxStanding = 6, Interval = 20f };
            Assert.AreEqual(LanternDrop.Food, LanternRules.Roll(new Random(1), 400f, LanternRules.NeverDropped, none));
        }

        [Test]
        public void Eats_OnlyBelowFullHealth()
        {
            Assert.IsTrue(LanternRules.Eats(70f, 100f));
            Assert.IsFalse(LanternRules.Eats(100f, 100f));
        }
    }
}
