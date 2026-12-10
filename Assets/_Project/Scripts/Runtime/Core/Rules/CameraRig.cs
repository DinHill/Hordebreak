using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>
    /// The angled perspective camera's geometry: how far back it sits to frame a height of ground, where it sits relative
    /// to the point it follows, and how far from that point the ground it sees reaches. Pure, so EditMode tests cover it.
    /// Camera yaw is fixed: +z is up the screen, +x right.
    /// <code>
    /// float distance = CameraRig.Distance(15f, 32f);
    /// transform.position = focus + CameraRig.Offset(52f, distance);
    /// transform.rotation = Quaternion.Euler(52f, 0f, 0f);
    /// </code>
    /// </summary>
    public static class CameraRig
    {
        // 0.0.4: lower (40 degrees, was 52) so the voxel world reads in 3D, not from above. The narrower view and framed height
        // keep the far corners (24.3 units at 16:9) inside the spawn ring (25 to 29), so monsters still appear off screen.
        public const float DefaultPitch = 40f;
        public const float DefaultFieldOfView = 30f;
        public const float DefaultVisibleHeight = 14f;

        /// <summary>Distance from the focus at which <paramref name="visibleHeight"/> units fill the view's height there.</summary>
        public static float Distance(float visibleHeight, float fieldOfViewDegrees)
        {
            float halfTan = Mathf.Tan(Mathf.Clamp(fieldOfViewDegrees, 1f, 170f) * 0.5f * Mathf.Deg2Rad);
            return Mathf.Max(0.01f, visibleHeight) / (2f * halfTan);
        }

        /// <summary>The camera's position relative to its focus: up and back (toward -z) along the pitch.</summary>
        public static Vector3 Offset(float pitchDegrees, float distance)
        {
            float pitch = pitchDegrees * Mathf.Deg2Rad;
            return new Vector3(0f, Mathf.Sin(pitch) * distance, -Mathf.Cos(pitch) * distance);
        }

        /// <summary>
        /// The furthest ground point (y = 0) the view's corners reach, measured on the ground from the focus. Infinity when
        /// a corner looks at or above the horizon. Enemies spawning further out than this are never seen appearing.
        /// </summary>
        public static float VisibleGroundRadius(float pitchDegrees, float fieldOfViewDegrees, float aspect, float distance)
        {
            float pitch = pitchDegrees * Mathf.Deg2Rad;
            Vector3 camera = Offset(pitchDegrees, distance);
            var forward = new Vector3(0f, -Mathf.Sin(pitch), Mathf.Cos(pitch));
            var up = new Vector3(0f, Mathf.Cos(pitch), Mathf.Sin(pitch));
            float halfTan = Mathf.Tan(fieldOfViewDegrees * 0.5f * Mathf.Deg2Rad);
            float furthest = 0f;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    Vector3 ray = forward + Vector3.right * (sx * halfTan * aspect) + up * (sy * halfTan);
                    if (ray.y >= -1e-5f) return float.PositiveInfinity;
                    float t = -camera.y / ray.y;
                    Vector3 hit = camera + ray * t;
                    furthest = Mathf.Max(furthest, new Vector2(hit.x, hit.z).magnitude);
                }
            }
            return furthest;
        }
    }
}
