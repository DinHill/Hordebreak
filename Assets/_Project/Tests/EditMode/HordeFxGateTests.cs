using Hordebreak.Core;
using NUnit.Framework;

namespace Hordebreak.Tests
{
    public class HordeFxGateTests
    {
        private const float Interval = 0.3f;

        [Test]
        public void TryPass_FirstTouch_Passes()
        {
            var gate = new HordeFxGate(Interval);
            Assert.IsTrue(gate.TryPass(TerrainKind.Water, 0f));
        }

        [Test]
        public void TryPass_WithinTheInterval_IsRefused()
        {
            var gate = new HordeFxGate(Interval);
            gate.TryPass(TerrainKind.Water, 1f);
            Assert.IsFalse(gate.TryPass(TerrainKind.Water, 1f + Interval * 0.5f));
            Assert.IsTrue(gate.TryPass(TerrainKind.Water, 1f + Interval));
        }

        [Test]
        public void TryPass_AFloodOfTouches_PassesAboutOncePerInterval()
        {
            // 6 monsters a frame at 60 frames a second for 3 seconds: 1080 touches.
            var gate = new HordeFxGate(Interval);
            int passed = 0;
            for (int frame = 0; frame < 180; frame++)
                for (int m = 0; m < 6; m++)
                    if (gate.TryPass(TerrainKind.Water, frame / 60f)) passed++;
            Assert.LessOrEqual(passed, 11);
            Assert.GreaterOrEqual(passed, 9);
        }

        [Test]
        public void TryPass_KindsAreGatedApart()
        {
            var gate = new HordeFxGate(Interval);
            gate.TryPass(TerrainKind.Water, 0f);
            Assert.IsTrue(gate.TryPass(TerrainKind.Ice, 0f));
            Assert.IsTrue(gate.TryPass(TerrainKind.Ash, 0f));
        }

        [Test]
        public void Reset_OpensEveryKind()
        {
            var gate = new HordeFxGate(Interval);
            gate.TryPass(TerrainKind.Water, 5f);
            gate.Reset();
            Assert.IsTrue(gate.TryPass(TerrainKind.Water, 0f));
        }
    }
}
