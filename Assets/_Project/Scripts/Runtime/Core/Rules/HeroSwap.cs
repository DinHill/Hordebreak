using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>
    /// 0.1: the hero changing on the spot when another is picked in the lobby (GDD: Meta-progression, Characters). The old
    /// hero shrinks into a white flash, the new one is swapped in at the smallest point and springs back up with a small
    /// overshoot. Everything is measured by the time left, as <see cref="HitReaction"/> is.
    /// <code>
    /// float scale = HeroSwap.ScaleAt(swapLeft, config.HeroSwapSeconds);
    /// bool white = HeroSwap.IsWhite(swapLeft, config.HeroSwapSeconds);
    /// </code>
    /// </summary>
    public static class HeroSwap
    {
        /// <summary>The share of the swap at which the new hero replaces the old one: the smallest point.</summary>
        public const float SwapPoint = 0.5f;
        /// <summary>How small the hero gets at <see cref="SwapPoint"/>, as a share of full size.</summary>
        public const float SmallestScale = 0.15f;
        /// <summary>The share of the swap drawn white, either side of <see cref="SwapPoint"/>.</summary>
        public const float WhiteFrom = 0.3f, WhiteTo = 0.75f;

        // The overshoot of the spring back (the usual "back" ease constant).
        private const float Overshoot = 1.70158f;

        /// <summary>How far through the swap it is, 0 to 1, with <paramref name="remaining"/> of <paramref name="duration"/> seconds left.</summary>
        public static float Progress(float remaining, float duration) =>
            duration <= 0f ? 1f : 1f - Mathf.Clamp01(remaining / duration);

        /// <summary>True once the new hero should be drawn: from <see cref="SwapPoint"/> on, and whenever the swap is over.</summary>
        public static bool IsSwapped(float remaining, float duration) => Progress(remaining, duration) >= SwapPoint;

        /// <summary>
        /// The hero's size, 1 = full: shrinking (ease in) to <see cref="SmallestScale"/> by <see cref="SwapPoint"/>, then
        /// springing back (ease out with overshoot), 1 when the swap is over.
        /// </summary>
        public static float ScaleAt(float remaining, float duration)
        {
            float t = Progress(remaining, duration);
            if (t >= 1f) return 1f;
            if (t < SwapPoint)
            {
                float u = t / SwapPoint;
                return Mathf.Lerp(1f, SmallestScale, u * u * u);
            }
            float v = (t - SwapPoint) / (1f - SwapPoint) - 1f;
            float back = 1f + (Overshoot + 1f) * v * v * v + Overshoot * v * v;
            return Mathf.LerpUnclamped(SmallestScale, 1f, back);
        }

        /// <summary>True while the hero is drawn white: the flash round the swap point.</summary>
        public static bool IsWhite(float remaining, float duration)
        {
            if (remaining <= 0f || duration <= 0f) return false;
            float t = Progress(remaining, duration);
            return t >= WhiteFrom && t < WhiteTo;
        }
    }
}
