using Hordebreak.Core;
using NUnit.Framework;

namespace Hordebreak.Tests
{
    public class PickupGlowTests
    {
        [Test]
        public void Frame_StartOfLoop_IsTheKindsFirstFrame()
        {
            Assert.AreEqual(0, PickupGlow.Frame(0, 0f, 1f, 0f));
            Assert.AreEqual(2 * PickupGlow.FramesPerKind, PickupGlow.Frame(2, 0f, 1f, 0f));
        }

        [Test]
        public void Frame_StaysInsideItsKindsRun()
        {
            for (int i = 0; i < 200; i++)
            {
                int frame = PickupGlow.Frame(1, i * 0.137f, 0.8f, 0.9f);
                Assert.GreaterOrEqual(frame, PickupGlow.FramesPerKind);
                Assert.Less(frame, 2 * PickupGlow.FramesPerKind);
            }
        }

        [Test]
        public void Frame_HalfALoop_IsTheMiddleFrame()
        {
            // Two loops a second: a quarter second is half a loop.
            Assert.AreEqual(PickupGlow.FramesPerKind / 2, PickupGlow.Frame(0, 0.25f, 2f, 0f));
        }

        [Test]
        public void Frame_PhaseShiftsTheLoop()
        {
            Assert.AreEqual(PickupGlow.FramesPerKind / 2, PickupGlow.Frame(0, 0f, 1f, 0.5f));
        }

        [Test]
        public void Frame_NegativeKindOrRate_IsClampedToTheFirstRun()
        {
            Assert.AreEqual(0, PickupGlow.Frame(-3, 5f, -1f, 0f));
        }
    }
}
