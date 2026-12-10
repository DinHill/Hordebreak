using Hordebreak.Core;
using NUnit.Framework;
using UnityEngine;

namespace Hordebreak.Tests
{
    /// <summary>The voxel effects' motion: bursts, rings, columns and sweeps placed from a seed and an age alone.</summary>
    public class EffectMathTests
    {
        private const int Seed = 1234;
        private const float Tolerance = 1e-4f;

        private static EffectMotion Burst(float spread = EffectMath.FullCircle, float gravity = 0f, float lift = 0f) => new EffectMotion
        {
            Kind = EffectMotionKind.Burst, Count = 8, Duration = 1f, SpeedMin = 2f, SpeedMax = 4f, Spread = spread,
            Gravity = gravity, Lift = lift, StartSize = 1f, EndSize = 0f, Height = 0.5f
        };

        private static float GroundAngle(Vector3 offset) => Mathf.Atan2(offset.z, offset.x) * Mathf.Rad2Deg;

        [Test]
        public void Pose_BeforeItsDelayOrAfterItsEnd_IsHidden()
        {
            EffectMotion motion = Burst();
            motion.Delay = 0.2f;

            Assert.IsFalse(EffectMath.Pose(motion, 0, Seed, 0.1f, 0f).Visible, "Before the delay");
            Assert.IsTrue(EffectMath.Pose(motion, 0, Seed, 0.5f, 0f).Visible, "While it plays");
            Assert.IsFalse(EffectMath.Pose(motion, 0, Seed, 1.3f, 0f).Visible, "After delay + duration");
            Assert.IsFalse(EffectMath.Pose(motion, motion.Count, Seed, 0.5f, 0f).Visible, "A piece past the count");
            Assert.AreEqual(1.2f, EffectMath.End(motion), Tolerance);
        }

        [Test]
        public void Burst_SameSeed_PlaysTheSame_AndAnotherSeedDiffers()
        {
            EffectMotion motion = Burst();

            EffectPose a = EffectMath.Pose(motion, 3, Seed, 0.4f, 0f);
            EffectPose b = EffectMath.Pose(motion, 3, Seed, 0.4f, 0f);
            EffectPose c = EffectMath.Pose(motion, 3, Seed + 1, 0.4f, 0f);

            Assert.AreEqual(a.Offset, b.Offset);
            Assert.AreNotEqual(a.Offset, c.Offset);
        }

        [Test]
        public void Burst_PiecesFlyOutward_AndShrinkToTheEndSize()
        {
            EffectMotion motion = Burst();

            for (int i = 0; i < motion.Count; i++)
            {
                EffectPose early = EffectMath.Pose(motion, i, Seed, 0.1f, 0f);
                EffectPose late = EffectMath.Pose(motion, i, Seed, 0.9f, 0f);
                EffectPose end = EffectMath.Pose(motion, i, Seed, 1f, 0f);
                float earlyReach = new Vector2(early.Offset.x, early.Offset.z).magnitude;
                float lateReach = new Vector2(late.Offset.x, late.Offset.z).magnitude;
                Assert.Greater(lateReach, earlyReach, $"Piece {i} moves outward.");
                Assert.Less(late.Scale.x, early.Scale.x, $"Piece {i} shrinks.");
                Assert.AreEqual(0f, end.Scale.x, Tolerance, $"Piece {i} ends at the end size.");
            }
        }

        [Test]
        public void Burst_UnderGravity_PiecesLandAndNeverSink()
        {
            EffectMotion motion = Burst(gravity: 30f, lift: 2f);

            for (int i = 0; i < motion.Count; i++)
                Assert.AreEqual(0f, EffectMath.Pose(motion, i, Seed, 0.95f, 0f).Offset.y, Tolerance, $"Piece {i} rests on the ground.");
        }

