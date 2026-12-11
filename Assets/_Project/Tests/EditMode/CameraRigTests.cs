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

        [Test]
        public void ScreenAngle_StraightDown_MatchesTheGroundAngle()
        {
            Quaternion down = CameraRig.Rotation(90f, 0f);

            float angle = CameraRig.ScreenAngle(new Vector2(0f, 1f), down * Vector3.right, down * Vector3.up);

            Assert.AreEqual(90f, angle, 1e-3f, "Up the ground (+z) is up the screen from straight above.");
        }

        [Test]
        public void ScreenAngle_Isometric_GroundRightOfTheCameraIsScreenRight()
        {
            Quaternion view = CameraRig.Rotation(CameraRig.DefaultPitch, CameraRig.DefaultYaw);
            Vector3 right = view * Vector3.right;

            float angle = CameraRig.ScreenAngle(new Vector2(right.x, right.z), right, view * Vector3.up);

            Assert.AreEqual(0f, angle, 1e-3f);
        }

        [Test]
        public void ScreenAngle_Isometric_AwayFromTheCameraIsStraightUp()
        {
            Quaternion view = CameraRig.Rotation(CameraRig.DefaultPitch, CameraRig.DefaultYaw);
            Vector2 away = CameraRig.ScreenToGround(Vector2.up, CameraRig.DefaultYaw);

            float angle = CameraRig.ScreenAngle(away, view * Vector3.right, view * Vector3.up);

            Assert.AreEqual(90f, angle, 1e-3f);
        }

        [Test]
        public void ScreenAngle_Isometric_SquashesTheDiagonal()
        {
            Quaternion view = CameraRig.Rotation(CameraRig.DefaultPitch, CameraRig.DefaultYaw);
            Vector2 diagonal = CameraRig.ScreenToGround(new Vector2(1f, 1f).normalized, CameraRig.DefaultYaw);

            float angle = CameraRig.ScreenAngle(diagonal, view * Vector3.right, view * Vector3.up);

            // Up the screen is foreshortened by sin(pitch) = 0.5: atan(0.5) = 26.57 degrees, not 45.
            Assert.AreEqual(26.565f, angle, 1e-2f);
        }

        [Test]
        public void GroundYaw_Isometric_IsMinus45()
        {
            Quaternion view = CameraRig.Rotation(CameraRig.DefaultPitch, CameraRig.DefaultYaw);

            Assert.AreEqual(-45f, CameraRig.GroundYaw(view * Vector3.right), 1e-3f);
        }

        [Test]
        public void ViewStretch_Isometric_IsTwo()
        {
            Quaternion view = CameraRig.Rotation(CameraRig.DefaultPitch, CameraRig.DefaultYaw);

            Assert.AreEqual(2f, CameraRig.ViewStretch(view * Vector3.forward), 1e-3f, "1 / sin(30 degrees).");
        }

        [Test]
        public void ViewStretch_StraightDown_IsOne()
        {
            Assert.AreEqual(1f, CameraRig.ViewStretch(Vector3.down), 1e-5f);
        }

        [Test]
        public void ViewStretch_LevelCamera_IsCapped()
        {
            float stretch = CameraRig.ViewStretch(Vector3.forward);

            Assert.IsFalse(float.IsInfinity(stretch));
            Assert.AreEqual(20f, stretch, 1e-3f);
        }

        [Test]
        public void ScreenAngle_ZeroDirection_IsZero()
        {
            Assert.AreEqual(0f, CameraRig.ScreenAngle(Vector2.zero, Vector3.right, Vector3.up));
        }
    }
}
