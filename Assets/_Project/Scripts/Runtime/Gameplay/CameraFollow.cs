using Hordebreak.Bootstrap;
using Hordebreak.Core;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// The game camera: isometric (0.0.4). Orthographic, turned <see cref="yaw"/> degrees so the ground's grid runs
    /// diagonally, looking down at <see cref="pitch"/> degrees, <see cref="visibleHeight"/> world units across the view's
    /// height (<see cref="CameraRig"/>). Players steer relative to the screen (<see cref="ScreenToGround"/>). Follows the player smoothly after everything has moved,
    /// shakes on request, and tells the voxel shader where the player is so props in front of them turn see-through.
    /// The scene renders at a reduced resolution with nearest upscaling (the URP asset's render scale), which keeps one
    /// art pixel about one rendered pixel at the player.
    /// <code>
    /// services.Get&lt;CameraFollow&gt;().Shake(4f); // a 4-art-pixel jolt
    /// </code>
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraFollow : MonoBehaviour, IGameService, ILateTickService
    {
        private static readonly int FocusId = Shader.PropertyToID("_HordebreakFocus");

        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartCamera;
        [SerializeField] private int lateTickPriority = ServicePriorities.LateTickCamera;

        [Header("Framing")]
        [Tooltip("Degrees the camera looks down from the horizon. 30 is classic 2:1 isometric; 90 is straight down.")]
        [SerializeField, Range(20f, 89f)] private float pitch = CameraRig.DefaultPitch;
        [Tooltip("Degrees the view is turned about the vertical. 45 runs the ground's grid along the screen's diagonals.")]
        [SerializeField, Range(-180f, 180f)] private float yaw = CameraRig.DefaultYaw;
        [Tooltip("World units across the view's height (orthographic). Enemies spawn past the edge of the view.")]
        [SerializeField, Min(4f)] private float visibleHeight = CameraRig.DefaultViewHeight;
        [Tooltip("How far back along its view the camera sits: sets the clip range and where the fog starts.")]
        [SerializeField, Min(5f)] private float distance = CameraRig.DefaultDistance;
        [Tooltip("How far past the player the camera draws (fog hides the cut).")]
        [SerializeField, Min(10f)] private float drawDistance = 45f;
        [Tooltip("How quickly the camera catches up (higher is tighter).")]
        [SerializeField, Min(0.1f)] private float sharpness = 8f;

        [Header("See-through")]
        [Tooltip("Height above the player's feet kept visible through props.")]
        [SerializeField, Min(0f)] private float focusHeight = 0.8f;
        [Tooltip("Radius of the see-through hole at the player, in world units. 0 turns it off.")]
        [SerializeField, Min(0f)] private float seeThroughRadius = 1.6f;

        [Header("Shake")]
        [Tooltip("Seconds a shake takes to settle.")]
        [SerializeField, Min(0.01f)] private float shakeSeconds = 0.25f;

        private PlayerService player;
        private Camera view;
        private Vector2 smoothed;
        private float shakeStrength;
        private float shakeLeft;
        private uint shakeSeed = 1u;

        public int StartPriority => startPriority;
        public int LateTickPriority => lateTickPriority;

        /// <summary>The camera this service drives (for culling). Never null on a configured scene.</summary>
        public Camera View => view != null ? view : view = GetComponent<Camera>();

        /// <summary>Degrees the view is turned about the vertical: a rig turned this way faces the camera.</summary>
        public float Yaw => yaw;

        /// <summary>Screen-relative input (x right, y up the screen) as a direction on the ground.</summary>
        public Vector2 ScreenToGround(Vector2 input) => CameraRig.ScreenToGround(input, yaw);

        public void Initialize(ServiceRegistry services)
        {
            player = services.Get<PlayerService>();
            Camera camera = View;
            camera.orthographic = true;
            camera.orthographicSize = visibleHeight * 0.5f;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = distance + drawDistance;
            transform.rotation = CameraRig.Rotation(pitch, yaw);
            smoothed = player.Position;
            shakeLeft = 0f;
            Place(smoothed, Vector3.zero);
        }

        /// <summary>Jolts the camera by up to <paramref name="artPixels"/> art pixels, fading out. A stronger shake replaces a weaker one.</summary>
        public void Shake(float artPixels)
        {
            if (artPixels <= 0f) return;
            if (shakeLeft > 0f && shakeStrength * (shakeLeft / shakeSeconds) > artPixels) return;
            shakeStrength = artPixels;
            shakeLeft = shakeSeconds;
        }

        public void LateTick(float deltaTime)
        {
            float t = 1f - Mathf.Exp(-sharpness * Time.unscaledDeltaTime);
            smoothed = Vector2.Lerp(smoothed, player.Position, t);

            Vector3 offset = Vector3.zero;
            if (shakeLeft > 0f)
            {
                shakeLeft -= Time.unscaledDeltaTime;
                float strength = shakeStrength * Mathf.Clamp01(shakeLeft / shakeSeconds) / PixelGrid.PixelsPerUnit;
                offset = (transform.right * NextSigned() + transform.up * NextSigned()) * strength;
            }
            Place(smoothed, offset);

            Vector2 p = player.Position;
            Shader.SetGlobalVector(FocusId, new Vector4(p.x, focusHeight, p.y, seeThroughRadius));
        }

        private void Place(Vector2 ground, Vector3 shake)
        {
            transform.position = GroundPlane.ToWorld(ground, 0f) + CameraRig.Offset(pitch, yaw, distance) + shake;
        }

        // A tiny xorshift: shake needs jitter, not quality, and must not touch UnityEngine.Random's shared state.
        private float NextSigned()
        {
            shakeSeed ^= shakeSeed << 13;
            shakeSeed ^= shakeSeed >> 17;
            shakeSeed ^= shakeSeed << 5;
            return (shakeSeed & 0xFFFF) / 32767.5f - 1f;
        }
    }
}
