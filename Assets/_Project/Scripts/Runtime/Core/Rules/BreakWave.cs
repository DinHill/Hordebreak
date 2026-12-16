using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>
    /// Break the horde's shockwave (GDD: Break the horde, 0.1): the front runs from the hero out to the burst's radius,
    /// fast then slowing (<see cref="EffectMath.EaseOut"/>, like the ring art), and an enemy is hit the moment the front
    /// reaches its edge, so the horde falls in a spreading wave instead of all at once.
    /// <code>
    /// float front = BreakWave.Front(age, config.WaveSeconds, config.BurstRadius);
    /// if (BreakWave.Reached(distance, enemy.Radius, front)) enemies.Slay(enemy);
    /// </code>
    /// </summary>
    public static class BreakWave
    {
        /// <summary>How far the front has run after <paramref name="age"/> seconds of a <paramref name="seconds"/>-long wave.</summary>
        public static float Front(float age, float seconds, float radius)
        {
            if (radius <= 0f) return 0f;
            if (seconds <= 0f) return radius;
            return radius * EffectMath.EaseOut(Mathf.Clamp01(age / seconds));
        }

        /// <summary>True when a body <paramref name="distance"/> from the hero with <paramref name="bodyRadius"/> is touched by the front.</summary>
        public static bool Reached(float distance, float bodyRadius, float front) => distance - Mathf.Max(0f, bodyRadius) <= front;

        /// <summary>True once the wave has run its course.</summary>
        public static bool Done(float age, float seconds) => age >= seconds;

        /// <summary>The ring art's frame for this point in the wave: the first while it starts, the last as it ends.</summary>
        public static int Frame(float age, float seconds, int frames)
        {
            if (frames <= 1 || seconds <= 0f) return 0;
            return Mathf.Clamp(Mathf.FloorToInt(age / seconds * frames), 0, frames - 1);
        }
    }
}
