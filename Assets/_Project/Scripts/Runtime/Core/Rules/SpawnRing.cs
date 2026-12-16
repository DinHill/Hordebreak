using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>
    /// Where enemies spawn and when a straggler comes back round: the wave table's ring, pushed out past the camera's
    /// reach when a wide screen sees further than the table's inner edge (32:9 sees about twice as far across as 16:9).
    /// The ring keeps its width and the straggler distance keeps its gap. Design: GDD "Waves".
    /// <code>
    /// SpawnRing ring = SpawnRing.For(18f, 22f, 40f, visibleRadius: 26f, margin: 2f); // Min 28, Max 32, Despawn 50
    /// </code>
    /// </summary>
    public readonly struct SpawnRing
    {
        /// <summary>The ring's inner edge: the closest an enemy spawns, and where a straggler is put back.</summary>
        public readonly float Min;

        /// <summary>The ring's outer edge.</summary>
        public readonly float Max;

        /// <summary>Enemies further than this are moved back onto the ring's inner edge.</summary>
        public readonly float Despawn;

        public SpawnRing(float min, float max, float despawn)
        {
            Min = min;
            Max = max;
            Despawn = despawn;
        }

        /// <summary>
        /// The ring for a view that reaches <paramref name="visibleRadius"/> on the ground (see
        /// <see cref="CameraRig.VisibleGroundRadius"/>): the configured one when it already starts past the view plus
        /// <paramref name="margin"/>, otherwise the same ring moved out until it does.
        /// </summary>
        public static SpawnRing For(float configMin, float configMax, float configDespawn, float visibleRadius, float margin)
        {
            float min = Mathf.Max(0f, configMin);
            float max = Mathf.Max(min, configMax);
            float despawn = Mathf.Max(max, configDespawn);
            float shift = Mathf.Max(0f, visibleRadius + Mathf.Max(0f, margin) - min);
            return new SpawnRing(min + shift, max + shift, despawn + shift);
        }
    }
}
