using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>
    /// Sprite sheet animation math: which frame shows at a time, when a one-shot ends, and how a frame and a hit flash
    /// travel to the GPU inside an instance matrix. The sprite quad is flat (its local Y is always zero), so the length of
    /// the matrix's Y column is free to carry them: <c>1 + frame + (flash ? MaxFrames : 0)</c>. The PixelSprite shader
    /// unpacks it the same way.
    /// </summary>
    public static class SpriteFrames
    {
        /// <summary>Frames a sheet can have and still pack. Also the flash flag's place value.</summary>
        public const int MaxFrames = 1024;

        /// <summary>
        /// The frame shown <paramref name="time"/> seconds in. A loop wraps; a one-shot holds its last frame.
        /// Negative time shows the first frame.
        /// </summary>
        public static int FrameAt(float time, float fps, int frameCount, bool loop)
        {
            if (frameCount <= 1 || fps <= 0f || time <= 0f) return 0;
            int frame = Mathf.FloorToInt(time * fps);
            return loop ? frame % frameCount : Mathf.Min(frame, frameCount - 1);
        }

        /// <summary>Seconds a sheet takes to play once.</summary>
        public static float Duration(float fps, int frameCount) => fps > 0f ? frameCount / fps : 0f;

        /// <summary>True once a one-shot has shown its last frame for a full frame's time.</summary>
        public static bool IsFinished(float time, float fps, int frameCount) => time >= Duration(fps, frameCount);

        /// <summary>A frame and a flash flag as the length of the instance matrix's Y column (always 1 or more).</summary>
        public static float Pack(int frame, bool flash) =>
            1f + Mathf.Clamp(frame, 0, MaxFrames - 1) + (flash ? MaxFrames : 0);

        /// <summary>The inverse of <see cref="Pack"/>.</summary>
        public static void Unpack(float packed, out int frame, out bool flash)
        {
            int value = Mathf.Max(0, Mathf.RoundToInt(packed) - 1);
            flash = value >= MaxFrames;
            frame = flash ? value - MaxFrames : value;
        }
    }
}
