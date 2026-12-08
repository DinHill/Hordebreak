using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// The game plays on the world XZ plane; gameplay positions are <see cref="Vector2"/> (x, z).
    /// Example: <c>transform.position = GroundPlane.ToWorld(player.Position, 0f);</c>
    /// </summary>
    public static class GroundPlane
    {
        /// <summary>A ground-plane point lifted to world space at <paramref name="height"/>.</summary>
        public static Vector3 ToWorld(Vector2 point, float height) => new Vector3(point.x, height, point.y);

        /// <summary>A world point flattened onto the ground plane.</summary>
        public static Vector2 FromWorld(Vector3 point) => new Vector2(point.x, point.z);

        /// <summary>A rotation that faces <paramref name="direction"/> on the ground plane (identity for zero).</summary>
        public static Quaternion Facing(Vector2 direction) =>
            direction.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(new Vector3(direction.x, 0f, direction.y)) : Quaternion.identity;

        /// <summary>A unit vector at <paramref name="degrees"/> (0 = +x, counter-clockwise seen from above).</summary>
        public static Vector2 Direction(float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        }

        /// <summary>The angle of <paramref name="direction"/> in degrees, matching <see cref="Direction"/>.</summary>
        public static float Angle(Vector2 direction) => Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
    }
}
