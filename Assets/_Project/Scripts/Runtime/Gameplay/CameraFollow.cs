using Hordebreak.Bootstrap;
using Hordebreak.Core;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// The pixel art camera: orthographic, looking straight down at the XZ ground (+z is up on screen), at a whole-number
    /// zoom so every art pixel covers the same square of screen pixels, and moved in whole screen pixels so sprites never
    /// shimmer. Follows the player smoothly after everything has moved, and shakes on request.
    /// <code>
    /// services.Get&lt;CameraFollow&gt;().Shake(4f); // a 4-screen-pixel jolt
    /// </code>
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraFollow : MonoBehaviour, IGameService, ILateTickService
    {
        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartCamera;
        [SerializeField] private int lateTickPriority = ServicePriorities.LateTickCamera;

        [Header("Framing")]
        [Tooltip("World units of height to show; the zoom is the whole number closest to it. Enemies spawn just past the edge.")]
        [SerializeField, Min(4f)] private float visibleHeight = 15f;
        [Tooltip("How high above the ground the camera sits (only clipping cares).")]
        [SerializeField, Min(2f)] private float height = 30f;
        [Tooltip("How quickly the camera catches up (higher is tighter).")]
        [SerializeField, Min(0.1f)] private float sharpness = 8f;

        [Header("Shake")]
        [Tooltip("Seconds a shake takes to settle.")]
        [SerializeField, Min(0.01f)] private float shakeSeconds = 0.25f;

        private PlayerService player;
        private Camera view;
        private Vector2 smoothed;
        private int lastScreenHeight;
        private float unitsPerScreenPixel;
        private float shakeStrength;
        private float shakeLeft;
        private uint shakeSeed = 1u;

        public int StartPriority => startPriority;
        public int LateTickPriority => lateTickPriority;

        /// <summary>The whole-number zoom in use: screen pixels per art pixel.</summary>
        public int Zoom { get; private set; } = 1;

        public void Initialize(ServiceRegistry services)
        {
            player = services.Get<PlayerService>();
            view = GetComponent<Camera>();
            view.orthographic = true;
            transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            lastScreenHeight = 0;
            UpdateZoom();
            smoothed = player.Position;
            shakeLeft = 0f;
            Place(smoothed);
        }

        /// <summary>Jolts the camera by up to <paramref name="screenPixels"/>, fading out. A stronger shake replaces a weaker one.</summary>
        public void Shake(float screenPixels)
        {
            if (screenPixels <= 0f) return;
            if (shakeLeft > 0f && shakeStrength * (shakeLeft / shakeSeconds) > screenPixels) return;
            shakeStrength = screenPixels;
            shakeLeft = shakeSeconds;
        }

        public void LateTick(float deltaTime)
        {
            UpdateZoom();
            float t = 1f - Mathf.Exp(-sharpness * Time.unscaledDeltaTime);
            smoothed = Vector2.Lerp(smoothed, player.Position, t);

            Vector2 offset = Vector2.zero;
            if (shakeLeft > 0f)
            {
                shakeLeft -= Time.unscaledDeltaTime;
                float strength = shakeStrength * Mathf.Clamp01(shakeLeft / shakeSeconds);
                offset = new Vector2(NextSigned(), NextSigned()) * strength * unitsPerScreenPixel;
            }
            Place(smoothed + offset);
        }

        private void Place(Vector2 ground)
        {
            float x = PixelGrid.Snap(ground.x, unitsPerScreenPixel);
            float z = PixelGrid.Snap(ground.y, unitsPerScreenPixel);
            transform.position = new Vector3(x, height, z);
        }

        private void UpdateZoom()
        {
            int screenHeight = Mathf.Max(1, view.pixelHeight);
            if (screenHeight == lastScreenHeight) return;
            lastScreenHeight = screenHeight;
            Zoom = PixelGrid.ZoomFor(screenHeight, PixelGrid.PixelsPerUnit, visibleHeight);
            view.orthographicSize = PixelGrid.OrthographicSize(screenHeight, PixelGrid.PixelsPerUnit, Zoom);
            unitsPerScreenPixel = 1f / (PixelGrid.PixelsPerUnit * Zoom);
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
