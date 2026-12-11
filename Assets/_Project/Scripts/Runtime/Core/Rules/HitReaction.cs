using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>The colour a monster is drawn in while it reacts to a hit.</summary>
    public enum HitTint
    {
        None = 0,
        /// <summary>The first instant: the whole body white.</summary>
        White = 1,
        /// <summary>The rest of the reaction: the body flushed red.</summary>
        Red = 2,
    }

    /// <summary>
    /// How a monster reacts to a hit, as a pure function of the time left on its reaction: a white flash, then a red
    /// flush, while its body squashes flat and wide, springs back up past its height and settles. Kept apart from the
    /// services so tests cover it without a scene. Design: GDD, "Visual effects" (hit squash and red flash).
    /// <code>
    /// HitTint tint = HitReaction.TintAt(enemy.HitPulse, config.HitSeconds, config.HitWhiteShare);
    /// float squash = HitReaction.SquashAt(enemy.HitPulse, config.HitSeconds, config.HitSquash);
    /// </code>
    /// </summary>
    public static class HitReaction
    {
        /// <summary>
        /// The tint with <paramref name="remaining"/> of <paramref name="duration"/> seconds left: white for the first
        /// <paramref name="whiteShare"/> of the reaction, red for the rest, none once it is over.
        /// </summary>
        public static HitTint TintAt(float remaining, float duration, float whiteShare)
        {
            if (remaining <= 0f || duration <= 0f) return HitTint.None;
            float elapsed = 1f - Mathf.Clamp01(remaining / duration);
            return elapsed < Mathf.Clamp01(whiteShare) ? HitTint.White : HitTint.Red;
        }

        /// <summary>
        /// The squash amount for <see cref="RigPose.SquashScale"/>: -<paramref name="amount"/> (flat and wide) at the hit,
        /// a smaller stretch (positive) a little later, 0 when the reaction is over. A damped bounce.
        /// </summary>
        public static float SquashAt(float remaining, float duration, float amount)
        {
            if (remaining <= 0f || duration <= 0f || amount <= 0f) return 0f;
            float t = 1f - Mathf.Clamp01(remaining / duration);
            return -amount * (1f - t) * Mathf.Cos(t * Mathf.PI * 1.5f);
        }
    }
}
