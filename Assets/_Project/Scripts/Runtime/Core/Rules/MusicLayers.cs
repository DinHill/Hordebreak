using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>
    /// How loud each layer of a stage's music plays at a point in the run: the calm stem from the start, each later layer
    /// rising from silence over <c>fade</c> seconds once the run reaches its start time. Design: GDD "Audio" (a calm
    /// opening, drums from minute 3, full intensity from minute 8).
    /// <code>float drums = MusicLayers.Gain(session.Elapsed, config.DrumsFrom, config.LayerFade); // 0 before 3:00, 1 after the fade</code>
    /// </summary>
    public static class MusicLayers
    {
        /// <summary>
        /// 0 before <paramref name="from"/>, then rising in a straight line to 1 over <paramref name="fade"/> seconds.
        /// A layer from 0 or earlier always plays; a fade of 0 cuts straight in.
        /// </summary>
        public static float Gain(float seconds, float from, float fade)
        {
            if (from <= 0f) return 1f;
            if (seconds < from) return 0f;
            return fade <= 0f ? 1f : Mathf.Clamp01((seconds - from) / fade);
        }
    }
}
