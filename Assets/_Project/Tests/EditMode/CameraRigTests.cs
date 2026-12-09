using Hordebreak.Core;
using NUnit.Framework;
using UnityEngine;

namespace Hordebreak.Tests
{
    public sealed class CameraRigTests
    {
        private const float Aspect16By9 = 16f / 9f;
        /// <summary>The starter WaveConfig's nearest spawn distance (SurvivorContentBuilder).</summary>
        private const float StarterSpawnDistanceMin = 25f;

        [Test]
        public void Distance_FramesTheVisibleHeightAtTheFocus()
        {
            float distance = CameraRig.Distance(15f, 32f);
            float framed = 2f * distance * Mathf.Tan(16f * Mathf.Deg2Rad);
            Assert.AreEqual(15f, framed, 1e-3f);
        }

        [Test]
        public void Offset_SitsUpAndBehindTheFocus_AtTheDistance()
        {
            Vector3 offset = CameraRig.Offset(52f, 20f);
            Assert.Greater(offset.y, 0f);
            Assert.Less(offset.z, 0f, "The camera sits toward -z: +z is up the screen.");
            Assert.AreEqual(20f, offset.magnitude, 1e-3f);
            Assert.AreEqual(52f, Mathf.Atan2(offset.y, -offset.z) * Mathf.Rad2Deg, 1e-3f);
        }

        [Test]
        public void VisibleGroundRadius_DefaultRig_StaysInsideTheSpawnRing()
        {
            float distance = CameraRig.Distance(CameraRig.DefaultVisibleHeight, CameraRig.DefaultFieldOfView);
            float reach = CameraRig.VisibleGroundRadius(CameraRig.DefaultPitch, CameraRig.DefaultFieldOfView, Aspect16By9, distance);
            Assert.Less(reach, StarterSpawnDistanceMin, "Enemies must spawn where a 16:9 view cannot see them appear.");
            Assert.Greater(reach, CameraRig.DefaultVisibleHeight * 0.5f);
        }

        [Test]
        public void VisibleGroundRadius_ViewAtTheHorizon_IsInfinite()
        {
            Assert.IsTrue(float.IsPositiveInfinity(CameraRig.VisibleGroundRadius(10f, 40f, Aspect16By9, 20f)));
        }
    }
}
