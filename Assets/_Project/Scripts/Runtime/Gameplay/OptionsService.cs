using Hordebreak.Bootstrap;
using Hordebreak.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// Applies the options in the save file (<see cref="GameSettings"/>) to the game, at the start of every scene and each
    /// time they change, so nothing needs a restart (GDD: Options and accessibility). It sets the rebound keys, the slow
    /// mode's speed, fullscreen, the quality tier (Low: no post-processing, no moon shadows, and in builds a smaller render),
    /// and two shader globals: <c>_HordebreakFlashDim</c> for the hit flash and <c>_HordebreakEffectFade</c> for the
    /// effect opacity, which the sprite and voxel shaders read for every batch marked as an effect
    /// (<see cref="InstancedBatch.MarkAsEffect"/>). With "pause when the window loses focus" on, a run that allows pausing
    /// pauses when the window or browser tab loses focus. Volumes, screen shake and damage numbers are read where they are
    /// used (AudioService, CameraFollow, HudView).
    /// </summary>
    public sealed class OptionsService : MonoBehaviour, IGameService
    {
        private static readonly int FlashDimId = Shader.PropertyToID("_HordebreakFlashDim");
        private static readonly int EffectFadeId = Shader.PropertyToID("_HordebreakEffectFade");

        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartOptions;

        [Header("Tuning")]
        [Tooltip("The game's speed with the slow mode option on.")]
        [SerializeField, Range(0.25f, 1f)] private float slowSpeed = 0.75f;
        [Tooltip("The render scale of the Low quality tier, in builds (the Editor keeps the project's, so the asset is not changed).")]
        [SerializeField, Range(0.5f, 1f)] private float lowRenderScale = 0.75f;

        private GameSession session;
        private SaveService save;
        private UniversalAdditionalCameraData cameraData;
        private Light moon;
        private bool postProcessing, moonShadowsOn;
        private LightShadows moonShadows;
        private bool appliedFullscreen;

        public int StartPriority => startPriority;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            services.TryGet(out save);
            services.TryGet(out StageService stages);

            Camera view = Camera.main;
            cameraData = view != null ? view.GetComponent<UniversalAdditionalCameraData>() : null;
            postProcessing = cameraData != null && cameraData.renderPostProcessing;
            moon = stages != null ? stages.Moon : null;
            moonShadows = moon != null ? moon.shadows : LightShadows.None;
            moonShadowsOn = moon != null;

            GameSettings settings = save != null ? save.Settings : new GameSettings();
            GameInput.LoadOverrides(settings.keyBindings);
            appliedFullscreen = Screen.fullScreen;
            Apply(settings);
            if (save != null) save.OnSettingsChanged += Apply;
        }

        private void Apply(GameSettings settings)
        {
            Shader.SetGlobalFloat(FlashDimId, 1f - settings.flashes);
            Shader.SetGlobalFloat(EffectFadeId, 1f - settings.effectOpacity);
            session.SetSpeed(settings.slowMode ? slowSpeed : 1f);
            ApplyQuality(settings.lowQuality);

            // Only when the option itself changes: the player may leave fullscreen with the browser's own Esc.
            if (settings.fullscreen != appliedFullscreen)
            {
                appliedFullscreen = settings.fullscreen;
                Screen.fullScreen = settings.fullscreen;
            }
        }

        private void ApplyQuality(bool low)
        {
            if (cameraData != null) cameraData.renderPostProcessing = postProcessing && !low;
            if (moonShadowsOn) moon.shadows = low ? LightShadows.None : moonShadows;
#if !UNITY_EDITOR
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp) urp.renderScale = low ? lowRenderScale : 1f;
#endif
        }

        // A Unity message (not the update loop): the window or the browser tab lost or got focus.
        private void OnApplicationFocus(bool focused)
        {
            if (focused || session == null || save == null || !save.Settings.pauseOnFocusLoss) return;
            bool canPause = session.Config == null || session.Config.AllowPause;
            if (canPause && session.Phase == RunPhase.Playing) session.SetPaused(true);
        }

        private void OnDestroy()
        {
            if (save != null) save.OnSettingsChanged -= Apply;
        }
    }
}
