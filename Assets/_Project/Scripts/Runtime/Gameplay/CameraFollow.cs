using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// The game camera: isometric (0.0.4). Orthographic, turned <see cref="CameraConfig.Yaw"/> degrees so the ground's grid
    /// runs diagonally, looking down at <see cref="CameraConfig.Pitch"/> degrees, <see cref="CameraConfig.VisibleHeight"/>
    /// world units across the view's height (<see cref="CameraRig"/>). Every scene shares one <see cref="CameraConfig"/>,
    /// so the lobby and the stages frame the player alike. Players steer relative to the screen
    /// (<see cref="ScreenToGround"/>). Follows the player smoothly after everything has moved, shakes on request, and
    /// tells the voxel shader where the player is so props in front of them turn see-through. The scene renders at a reduced resolution with nearest upscaling (the URP asset's render scale), which keeps one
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

        [Tooltip("The camera every scene shares (framing, fog, see-through, shake). Empty: CameraConfig's defaults.")]
        [SerializeField] private CameraConfig config;

        private SaveService save;
        private PlayerService player;
        private CameraConfig settings;
        private Camera view;
        private Vector2 smoothed;
        private Vector2 lead;
        private float shakeStrength;
        private float shakeLeft;
        private uint shakeSeed = 1u;

        public int StartPriority => startPriority;
        public int LateTickPriority => lateTickPriority;

        /// <summary>The camera this service drives (for culling). Never null on a configured scene.</summary>
        public Camera View => view != null ? view : view = GetComponent<Camera>();

        /// <summary>Degrees the view is turned about the vertical: a rig turned this way faces the camera.</summary>
        public float Yaw => Settings.Yaw;

        /// <summary>The shared camera settings. Never null: a scene without a config uses the defaults, with a warning.</summary>
        public CameraConfig Settings
        {
            get
            {
                if (config != null) return config;
                Debug.LogWarning("[Hordebreak] CameraFollow has no CameraConfig: using the defaults. Run Tools > Hordebreak > Build Survivor Content.");
                config = ScriptableObject.CreateInstance<CameraConfig>();
                return config;
            }
        }

        /// <summary>
        /// How far the view's corners reach on the ground from the focus, for this screen's shape
        /// (<see cref="CameraRig.VisibleGroundRadius"/>). 0 with no camera.
        /// </summary>
        public float VisibleGroundRadius
        {
            get
            {
                Camera camera = View;
                if (camera == null) return 0f;
                CameraConfig rig = Settings;
                return CameraRig.VisibleGroundRadius(rig.Pitch, rig.VisibleHeight, camera.aspect);
            }
        }

        /// <summary>Screen-relative input (x right, y up the screen) as a direction on the ground.</summary>
        public Vector2 ScreenToGround(Vector2 input) => CameraRig.ScreenToGround(input, Settings.Yaw);

        public void Initialize(ServiceRegistry services)
        {
            player = services.Get<PlayerService>();
            services.TryGet(out save);
            settings = Settings;
            lead = services.TryGet(out StageService stage) && stage.Stage != null ? Lead(stage.Stage, settings) : Vector2.zero;
            Frame(View, settings);
            transform.rotation = CameraRig.Rotation(settings.Pitch, settings.Yaw);
            smoothed = player.Position;
            shakeLeft = 0f;
            Place(smoothed, Vector3.zero);
        }

        /// <summary>Jolts the camera by up to <paramref name="artPixels"/> art pixels, fading out. A stronger shake replaces a weaker one.</summary>
        public void Shake(float artPixels)
        {
            if (save != null) artPixels *= save.Settings.screenShake; // the player's shake option
            if (artPixels <= 0f) return;
            float seconds = Settings.ShakeSeconds;
            if (shakeLeft > 0f && shakeStrength * (shakeLeft / seconds) > artPixels) return;
            shakeStrength = artPixels;
            shakeLeft = seconds;
        }

        public void LateTick(float deltaTime)
        {
            float t = 1f - Mathf.Exp(-settings.Sharpness * Time.unscaledDeltaTime);
            smoothed = Vector2.Lerp(smoothed, player.Position, t);

            Vector3 offset = Vector3.zero;
            if (shakeLeft > 0f)
            {
                shakeLeft -= Time.unscaledDeltaTime;
                float strength = shakeStrength * Mathf.Clamp01(shakeLeft / settings.ShakeSeconds) / PixelGrid.PixelsPerUnit;
                offset = (transform.right * NextSigned() + transform.up * NextSigned()) * strength;
            }
            Place(smoothed, offset);

            Vector2 p = player.Position;
            Shader.SetGlobalVector(FocusId, new Vector4(p.x, settings.FocusHeight, p.y, settings.SeeThroughRadius));
        }

        /// <summary>Sets <paramref name="camera"/>'s lens from <paramref name="settings"/>: orthographic, its view height and clip range. The builder uses it too, so the scene matches the run.</summary>
        public static void Frame(Camera camera, CameraConfig settings)
        {
            camera.orthographic = true;
            camera.orthographicSize = settings.VisibleHeight * 0.5f;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = settings.Distance + settings.DrawDistance;
        }

        /// <summary>
        /// Where the camera looks past the hero on the ground: the stage's <see cref="StageDefinition.CameraLead"/> up the
        /// screen. The builder uses it too, so the scene opens framed as the run starts.
        /// </summary>
        public static Vector2 Lead(StageDefinition stage, CameraConfig settings) =>
            CameraRig.ScreenToGround(Vector2.up, settings.Yaw) * stage.CameraLead;

        private void Place(Vector2 ground, Vector3 shake)
        {
            transform.position = GroundPlane.ToWorld(ground + lead, 0f) +CameraRig.Offset(settings.Pitch, settings.Yaw, settings.Distance) + shake;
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
