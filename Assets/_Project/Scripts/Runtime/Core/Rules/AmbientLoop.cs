using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>
    /// Keeps looping ambient pieces (falling leaves, ash, snow, fog banks) inside a square round the hero: a piece that
    /// leaves one side comes back in on the other, so a few dozen copies fill the view wherever the hero walks. Pure, so
    /// tests cover it. Used by AmbientService.
    /// <code>
    /// piece = AmbientLoop.Wrap(piece + wind * deltaTime, hero, radius);
    /// height = AmbientLoop.WrapHeight(height - fall * deltaTime, low, high);
    /// </code>
    /// </summary>
    public static class AmbientLoop
    {
        /// <summary>Wraps <paramref name="point"/> into the square of half side <paramref name="radius"/> round <paramref name="center"/>.</summary>
        public static Vector2 Wrap(Vector2 point, Vector2 center, float radius)
        {
            if (radius <= 0f) return center;
            float side = radius * 2f;
            return new Vector2(center.x + Repeat(point.x - center.x + radius, side) - radius,
                center.y + Repeat(point.y - center.y + radius, side) - radius);
        }

        /// <summary>Wraps a falling height into [<paramref name="low"/>, <paramref name="high"/>): below the floor, it starts again at the top.</summary>
        public static float WrapHeight(float height, float low, float high)
        {
            if (high <= low) return low;
            return low + Repeat(height - low, high - low);
        }

        private static float Repeat(float value, float length) => value - Mathf.Floor(value / length) * length;
    }
}
