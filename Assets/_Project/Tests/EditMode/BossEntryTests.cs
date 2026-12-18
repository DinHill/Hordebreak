using Hordebreak.Core;
using NUnit.Framework;

namespace Hordebreak.Tests
{
    public sealed class BossEntryTests
    {
        private const float StarterGap = 60f;
        private const int Draws = 200;

        [Test]
        public void ScreenAngle_NeverFallsInTheTopGap()
        {
            for (int i = 0; i < Draws; i++)
            {
                float angle = BossEntry.ScreenAngle(i / (double)Draws, StarterGap);
                Assert.IsFalse(BossEntry.InGap(angle, StarterGap), $"Draw {i} gave {angle} degrees, under the HUD.");
            }
        }

        [Test]
        public void ScreenAngle_ReachesBothSidesAndTheBottom()
        {
            Assert.AreEqual(BossEntry.Up + StarterGap, BossEntry.ScreenAngle(0.0, StarterGap), 1e-3f, "Starts at the gap's edge.");
            Assert.AreEqual(270f, BossEntry.ScreenAngle(0.5, StarterGap), 1e-3f, "The middle draw is straight down.");
            Assert.AreEqual(BossEntry.Up - StarterGap, BossEntry.ScreenAngle(0.999999, StarterGap), 1e-2f, "Ends at the other edge, wrapped into 0..360.");
        }

        [Test]
        public void ScreenAngle_NoGap_CoversTheWholeCircle()
        {
            Assert.AreEqual(BossEntry.Up, BossEntry.ScreenAngle(0.0, 0f), 1e-3f);
            Assert.AreEqual(270f, BossEntry.ScreenAngle(0.5, 0f), 1e-3f);
            Assert.IsFalse(BossEntry.InGap(BossEntry.Up, 0f));
        }

        [Test]
        public void InGap_IsTrueStraightUp()
        {
            Assert.IsTrue(BossEntry.InGap(BossEntry.Up, StarterGap));
            Assert.IsTrue(BossEntry.InGap(BossEntry.Up + StarterGap - 1f, StarterGap));
            Assert.IsFalse(BossEntry.InGap(BossEntry.Up + StarterGap + 1f, StarterGap));
        }
    }
}
