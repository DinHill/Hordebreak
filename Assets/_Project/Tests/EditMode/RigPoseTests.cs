using System.Collections.Generic;
using Hordebreak.Core;
using NUnit.Framework;
using UnityEngine;

namespace Hordebreak.Tests
{
    /// <summary>The voxel characters' animation maths (GDD, "Look": full 3D, 0.0.4).</summary>
    public sealed class RigPoseTests
    {
        private const float Tolerance = 1e-4f;
        private readonly Matrix4x4[] mesh = new Matrix4x4[4];
        private readonly Matrix4x4[] scratch = new Matrix4x4[4];

        private static Vector3 Origin(Matrix4x4 m) => m.MultiplyPoint3x4(Vector3.zero);

        [Test]
        public void NoMotion_PutsEachMeshAtItsJointPlusOffset_DownTheChain()
        {
            var joints = new[]
            {
                new RigJoint(-1, new Vector3(0f, 1f, 0f), Vector3.zero),
                new RigJoint(0, new Vector3(0.5f, 0.5f, 0f), new Vector3(0f, -0.4f, 0f)),
            };

            RigPose.Evaluate(joints, 3f, 1f, mesh, scratch);

            Assert.That(Vector3.Distance(new Vector3(0f, 1f, 0f), Origin(mesh[0])), Is.LessThan(Tolerance));
            Assert.That(Vector3.Distance(new Vector3(0.5f, 1.1f, 0f), Origin(mesh[1])), Is.LessThan(Tolerance));
        }

        [Test]
        public void ChildFollowsItsParentsSwing()
        {
            // An arm pitched 90 degrees at the shoulder: the hand, hanging 1 below, swings to point along the axis.
            var swing = new List<RigMotion> { new RigMotion(RigChannel.Pitch, 90f, 0f, 0.25f) };
            var joints = new[]
            {
                new RigJoint(-1, Vector3.zero, Vector3.zero, swing),
                new RigJoint(0, new Vector3(0f, -1f, 0f), Vector3.zero),
            };

            RigPose.Evaluate(joints, 0f, 0f, mesh, scratch);

            Vector3 hand = Origin(mesh[1]);
            Assert.AreEqual(0f, hand.y, Tolerance);
            Assert.AreEqual(1f, Mathf.Abs(hand.z), Tolerance, "A quarter turn about x puts the hand level, in front or behind.");
        }

        [Test]
        public void MovingGate_StandingStill_HoldsTheRestPose()
        {
            var stride = new List<RigMotion> { new RigMotion(RigChannel.Lift, 0.5f, 2f, 0.25f, RigGate.Moving) };
            var joints = new[] { new RigJoint(-1, Vector3.zero, Vector3.zero, stride) };

            RigPose.Evaluate(joints, 0f, 0f, mesh, scratch);
            float standing = Origin(mesh[0]).y;
            RigPose.Evaluate(joints, 0f, 1f, mesh, scratch);
            float running = Origin(mesh[0]).y;

            Assert.AreEqual(0f, standing, Tolerance);
            Assert.AreEqual(0.5f, running, Tolerance);
        }

        [Test]
        public void IdleGate_FadesOutAsItRuns()
        {
            var motion = new RigMotion(RigChannel.Lift, 1f, 0f, 0.25f, RigGate.Idle);
            Assert.AreEqual(1f, motion.Evaluate(0f, 0f), Tolerance);
            Assert.AreEqual(0.5f, motion.Evaluate(0f, 0.5f), Tolerance);
            Assert.AreEqual(0f, motion.Evaluate(0f, 1f), Tolerance);
        }

        [Test]
        public void Rectified_NeverGoesNegative()
        {
            var bob = new RigMotion(RigChannel.Lift, 1f, 1.5f, 0f, RigGate.Always, rectify: true);
            for (float t = 0f; t < 2f; t += 0.037f) Assert.GreaterOrEqual(bob.Evaluate(t, 1f), 0f);
        }

        [Test]
        public void Spin_TurnsSteadilyWithTime()
        {
            var spin = new RigMotion(RigChannel.Spin, 90f, 0f);
            Assert.AreEqual(0f, spin.Evaluate(0f, 1f), Tolerance);
            Assert.AreEqual(180f, spin.Evaluate(2f, 1f), Tolerance);
        }

        [Test]
        public void SquashScale_KeepsTheVolume()
        {
            foreach (float amount in new[] { -0.4f, -0.1f, 0f, 0.2f, 0.6f })
            {
                Vector3 s = RigPose.SquashScale(amount);
                Assert.AreEqual(1f, s.x * s.y * s.z, 1e-3f, $"amount {amount}");
            }
        }

        [Test]
        public void ParentAfterChild_IsRefused()
        {
            var joints = new[] { new RigJoint(1, Vector3.zero, Vector3.zero), new RigJoint(-1, Vector3.zero, Vector3.zero) };
            Assert.Throws<System.ArgumentException>(() => RigPose.Evaluate(joints, 0f, 0f, mesh, scratch));
        }

        [Test]
        public void YawToward_TurnsTheFrontToTheDirection()
        {
            // The rig's front is -z (toward the camera). Turned by YawToward(d), it should point along d on the ground.
            foreach (Vector2 d in new[] { Vector2.down, Vector2.up, Vector2.right, Vector2.left, new Vector2(1f, 1f).normalized })
            {
                Vector3 front = Quaternion.Euler(0f, RigPose.YawToward(d), 0f) * Vector3.back;
                Assert.AreEqual(d.x, front.x, Tolerance, $"x for {d}");
                Assert.AreEqual(d.y, front.z, Tolerance, $"z for {d}");
            }
            Assert.AreEqual(0f, RigPose.YawToward(Vector2.zero), Tolerance, "No direction faces the camera.");
        }
    }
}
