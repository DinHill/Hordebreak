using Hordebreak.Core;
using NUnit.Framework;

namespace Hordebreak.Tests
{
    public sealed class SpawnRingTests
    {
        private const float Tolerance = 1e-4f;
        private const float ConfigMin = 25f;
        private const float ConfigMax = 29f;
        private const float ConfigDespawn = 45f;
        private const float Margin = 2f;
        // The starter camera's reach at 16:9 and at 32:9 (CameraRig.VisibleGroundRadius, 30 degrees, 15 units high: about 20 and 31).
        private const float Aspect16By9 = 16f / 9f;
        private const float Aspect32By9 = 32f / 9f;

        [Test]
        public void For_ViewInsideTheRing_KeepsTheConfiguredRing()
        {
            SpawnRing ring = SpawnRing.For(ConfigMin, ConfigMax, ConfigDespawn, visibleRadius: 10f, Margin);

            Assert.AreEqual(ConfigMin, ring.Min, Tolerance);
            Assert.AreEqual(ConfigMax, ring.Max, Tolerance);
            Assert.AreEqual(ConfigDespawn, ring.Despawn, Tolerance);
        }

        [Test]
        public void For_ViewPastTheRing_MovesTheRingOutPastTheView()
        {
            SpawnRing ring = SpawnRing.For(ConfigMin, ConfigMax, ConfigDespawn, visibleRadius: 30f, Margin);

            Assert.AreEqual(32f, ring.Min, Tolerance);
            Assert.AreEqual(36f, ring.Max, Tolerance, "The ring keeps its width.");
            Assert.AreEqual(52f, ring.Despawn, Tolerance, "Stragglers keep their gap past the ring.");
        }

        [Test]
        public void For_UltrawideDefaultCamera_SpawnsOutOfSight()
        {
            float reach = CameraRig.VisibleGroundRadius(CameraRig.DefaultPitch, CameraRig.DefaultViewHeight, Aspect32By9);

            SpawnRing ring = SpawnRing.For(ConfigMin, ConfigMax, ConfigDespawn, reach, Margin);

            Assert.Greater(ring.Min, reach, "A 32:9 screen must not see enemies appear.");
        }

        [Test]
        public void For_StandardDefaultCamera_KeepsTheConfiguredRing()
        {
            float reach = CameraRig.VisibleGroundRadius(CameraRig.DefaultPitch, CameraRig.DefaultViewHeight, Aspect16By9);

            SpawnRing ring = SpawnRing.For(ConfigMin, ConfigMax, ConfigDespawn, reach, Margin);

            Assert.AreEqual(ConfigMin, ring.Min, Tolerance, "A 16:9 screen plays on the wave table's own ring.");
        }

        [Test]
        public void For_InvertedConfig_StaysOrdered()
        {
            SpawnRing ring = SpawnRing.For(20f, 15f, 10f, visibleRadius: 0f, Margin);

            Assert.LessOrEqual(ring.Min, ring.Max);
            Assert.LessOrEqual(ring.Max, ring.Despawn);
        }
    }
}
