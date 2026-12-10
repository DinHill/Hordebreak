using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>
    /// The isometric camera's geometry (0.0.4): orthographic, turned <see cref="DefaultYaw"/> degrees so the ground's grid
    /// runs diagonally across the screen, looking down at <see cref="DefaultPitch"/> degrees: the classic 2:1 isometric
    /// look. Where the camera sits relative to the point it follows, how the player's screen-relative input maps onto the
    /// ground, and how far from the focus the ground it sees reaches. Pure, so EditMode tests cover it.
    /// <code>
    /// transform.rotation = CameraRig.Rotation(30f, 45f);
    /// transform.position = focus + CameraRig.Offset(30f, 45f, distance: 26f);
    /// camera.orthographicSize = viewHeight * 0.5f;
    /// Vector2 groundMove = CameraRig.ScreenToGround(input, 45f);
    /// </code>
    /// </summary>
    public static class CameraRig
    {
        /// <summary>Degrees below the horizon: 30 gives the 2:1 isometric tiles of classic city builders.</summary>
        public const float DefaultPitch = 30f;
        /// <summary>Degrees the view is turned about the vertical: 45 puts the ground's axes on the screen's diagonals.</summary>
        public const float DefaultYaw = 45f;
        /// <summary>
        /// World units across the view's height. At 16:9 the ground's far corners are 20.1 units from the player, inside
        /// the 25 to 29 spawn ring, so monsters still appear off screen.
        /// </summary>
        public const float DefaultViewHeight = 15f;
        /// <summary>How far back along its view the camera sits: orthographic, so this sets only the clip range and the fog.</summary>
        public const float DefaultDistance = 26f;

        /// <summary>The camera's rotation for a pitch and yaw in degrees.</summary>
        public static Quaternion Rotation(float pitchDegrees, float yawDegrees) => Quaternion.Euler(pitchDegrees, yawDegrees, 0f);

        /// <summary>The camera's position relative to its focus: back along its view by <paramref name="distance"/>.</summary>
        public static Vector3 Offset(float pitchDegrees, float yawDegrees, float distance) =>
            Rotation(pitchDegrees, yawDegrees) * Vector3.back * distance;

        /// <summary>
        /// Screen-relative input (x right, y up the screen) as a direction on the ground (x, z), so pushing up walks up
        /// the screen whatever way the camera is turned. Keeps the input's length.
        /// </summary>
        public static Vector2 ScreenToGround(Vector2 input, float yawDegrees)
        {
            float yaw = yawDegrees * Mathf.Deg2Rad;
            float c = Mathf.Cos(yaw), s = Mathf.Sin(yaw);
            return new Vector2(input.x * c + input.y * s, -input.x * s + input.y * c);
        }

        /// <summary>
        /// The furthest ground point the orthographic view's corners reach, measured on the ground from the focus. The
        /// yaw doesn't change it. Enemies spawning further out than this are never seen appearing.
        /// </summary>
        public static float VisibleGroundRadius(float pitchDegrees, float viewHeight, float aspect)
        {
            float half = viewHeight * 0.5f;
            float across = half * aspect;                                            // along the screen's x, flat on the ground
            float along = half / Mathf.Max(0.01f, Mathf.Sin(pitchDegrees * Mathf.Deg2Rad)); // up the screen, stretched by the tilt
            return Mathf.Sqrt(across * across + along * along);
        }
    }
}
