using Hordebreak.Core;
using NUnit.Framework;

namespace Hordebreak.Tests.EditMode
{
    public class HeroSwapTests
    {
        private const float Duration = 0.5f;

        [Test]
        public void ScaleAt_Start_IsFullSize()
        {
            Assert.AreEqual(1f, HeroSwap.ScaleAt(Duration, Duration), 1e-4f);
        }

        [Test]
        public void ScaleAt_SwapPoint_IsSmallest()
        {
            float atSwap = Duration * (1f - HeroSwap.SwapPoint);
            Assert.AreEqual(HeroSwap.SmallestScale, HeroSwap.ScaleAt(atSwap, Duration), 1e-4f);
        }

        [Test]
        public void ScaleAt_End_IsFullSize()
        {
            Assert.AreEqual(1f, HeroSwap.ScaleAt(0f, Duration), 1e-4f);
        }

        [Test]
        public void ScaleAt_SpringBack_OvershootsFullSize()
        {
            float peak = 0f;
            for (int i = 0; i <= 100; i++) peak = System.Math.Max(peak, HeroSwap.ScaleAt(Duration * i / 100f, Duration));
            Assert.Greater(peak, 1f);
            Assert.Less(peak, 1.2f);
        }

        [Test]
        public void IsSwapped_BeforeSwapPoint_IsFalse_AfterIsTrue()
        {
            Assert.IsFalse(HeroSwap.IsSwapped(Duration * 0.9f, Duration));
            Assert.IsTrue(HeroSwap.IsSwapped(Duration * 0.4f, Duration));
        }

        [Test]
        public void IsSwapped_NoDuration_SwapsAtOnce()
        {
            Assert.IsTrue(HeroSwap.IsSwapped(0f, 0f));
            Assert.AreEqual(1f, HeroSwap.ScaleAt(0f, 0f), 1e-4f);
        }

        [Test]
        public void IsWhite_AroundSwapPoint_Only()
        {
            Assert.IsFalse(HeroSwap.IsWhite(Duration, Duration));
            Assert.IsTrue(HeroSwap.IsWhite(Duration * (1f - HeroSwap.SwapPoint), Duration));
            Assert.IsFalse(HeroSwap.IsWhite(Duration * 0.1f, Duration));
            Assert.IsFalse(HeroSwap.IsWhite(0f, Duration));
        }
    }
}
