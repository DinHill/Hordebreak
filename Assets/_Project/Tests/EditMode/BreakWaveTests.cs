using Hordebreak.Core;
using NUnit.Framework;

namespace Hordebreak.Tests
{
    public sealed class BreakWaveTests
    {
        private const float Tolerance = 1e-4f;
        private const float Seconds = 0.5f;
        private const float Radius = 20f;
        private const int Frames = 8;

        [Test]
        public void Front_AtTheStart_IsAtTheHero()
        {
            Assert.AreEqual(0f, BreakWave.Front(0f, Seconds, Radius), Tolerance);
        }

        [Test]
        public void Front_AtTheEnd_IsTheBurstRadius()
        {
            Assert.AreEqual(Radius, BreakWave.Front(Seconds, Seconds, Radius), Tolerance);
            Assert.AreEqual(Radius, BreakWave.Front(Seconds * 3f, Seconds, Radius), Tolerance, "it stops at the radius");
        }

        [Test]
        public void Front_Halfway_IsPastHalfTheRadius()
        {
            float half = BreakWave.Front(Seconds * 0.5f, Seconds, Radius);

            Assert.Greater(half, Radius * 0.5f, "the wave starts fast and slows");
            Assert.Less(half, Radius);
        }

        [Test]
        public void Front_NoDuration_IsAtOnceTheRadius()
        {
            Assert.AreEqual(Radius, BreakWave.Front(0f, 0f, Radius), Tolerance);
        }

        [Test]
        public void Reached_CountsTheBodysEdge()
        {
            Assert.IsTrue(BreakWave.Reached(10.4f, 0.5f, 10f), "the front touches a body whose edge it has passed");
            Assert.IsFalse(BreakWave.Reached(10.6f, 0.5f, 10f));
        }

        [Test]
        public void Done_OnlyOnceTheWaveHasRun()
        {
            Assert.IsFalse(BreakWave.Done(Seconds * 0.99f, Seconds));
            Assert.IsTrue(BreakWave.Done(Seconds, Seconds));
        }

        [Test]
        public void Frame_StepsThroughTheArt()
        {
            Assert.AreEqual(0, BreakWave.Frame(0f, Seconds, Frames));
            Assert.AreEqual(Frames / 2, BreakWave.Frame(Seconds * 0.5f, Seconds, Frames));
            Assert.AreEqual(Frames - 1, BreakWave.Frame(Seconds * 2f, Seconds, Frames), "held on the last frame");
        }
    }
}
