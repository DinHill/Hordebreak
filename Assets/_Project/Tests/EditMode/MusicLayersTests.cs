using Hordebreak.Core;
using NUnit.Framework;

namespace Hordebreak.Tests
{
    public sealed class MusicLayersTests
    {
        private const float Tolerance = 1e-4f;
        private const float DrumsFrom = 180f;
        private const float Fade = 6f;

        [Test]
        public void Gain_LayerFromTheStart_AlwaysPlays()
        {
            Assert.AreEqual(1f, MusicLayers.Gain(0f, 0f, Fade), Tolerance);
            Assert.AreEqual(1f, MusicLayers.Gain(400f, 0f, Fade), Tolerance);
        }

        [Test]
        public void Gain_BeforeItsTime_IsSilent()
        {
            Assert.AreEqual(0f, MusicLayers.Gain(DrumsFrom - 0.01f, DrumsFrom, Fade), Tolerance);
        }

        [Test]
        public void Gain_HalfwayThroughTheFade_IsHalf()
        {
            Assert.AreEqual(0.5f, MusicLayers.Gain(DrumsFrom + Fade * 0.5f, DrumsFrom, Fade), Tolerance);
        }

        [Test]
        public void Gain_AfterTheFade_IsFull()
        {
            Assert.AreEqual(1f, MusicLayers.Gain(DrumsFrom + Fade + 100f, DrumsFrom, Fade), Tolerance);
        }

        [Test]
        public void Gain_NoFade_CutsStraightIn()
        {
            Assert.AreEqual(1f, MusicLayers.Gain(DrumsFrom, DrumsFrom, 0f), Tolerance);
        }
    }
}