        [Test]
        public void Burst_InACone_StaysInsideTheSpreadRoundTheDirection()
        {
            const float direction = 90f, spread = 60f;
            EffectMotion motion = Burst(spread);
            float allowed = spread * 0.5f + spread / motion.Count * 0.5f; // the cone plus each piece's jitter

            for (int i = 0; i < motion.Count; i++)
            {
                float angle = GroundAngle(EffectMath.Pose(motion, i, Seed, 0.5f, direction).Offset);
                Assert.LessOrEqual(Mathf.Abs(Mathf.DeltaAngle(direction, angle)), allowed, $"Piece {i} at {angle} degrees");
            }
        }

        [Test]
        public void Burst_AllRound_PutsPiecesInEveryQuarter()
        {
            EffectMotion motion = Burst();
            var quarters = new bool[4];

            for (int i = 0; i < motion.Count; i++)
            {
                float angle = Mathf.Repeat(GroundAngle(EffectMath.Pose(motion, i, Seed, 0.5f, 0f).Offset), 360f);
                quarters[Mathf.Min(3, (int)(angle / 90f))] = true;
            }

            CollectionAssert.DoesNotContain(quarters, false);
        }

        [Test]
        public void Ring_SpreadsFromItsStartReachToItsEndReach()
        {
            var motion = new EffectMotion
            {
                Kind = EffectMotionKind.Ring, Count = 1, Duration = 0.5f, StartReach = 0.5f, EndReach = 3f, StartSize = 1f, EndSize = 0f
            };

            EffectPose start = EffectMath.Pose(motion, 0, Seed, 0f, 0f);
            EffectPose end = EffectMath.Pose(motion, 0, Seed, 0.5f, 0f);

            Assert.AreEqual(0.5f, start.Scale.x, Tolerance);
            Assert.AreEqual(0.5f, start.Scale.z, Tolerance);
            Assert.AreEqual(3f, end.Scale.x, Tolerance);
            Assert.AreEqual(0f, end.Scale.y, Tolerance, "Thins away as it spreads.");
            Assert.AreEqual(Vector3.zero, new Vector3(end.Offset.x, 0f, end.Offset.z), "Stays centred.");
        }

        [Test]
        public void Column_StandsAsTallAsItsReach()
        {
            var motion = new EffectMotion
            {
                Kind = EffectMotionKind.Column, Count = 1, Duration = 1f, StartReach = 0f, EndReach = 6f, StartSize = 2f, EndSize = 2f
            };

            EffectPose end = EffectMath.Pose(motion, 0, Seed, 1f, 0f);

            Assert.AreEqual(6f, end.Scale.y, Tolerance);
            Assert.AreEqual(2f, end.Scale.x, Tolerance);
        }

        [Test]
        public void Sweep_SwingsAcrossTheSpread_AtTheReach()
        {
            const float direction = 30f, spread = 120f, reach = 2f;
            var motion = new EffectMotion
            {
                Kind = EffectMotionKind.Sweep, Count = 1, Duration = 0.3f, Spread = spread, StartReach = reach, EndReach = reach,
                StartSize = 1f, EndSize = 1f
            };

            EffectPose start = EffectMath.Pose(motion, 0, Seed, 0f, direction);
            EffectPose end = EffectMath.Pose(motion, 0, Seed, 0.3f, direction);

            Assert.AreEqual(direction - spread * 0.5f, GroundAngle(start.Offset), 0.01f, "Starts at the near edge.");
            Assert.AreEqual(direction + spread * 0.5f, GroundAngle(end.Offset), 0.01f, "Ends at the far edge.");
            Assert.AreEqual(reach, new Vector2(end.Offset.x, end.Offset.z).magnitude, Tolerance);
        }

        [Test]
        public void Hash01_IsRepeatable_AndStaysInZeroToOne()
        {
            for (int i = 0; i < 200; i++)
            {
                float h = EffectMath.Hash01(Seed, i, 7);
                Assert.AreEqual(h, EffectMath.Hash01(Seed, i, 7));
                Assert.GreaterOrEqual(h, 0f);
                Assert.Less(h, 1f);
            }
        }
    }
}
