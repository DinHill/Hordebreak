using System;
using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>
    /// How one layer of a projectile's trail behaves: a piece is dropped every <see cref="Spacing"/> seconds where the
    /// projectile is, then lingers there for <see cref="Life"/> seconds, drifting, rising or falling, turning and shrinking.
    /// Values in world units, seconds and degrees.
    /// </summary>
    [Serializable]
    public struct TrailMotion
    {
        /// <summary>Seconds of flight between two pieces.</summary>
        public float Spacing;
        /// <summary>Seconds a piece lasts once dropped.</summary>
        public float Life;
        /// <summary>A piece's size (its model's scale) when dropped and when it ends.</summary>
        public float StartSize;
        public float EndSize;
        /// <summary>How far (units) a piece drifts off the path over its life, in a direction of its own.</summary>
        public float Scatter;
        /// <summary>Units per second a piece rises; negative sinks it (it stops at the ground).</summary>
        public float Rise;
        /// <summary>Degrees per second a piece tumbles, either way.</summary>
        public float Spin;
        /// <summary>Height (units) above the ground a piece is dropped at.</summary>
        public float Height;
    }

    /// <summary>Where one trail piece is: the flight age it was dropped at, and its offset, turn and size from there.</summary>
    public struct TrailPose
    {
        public bool Visible;
        /// <summary>The projectile's age (seconds of flight) when this piece was dropped: look up its path there.</summary>
        public float DropAge;
        /// <summary>From the path point on the ground, in world axes (y up).</summary>
        public Vector3 Offset;
        public Quaternion Rotation;
        public float Size;
    }

    /// <summary>
    /// A projectile's trail without per-piece state: pieces are dropped at fixed flight ages (every Spacing seconds), so
    /// piece k of a projectile aged <c>age</c> was dropped at the k-th such moment back, and everything about it follows
    /// from that moment, the layer's numbers and the projectile's seed. Pieces stay where they were dropped as the
    /// projectile flies on. Pure: EditMode tests cover it.
    /// <code>
    /// for (int k = 0; k &lt; TrailMath.PieceCount(motion); k++)
    /// {
    ///     TrailPose pose = TrailMath.Pose(motion, k, projectile.Age, projectile.Seed);
    ///     if (pose.Visible) batch.Add(Matrix4x4.TRS(GroundPlane.ToWorld(path.Sample(pose.DropAge), 0f) + pose.Offset, ...));
    /// }
    /// </code>
    /// </summary>
    public static class TrailMath
    {
        /// <summary>1 / the share of a piece's life it spends shrinking away at the end.</summary>
        public const float TailOff = 4f;

        /// <summary>Pieces alive at most at once: enough to cover one piece's life, plus the one being dropped.</summary>
        public static int PieceCount(in TrailMotion motion)
        {
            if (motion.Spacing <= 0f || motion.Life <= 0f) return 0;
            return Mathf.CeilToInt(motion.Life / motion.Spacing) + 1;
        }

        /// <summary>Trail piece <paramref name="k"/> (0 = the newest) of a projectile that has flown <paramref name="age"/> seconds.</summary>
        public static TrailPose Pose(in TrailMotion motion, int k, float age, int seed)
        {
            var hidden = new TrailPose { Visible = false, Rotation = Quaternion.identity };
            if (motion.Spacing <= 0f || motion.Life <= 0f || k < 0 || age < 0f) return hidden;

            int newest = Mathf.FloorToInt(age / motion.Spacing);
            int drop = newest - k;                       // the drop's number: a fixed moment of this projectile's flight
            if (drop < 0) return hidden;
            float dropAge = drop * motion.Spacing;
            float t = age - dropAge;
            if (t > motion.Life) return hidden;

            float u = t / motion.Life;
            float r1 = EffectMath.Hash01(seed, drop, 11), r2 = EffectMath.Hash01(seed, drop, 12), r3 = EffectMath.Hash01(seed, drop, 13);
            float angle = r1 * Mathf.PI * 2f;
            float spread = motion.Scatter * EffectMath.EaseOut(u) * (0.4f + 0.6f * r2);
            float y = Mathf.Max(0f, motion.Height + motion.Rise * t * (0.6f + 0.8f * r3));
            float tumble = motion.Spin * t * (r3 < 0.5f ? -1f : 1f);
            return new TrailPose
            {
                Visible = true,
                DropAge = dropAge,
                Offset = new Vector3(Mathf.Cos(angle) * spread, y, Mathf.Sin(angle) * spread),
                Rotation = Quaternion.Euler(tumble, r1 * 360f, tumble * 0.7f),
                // Whatever the end size, a piece shrinks away over the last quarter of its life rather than popping off.
                Size = Mathf.Lerp(motion.StartSize, motion.EndSize, u) * (0.75f + 0.5f * r2) * Mathf.Min(1f, (1f - u) * TailOff)
            };
        }
    }

    /// <summary>
    /// Where a projectile has been: a ring of (flight age, ground position) samples, one every <see cref="Interval"/>
    /// seconds, so its trail can find the point it was at a moment ago. Allocates only in the constructor (projectiles
    /// are pooled and filled before play). Single-thread only.
    /// <code>
    /// path.Reset(launchPosition);                // at launch, age 0
    /// path.Record(projectile.Age, projectile.Position);   // each tick after it moves
    /// Vector2 there = path.Sample(age - 0.1f);    // where it was a tenth of a second ago
    /// </code>
    /// </summary>
    public sealed class PathHistory
    {
        private readonly float[] ages;
        private readonly Vector2[] points;
        private int head;     // index of the newest sample
        private int count;

        /// <param name="capacity">Samples kept: capacity x interval is how far back it remembers.</param>
        /// <param name="interval">Seconds between kept samples.</param>
        public PathHistory(int capacity, float interval)
        {
            ages = new float[Mathf.Max(2, capacity)];
            points = new Vector2[ages.Length];
            Interval = Mathf.Max(0.001f, interval);
        }

        public float Interval { get; }

        /// <summary>Seconds back the oldest kept sample is from the newest.</summary>
        public float Span => count < 2 ? 0f : ages[head] - ages[(head - count + 1 + ages.Length) % ages.Length];

        /// <summary>Starts a new flight at age 0 at <paramref name="position"/>.</summary>
        public void Reset(Vector2 position)
        {
            head = 0;
            count = 1;
            ages[0] = 0f;
            points[0] = position;
        }

        /// <summary>
        /// Notes the projectile at <paramref name="position"/> aged <paramref name="age"/>. A new sample is kept once the
        /// interval has passed since the last kept one; until then the newest sample follows the projectile.
        /// </summary>
        public void Record(float age, Vector2 position)
        {
            if (count == 0)
            {
                Reset(position);
                ages[0] = age;
                return;
            }
            int previous = (head - 1 + ages.Length) % ages.Length;
            bool keepNewest = count == 1 || age - ages[previous] >= Interval;
            if (keepNewest)
            {
                head = (head + 1) % ages.Length;
                if (count < ages.Length) count++;
            }
            ages[head] = age;
            points[head] = position;
        }

        /// <summary>Where it was at <paramref name="age"/>: between the samples around it, clamped to the oldest and newest.</summary>
        public Vector2 Sample(float age)
        {
            if (count == 0) return Vector2.zero;
            int i = head;
            if (age >= ages[i]) return points[i];
            for (int n = 1; n < count; n++)
            {
                int older = (i - 1 + ages.Length) % ages.Length;
                if (age >= ages[older])
                {
                    float span = ages[i] - ages[older];
                    float f = span > 0f ? (age - ages[older]) / span : 1f;
                    return Vector2.LerpUnclamped(points[older], points[i], f);
                }
                i = older;
            }
            return points[i];
        }
    }
}
