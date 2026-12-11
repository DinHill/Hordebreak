using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>
    /// The geometry and timing behind the weapons, kept apart from the services so tests cover it without a scene.
    /// Angles are in degrees on the ground plane, counter-clockwise from +x (as <c>GroundPlane.Angle</c>).
    /// Design: design/game-brief.md, "Weapons".
    /// </summary>
    public static class WeaponMath
    {
        /// <summary>The angle offset of shot <paramref name="index"/> of <paramref name="count"/> fanned evenly across <paramref name="spread"/> degrees, centred on 0.</summary>
        public static float FanOffset(int index, int count, float spread) =>
            count <= 1 ? 0f : -spread * 0.5f + spread * index / (count - 1);

        /// <summary>The point <paramref name="radius"/> from <paramref name="center"/> at <paramref name="angle"/>.</summary>
        public static Vector2 OrbitPoint(Vector2 center, float radius, float angle)
        {
            float r = angle * Mathf.Deg2Rad;
            return center + new Vector2(Mathf.Cos(r), Mathf.Sin(r)) * radius;
        }

        /// <summary>Degrees per second an orbit turns for a point moving <paramref name="speed"/> units per second at <paramref name="radius"/>.</summary>
        public static float OrbitDegreesPerSecond(float speed, float radius) =>
            radius > 1e-4f ? speed / radius * Mathf.Rad2Deg : 0f;

        /// <summary>
        /// Turns <paramref name="velocity"/> toward <paramref name="toTarget"/> by at most <paramref name="maxTurn"/> degrees,
        /// keeping its speed. A zero target direction leaves it unchanged.
        /// </summary>
        public static Vector2 Steer(Vector2 velocity, Vector2 toTarget, float maxTurn)
        {
            if (toTarget.sqrMagnitude < 1e-8f || velocity.sqrMagnitude < 1e-8f || maxTurn <= 0f) return velocity;
            float turn = Mathf.Clamp(Vector2.SignedAngle(velocity, toTarget), -maxTurn, maxTurn);
            float r = turn * Mathf.Deg2Rad;
            float cos = Mathf.Cos(r), sin = Mathf.Sin(r);
            return new Vector2(velocity.x * cos - velocity.y * sin, velocity.x * sin + velocity.y * cos);
        }

        /// <summary>
        /// Whether a circle at <paramref name="point"/> with <paramref name="pointRadius"/> is touched by a sweep from
        /// <paramref name="origin"/>: within <paramref name="reach"/> (plus the radius), and inside the
        /// <paramref name="arc"/> degrees centred on <paramref name="facing"/>. A circle over the origin always counts.
        /// </summary>
        public static bool InArc(Vector2 origin, float facing, float arc, float reach, Vector2 point, float pointRadius)
        {
            Vector2 to = point - origin;
            float limit = reach + pointRadius;
            float distSq = to.sqrMagnitude;
            if (distSq > limit * limit) return false;
            if (arc >= 360f || distSq <= pointRadius * pointRadius) return true;
            float dist = Mathf.Sqrt(distSq);
            // The circle's own width widens the arc a little, so an enemy half inside the edge is hit.
            float slack = Mathf.Asin(Mathf.Clamp01(pointRadius / dist)) * Mathf.Rad2Deg;
            float off = Mathf.Abs(Mathf.DeltaAngle(facing, Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg));
            return off <= arc * 0.5f + slack;
        }

        /// <summary>
        /// Advances a repeating timer by <paramref name="deltaTime"/> and returns how many times it went off (0 or more):
        /// a zone that hurts every <paramref name="interval"/> seconds. The first tick is due at once (timer starts at 0).
        /// </summary>
        public static int TicksDue(ref float timer, float deltaTime, float interval)
        {
            if (interval <= 0f) return 0;
            timer -= deltaTime;
            int ticks = 0;
            while (timer <= 0f)
            {
                timer += interval;
                ticks++;
            }
            return ticks;
        }

        /// <summary>The sprite scale that draws a sheet <paramref name="sheetWorldWidth"/> units wide as a circle of <paramref name="radius"/>.</summary>
        public static float ScaleToRadius(float radius, float sheetWorldWidth) =>
            sheetWorldWidth > 1e-4f ? Mathf.Max(0.25f, radius * 2f / sheetWorldWidth) : 1f;
    }
}
