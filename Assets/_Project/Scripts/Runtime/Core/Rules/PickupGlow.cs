using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>
    /// Which frame of a collectible's light pool to draw (0.1 readability). A pool sheet holds one looping run of
    /// <see cref="FramesPerKind"/> frames per kind (food, gold, Vacuum; an elite or a boss chest), one run after another.
    /// Each collectible keeps its own phase, so a field of them breathes and glints out of step.
    /// <code>
    /// int frame = PickupGlow.Frame(kind: 1, clock: 3.2f, loopsPerSecond: 0.8f, phase: 0.25f); // gold, mid-loop
    /// </code>
    /// </summary>
    public static class PickupGlow
    {
        /// <summary>Frames in one kind's loop (tools/pixelart/lib/cues.mjs POOL_FRAMES).</summary>
        public const int FramesPerKind = 8;

        /// <summary>
        /// The frame for <paramref name="kind"/> at <paramref name="clock"/> seconds, looping
        /// <paramref name="loopsPerSecond"/> times a second, offset by <paramref name="phase"/> (0..1) of a loop.
        /// </summary>
        public static int Frame(int kind, float clock, float loopsPerSecond, float phase)
        {
            float t = Mathf.Repeat(clock * Mathf.Max(0f, loopsPerSecond) + phase, 1f);
            int step = Mathf.Min(FramesPerKind - 1, Mathf.FloorToInt(t * FramesPerKind));
            return Mathf.Max(0, kind) * FramesPerKind + step;
        }
    }
}
