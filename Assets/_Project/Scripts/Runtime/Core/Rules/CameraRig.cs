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
        /// Degrees counter-clockwise from the screen's right at which a ground direction (x, z) appears on screen, for a
        /// camera with these right and up axes. The isometric tilt squashes the up-screen part, so a heading of 45 degrees
        /// on the ground is not 45 on screen. Rolls camera-facing sprites (bolts, hits) to point where they fly.
        /// A zero direction gives 0.
        /// <code>float roll = CameraRig.ScreenAngle(velocity, camera.transform.right, camera.transform.up);</code>
        /// </summary>
        public static float ScreenAngle(Vector2 groundDirection, Vector3 cameraRight, Vector3 cameraUp)
        {
            float x = groundDirection.x * cameraRight.x + groundDirection.y * cameraRight.z;
            float y = groundDirection.x * cameraUp.x + groundDirection.y * cameraUp.z;
            return x == 0f && y == 0f ? 0f : Mathf.Atan2(y, x) * Mathf.Rad2Deg;
        }

        /// <summary>
        /// The ground angle (degrees counter-clockwise from +x, seen from above) of the camera's right axis: turning a flat
        /// sprite by it lines the sprite's right up with the screen's.
        /// <code>float yaw = CameraRig.GroundYaw(camera.transform.right);</code>
        /// </summary>
        public static float GroundYaw(Vector3 cameraRight) => Mathf.Atan2(cameraRight.z, cameraRight.x) * Mathf.Rad2Deg;

        /// <summary>
        /// How much a flat sprite must stretch along the view to look as drawn: the tilt shows a ground length along the
        /// view at sin(pitch) of its size, so art already drawn in perspective (a rune circle drawn as an ellipse) lies on
        /// the ground at 1 / sin(pitch) of its height. 1 from straight above; capped for a camera near the horizon.
        /// <code>float stretch = CameraRig.ViewStretch(camera.transform.forward); // 2 at the 30 degree isometric pitch</code>
        /// </summary>
        public static float ViewStretch(Vector3 cameraForward) => 1f / Mathf.Max(MinViewSine, -cameraForward.y);

        /// <summary>The flattest view <see cref="ViewStretch"/> allows for: about 3 degrees above the horizon.</summary>
        private const float MinViewSine = 0.05f;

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
