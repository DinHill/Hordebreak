using Hordebreak.Core;
using NUnit.Framework;

namespace Hordebreak.Tests.EditMode
{
    /// <summary>Endless mode's clock (GDD 1.19: "End of run and endless mode", Formulas and Acceptance criteria).</summary>
    public class EndlessLoopTests
    {
        private static readonly EndlessTimings Timings = EndlessTimings.Default;

        [TestCase(0f, 0)]
        [TestCase(599.9f, 0)]
        [TestCase(600f, 1)]
        [TestCase(899.9f, 1)]
        [TestCase(900f, 2)]
        [TestCase(1199.9f, 2)]
        [TestCase(1200f, 3)]
        public void LoopOf_CountsFiveMinuteLoopsFromTenMinutes(float elapsed, int loop)
        {
            Assert.AreEqual(loop, EndlessLoop.LoopOf(elapsed, Timings));
        }

        [TestCase(0f, 0f)]
        [TestCase(420f, 420f)]
        [TestCase(600f, 300f)]
        [TestCase(840f, 540f)]
        [TestCase(900f, 300f)]
        [TestCase(1140f, 540f)]
        public void WaveTime_MainRunIsTheClock_EndlessReplaysFromFiveMinutes(float elapsed, float waveTime)
        {
            Assert.AreEqual(waveTime, EndlessLoop.WaveTime(elapsed, Timings), 1e-3f);
        }

        [Test]
        public void WaveTime_NeverReachesTheEndOfTheTable()
        {
            for (float t = 600f; t < 1200f; t += 0.37f)
            {
                float wave = EndlessLoop.WaveTime(t, Timings);
                Assert.GreaterOrEqual(wave, Timings.LoopStart);
                Assert.Less(wave, Timings.RunLength, "waves that close at 10:00 stay open all loop");
            }
        }

        [Test]
        public void Multipliers_LoopOneIsHalfAgainTougherAndAQuarterRicher()
        {
            Assert.AreEqual(1f, EndlessLoop.HealthMultiplier(0, Timings), 1e-5f);
            Assert.AreEqual(1.5f, EndlessLoop.HealthMultiplier(1, Timings), 1e-5f);
            Assert.AreEqual(2f, EndlessLoop.HealthMultiplier(2, Timings), 1e-5f);
            Assert.AreEqual(1f, EndlessLoop.GoldMultiplier(0, Timings), 1e-5f);
            Assert.AreEqual(1.25f, EndlessLoop.GoldMultiplier(1, Timings), 1e-5f);
            Assert.AreEqual(1.5f, EndlessLoop.GoldMultiplier(2, Timings), 1e-5f);
        }

        [Test]
        public void Sexton_ComesAtTwentyMinutes_AfterTwoLoops()
        {
            Assert.IsFalse(EndlessLoop.SextonDue(1199.9f, Timings));
            Assert.IsTrue(EndlessLoop.SextonDue(1200f, Timings));
            Assert.AreEqual(2, EndlessLoop.LoopsBeforeSexton(Timings));
        }

        [Test]
        public void StartOf_LoopsStartAtTenAndFifteenMinutes()
        {
            Assert.AreEqual(600f, EndlessLoop.StartOf(1, Timings), 1e-5f);
            Assert.AreEqual(900f, EndlessLoop.StartOf(2, Timings), 1e-5f);
        }

        [Test]
        public void StartedLoop_TrueOnlyOnTheFrameThatCrossesALoopStart()
        {
            Assert.IsFalse(EndlessLoop.StartedLoop(598f, 599f, Timings));
            Assert.IsTrue(EndlessLoop.StartedLoop(599.98f, 600.01f, Timings));
            Assert.IsFalse(EndlessLoop.StartedLoop(600.01f, 600.03f, Timings));
            Assert.IsTrue(EndlessLoop.StartedLoop(899.99f, 900.02f, Timings));
        }

        [Test]
        public void ZeroLoopLength_StaysInTheMainRun()
        {
            EndlessTimings broken = Timings;
            broken.LoopLength = 0f;

            Assert.AreEqual(0, EndlessLoop.LoopOf(700f, broken));
            Assert.AreEqual(700f, EndlessLoop.WaveTime(700f, broken), 1e-5f);
            Assert.AreEqual(0, EndlessLoop.LoopsBeforeSexton(broken));
        }
    }
}
