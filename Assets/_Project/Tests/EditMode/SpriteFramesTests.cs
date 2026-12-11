using Hordebreak.Core;
using NUnit.Framework;

namespace Hordebreak.Tests
{
    public sealed class SpriteFramesTests
    {
        private const float Fps = 10f;
        private const int Frames = 4;

        [Test]
        public void FrameAt_Loop_WrapsAround()
        {
            Assert.AreEqual(0, SpriteFrames.FrameAt(0f, Fps, Frames, true));
            Assert.AreEqual(3, SpriteFrames.FrameAt(0.35f, Fps, Frames, true));
            Assert.AreEqual(1, SpriteFrames.FrameAt(0.55f, Fps, Frames, true), "Frame 5 of a 4-frame loop is frame 1.");
        }

        [Test]
        public void FrameAt_OneShot_HoldsLastFrame()
        {
            Assert.AreEqual(Frames - 1, SpriteFrames.FrameAt(10f, Fps, Frames, false));
        }

        [Test]
        public void FrameAt_NegativeTimeOrNoFps_ShowsFirstFrame()
        {
            Assert.AreEqual(0, SpriteFrames.FrameAt(-1f, Fps, Frames, true));
            Assert.AreEqual(0, SpriteFrames.FrameAt(5f, 0f, Frames, true));
        }

        [Test]
        public void IsFinished_TrueOnlyAfterTheLastFrameHasShown()
        {
            Assert.IsFalse(SpriteFrames.IsFinished(0.39f, Fps, Frames));
            Assert.IsTrue(SpriteFrames.IsFinished(0.4f, Fps, Frames));
        }

        [Test]
        public void PackUnpack_RoundTripsFrameAndFlash()
        {
            foreach (int frame in new[] { 0, 1, 57, SpriteFrames.MaxFrames - 1 })
            {
                foreach (bool flash in new[] { false, true })
                {
                    SpriteFrames.Unpack(SpriteFrames.Pack(frame, flash), out int f, out bool fl);
                    Assert.AreEqual(frame, f);
                    Assert.AreEqual(flash, fl);
                }
            }
        }

        [Test]
        public void Pack_IsNeverBelowOne_SoTheMatrixStaysInvertible()
        {
            Assert.GreaterOrEqual(SpriteFrames.Pack(0, false), 1f);
            Assert.GreaterOrEqual(SpriteFrames.Pack(-5, false), 1f);
        }
    }
}
