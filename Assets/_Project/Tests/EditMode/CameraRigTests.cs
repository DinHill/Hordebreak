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
        private const float Tolerance = 1e-4f;

        [Test]
        public void Offset_SitsBackAlongTheView_AtTheDistance()
        {
            Vector3 offset = CameraRig.Offset(30f, 45f, 20f);
            Vector3 forward = CameraRig.Rotation(30f, 45f) * Vector3.forward;

            Assert.AreEqual(20f, offset.magnitude, 1e-3f);
            Assert.Greater(offset.y, 0f, "The camera sits above the ground.");
            Assert.AreEqual(-1f, Vector3.Dot(offset.normalized, forward), Tolerance, "It looks straight at the focus.");
            Assert.AreEqual(30f, Mathf.Asin(offset.y / offset.magnitude) * Mathf.Rad2Deg, 1e-3f);
        }

        [Test]
        public void ScreenToGround_NoYaw_IsUnchanged()
        {
            Vector2 move = CameraRig.ScreenToGround(new Vector2(0.6f, -0.8f), 0f);

            Assert.AreEqual(0.6f, move.x, Tolerance);
            Assert.AreEqual(-0.8f, move.y, Tolerance);
        }

        [Test]
        public void ScreenToGround_Up_FollowsTheCameraOnTheGround()
        {
            Vector3 forward = CameraRig.Rotation(CameraRig.DefaultPitch, CameraRig.DefaultYaw) * Vector3.forward;
            Vector2 flat = new Vector2(forward.x, forward.z).normalized;

            Vector2 up = CameraRig.ScreenToGround(Vector2.up, CameraRig.DefaultYaw);

            Assert.AreEqual(flat.x, up.x, Tolerance);
            Assert.AreEqual(flat.y, up.y, Tolerance);
        }

        [Test]
        public void ScreenToGround_Right_FollowsTheCameraRight()
        {
            Vector3 right = CameraRig.Rotation(CameraRig.DefaultPitch, CameraRig.DefaultYaw) * Vector3.right;

            Vector2 move = CameraRig.ScreenToGround(Vector2.right, CameraRig.DefaultYaw);

            Assert.AreEqual(right.x, move.x, Tolerance);
            Assert.AreEqual(right.z, move.y, Tolerance);
            Assert.AreEqual(1f, move.magnitude, Tolerance);
        }

        [Test]
        public void VisibleGroundRadius_DefaultRig_StaysInsideTheSpawnRing()
        {
            float reach = CameraRig.VisibleGroundRadius(CameraRig.DefaultPitch, CameraRig.DefaultViewHeight, Aspect16By9);

            Assert.Less(reach, StarterSpawnDistanceMin, "Enemies must spawn where a 16:9 view cannot see them appear.");
            Assert.Greater(reach, CameraRig.DefaultViewHeight * 0.5f);
        }

        [Test]
        public void VisibleGroundRadius_StraightDown_IsTheViewsHalfDiagonal()
        {
            float reach = CameraRig.VisibleGroundRadius(90f, 10f, 2f);

            Assert.AreEqual(Mathf.Sqrt(10f * 10f + 5f * 5f), reach, 1e-3f);
        }
    }
}
