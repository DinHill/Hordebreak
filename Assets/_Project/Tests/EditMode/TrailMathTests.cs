using Hordebreak.Core;
using NUnit.Framework;
using UnityEngine;

namespace Hordebreak.Tests
{
    /// <summary>Projectile trails: pieces dropped at fixed flight ages and placed from that moment, and the path history
    /// they look their position up in.</summary>
    public class TrailMathTests
    {
        private const int Seed = 4321;
        private const float Tolerance = 1e-4f;

        private static TrailMotion Motion(float scatter = 0f, float rise = 0f) => new TrailMotion
        {
            Spacing = 0.1f, Life = 0.35f, StartSize = 1f, EndSize = 0f, Scatter = scatter, Rise = rise, Height = 0.5f
        };

        [Test]
        public void PieceCount_CoversOnePieceLife_PlusTheNewest()
        {
            Assert.AreEqual(5, TrailMath.PieceCount(Motion()), "ceil(0.35 / 0.1) + 1");
            TrailMotion none = Motion();
            none.Spacing = 0f;
            Assert.AreEqual(0, TrailMath.PieceCount(none), "No spacing: no trail");
        }

        [Test]
        public void Pose_DropsAtFixedFlightAges_AndNeverBeforeLaunch()
        {
            TrailMotion motion = Motion();

            TrailPose newest = TrailMath.Pose(motion, 0, 0.37f, Seed);
            TrailPose older = TrailMath.Pose(motion, 2, 0.37f, Seed);
            Assert.IsTrue(newest.Visible);
            Assert.AreEqual(0.3f, newest.DropAge, Tolerance, "Newest piece: the last whole spacing");
            Assert.AreEqual(0.1f, older.DropAge, Tolerance, "Two drops back");
            Assert.IsFalse(TrailMath.Pose(motion, 1, 0.05f, Seed).Visible, "Nothing was dropped before age 0");
        }

        [Test]
        public void Pose_KeepsItsPlaceAsTheProjectileFliesOn()
        {
            TrailMotion motion = Motion(scatter: 0.4f);

            // The piece dropped at age 0.2 is k = 0 at age 0.25 and k = 1 at age 0.31: the same piece, same scatter direction.
            TrailPose early = TrailMath.Pose(motion, 0, 0.25f, Seed);
            TrailPose later = TrailMath.Pose(motion, 1, 0.31f, Seed);
            Assert.AreEqual(early.DropAge, later.DropAge, Tolerance);
            float a = Mathf.Atan2(early.Offset.z, early.Offset.x), b = Mathf.Atan2(later.Offset.z, later.Offset.x);
            Assert.AreEqual(a, b, 1e-3f, "Drifts the same way");
            Assert.Greater(new Vector2(later.Offset.x, later.Offset.z).magnitude, new Vector2(early.Offset.x, early.Offset.z).magnitude,
                "And further as it ages");
        }

        [Test]
        public void Pose_ShrinksAwayBeforeItsLifeEnds_ThenHides()
        {
            TrailMotion motion = Motion();
            motion.EndSize = 1f; // even a piece that keeps its size shrinks away at the end

            // The piece dropped at 0.2: three drops back at age 0.55, one drop back at 0.375.
            Assert.AreEqual(0f, TrailMath.Pose(motion, 3, 0.2f + motion.Life - 1e-5f, Seed).Size, 1e-3f, "Gone by the end of its life");
            Assert.Greater(TrailMath.Pose(motion, 1, 0.2f + motion.Life * 0.5f, Seed).Size, 0.5f, "Full-ish in the middle");
            Assert.IsFalse(TrailMath.Pose(motion, 4, 0.75f, Seed).Visible, "Older than its life");
        }

        [Test]
        public void Pose_Rises_AndASinkingPieceStopsAtTheGround()
        {
            // Ages sit between drop moments, so float rounding cannot change which piece is asked for.
            TrailPose up = TrailMath.Pose(Motion(rise: 2f), 0, 0.35f, Seed);
            TrailPose down = TrailMath.Pose(Motion(rise: -20f), 2, 0.35f, Seed);
            Assert.Greater(up.Offset.y, 0.5f, "Rose from its drop height");
            Assert.IsTrue(down.Visible);
            Assert.AreEqual(0f, down.Offset.y, Tolerance, "Never below the ground");
        }

        [Test]
        public void PathHistory_SamplesBetweenKeptPoints_AndClampsToItsEnds()
        {
            var path = new PathHistory(8, 0.1f);
            path.Reset(new Vector2(0f, 0f));
            for (int i = 1; i <= 5; i++) path.Record(i * 0.1f, new Vector2(i, 0f)); // one unit per tenth of a second

            Assert.AreEqual(2.5f, path.Sample(0.25f).x, Tolerance, "Halfway between two samples");
            Assert.AreEqual(5f, path.Sample(9f).x, Tolerance, "After the newest: the newest");
            Assert.AreEqual(0f, path.Sample(-1f).x, Tolerance, "Before launch: the launch point");
        }

        [Test]
        public void PathHistory_FollowsTheProjectileBetweenKeptSamples_AndForgetsTheOldest()
        {
            var path = new PathHistory(4, 0.1f);
            path.Reset(Vector2.zero);
            path.Record(0.02f, new Vector2(1f, 0f));
            path.Record(0.04f, new Vector2(2f, 0f)); // too soon to keep a new sample: the newest follows
            Assert.AreEqual(2f, path.Sample(0.04f).x, Tolerance);
            Assert.AreEqual(1f, path.Sample(0.02f).x, Tolerance, "Linear between launch (0 at 0) and newest (2 at 0.04)");

            for (int i = 1; i <= 10; i++) path.Record(0.04f + i * 0.1f, new Vector2(2f + i, 0f));
            Assert.LessOrEqual(path.Span, 0.1f * 4 + Tolerance, "Keeps about capacity x interval");
            Assert.AreEqual(12f, path.Sample(2f).x, Tolerance);
        }
    }
}
