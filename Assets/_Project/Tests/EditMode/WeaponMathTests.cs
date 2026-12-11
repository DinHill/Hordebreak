using Hordebreak.Core;
using NUnit.Framework;
using UnityEngine;

namespace Hordebreak.Tests
{
    public sealed class WeaponMathTests
    {
        private const float Tolerance = 1e-3f;

        [Test]
        public void FanOffset_SpreadsShotsEvenlyAroundCentre()
        {
            Assert.AreEqual(0f, WeaponMath.FanOffset(0, 1, 60f), Tolerance, "One shot flies straight.");
            Assert.AreEqual(-30f, WeaponMath.FanOffset(0, 3, 60f), Tolerance);
            Assert.AreEqual(0f, WeaponMath.FanOffset(1, 3, 60f), Tolerance);
            Assert.AreEqual(30f, WeaponMath.FanOffset(2, 3, 60f), Tolerance);
        }

        [Test]
        public void OrbitPoint_SitsAtRadiusAndAngle()
        {
            Vector2 p = WeaponMath.OrbitPoint(new Vector2(1f, 1f), 2f, 90f);

            Assert.AreEqual(1f, p.x, Tolerance);
            Assert.AreEqual(3f, p.y, Tolerance);
        }

        [Test]
        public void OrbitDegreesPerSecond_MatchesTangentialSpeed()
        {
            // 2π·r units per turn: at speed 2π·r per second it turns once a second.
            float r = 2f;
            Assert.AreEqual(360f, WeaponMath.OrbitDegreesPerSecond(2f * Mathf.PI * r, r), 0.01f);
            Assert.AreEqual(0f, WeaponMath.OrbitDegreesPerSecond(5f, 0f), "No radius, no spin.");
        }

        [Test]
        public void Steer_TurnsAtMostMaxTurnAndKeepsSpeed()
        {
            var velocity = new Vector2(10f, 0f);

            Vector2 turned = WeaponMath.Steer(velocity, Vector2.up, 30f);

            Assert.AreEqual(10f, turned.magnitude, Tolerance, "Speed is kept.");
            Assert.AreEqual(30f, Vector2.SignedAngle(velocity, turned), 0.01f, "Turns 30 of the 90 degrees, toward the target.");
        }

        [Test]
        public void Steer_SmallTurn_PointsStraightAtTarget()
        {
            Vector2 turned = WeaponMath.Steer(new Vector2(1f, 0f), new Vector2(1f, -0.1f), 45f);

            Assert.AreEqual(0f, Vector2.Angle(turned, new Vector2(1f, -0.1f)), 0.01f);
        }

        [Test]
        public void Steer_NoTarget_LeavesVelocity()
        {
            var velocity = new Vector2(3f, 4f);

            Assert.AreEqual(velocity, WeaponMath.Steer(velocity, Vector2.zero, 90f));
        }

        [Test]
        public void InArc_HitsInFrontWithinReach_MissesBehindAndFar()
        {
            Vector2 origin = Vector2.zero;
            const float facing = 0f, arc = 90f, reach = 3f, r = 0.4f;

            Assert.IsTrue(WeaponMath.InArc(origin, facing, arc, reach, new Vector2(2f, 0.5f), r), "Ahead, in reach.");
            Assert.IsFalse(WeaponMath.InArc(origin, facing, arc, reach, new Vector2(-2f, 0f), r), "Behind.");
            Assert.IsFalse(WeaponMath.InArc(origin, facing, arc, reach, new Vector2(4f, 0f), r), "Out of reach.");
            Assert.IsTrue(WeaponMath.InArc(origin, facing, arc, reach, new Vector2(0.1f, -0.2f), r), "Standing on the player.");
        }

        [Test]
        public void InArc_EdgeOfArc_CountsTheEnemyWidth()
        {
            // 50 degrees off a 90-degree arc (45 each side) misses a point, but a 0.4 circle 2 away reaches back in.
            Vector2 at50 = WeaponMath.OrbitPoint(Vector2.zero, 2f, 50f);

            Assert.IsFalse(WeaponMath.InArc(Vector2.zero, 0f, 90f, 3f, at50, 0f));
            Assert.IsTrue(WeaponMath.InArc(Vector2.zero, 0f, 90f, 3f, at50, 0.4f));
        }

        [Test]
        public void TicksDue_FiresAtOnceThenEveryInterval()
        {
            float timer = 0f;

            Assert.AreEqual(1, WeaponMath.TicksDue(ref timer, 0.01f, 0.5f), "The first tick is due at once.");
            Assert.AreEqual(0, WeaponMath.TicksDue(ref timer, 0.3f, 0.5f));
            Assert.AreEqual(1, WeaponMath.TicksDue(ref timer, 0.3f, 0.5f));
            Assert.AreEqual(2, WeaponMath.TicksDue(ref timer, 1.0f, 0.5f), "A long frame catches up.");
            Assert.AreEqual(0, WeaponMath.TicksDue(ref timer, 1f, 0f), "No interval, no ticks.");
        }

        [Test]
        public void ScaleToRadius_FitsSheetToCircle()
        {
            Assert.AreEqual(1f, WeaponMath.ScaleToRadius(2f, 4f), Tolerance);
            Assert.AreEqual(2f, WeaponMath.ScaleToRadius(4f, 4f), Tolerance);
            Assert.AreEqual(1f, WeaponMath.ScaleToRadius(2f, 0f), Tolerance, "No sheet width: scale 1.");
        }
    }
}
