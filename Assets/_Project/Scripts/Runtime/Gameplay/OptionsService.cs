using Hordebreak.Bootstrap;
using Hordebreak.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// Applies the options in the save file (<see cref="GameSettings"/>) to the game, at the start of every scene and each
    /// time they change, so nothing needs a restart (GDD: Options and accessibility). It sets the rebound keys, the slow
    /// mode's speed, fullscreen, the quality tier (Low: no post-processing, no moon shadows, and in builds a smaller render),
    /// and two shader globals: <c>_HordebreakFlashDim</c> for the hit flash and <c>_HordebreakEffectFade</c> for the
    /// effect opacity, which the sprite and voxel shaders read for every batch marked as an effect
    /// (<see cref="InstancedBatch.MarkAsEffect"/>). With "pause when the window loses focus" on, a run that allows pausing
    /// pauses when the window or browser tab loses focus. Display (0.1): VSync, the frame cap and the resolution in the
    /// desktop build, and the render scale in every build (times the Low tier's). Readability (0.1): the interface size
    /// scales every document's panel (its reference resolution), high contrast puts <c>high-contrast</c> on every
    /// document's root (Hud.uss) and draws threats bolder, and the colour-blind option recolours threats; both through
    /// <c>_HordebreakThreatColor</c> and <c>_HordebreakThreatContrast</c>, which the sprite shader reads for batches marked
    /// as threats (<see cref="InstancedBatch.MarkAsThreat"/>: telegraphs and enemy shots). Volumes, screen shake and
    /// damage numbers are read where they are used (AudioService, CameraFollow, HudView).
    /// </summary>
    public sealed class OptionsService : MonoBehaviour, IGameService
    {
        private static readonly int FlashDimId = Shader.PropertyToID("_HordebreakFlashDim");
        private static readonly int EffectFadeId = Shader.PropertyToID("_HordebreakEffectFade");
        private static readonly int ThreatColorId = Shader.PropertyToID("_HordebreakThreatColor");
        private static readonly int ThreatContrastId = Shader.PropertyToID("_HordebreakThreatContrast");
        private const string HighContrastClass = "high-contrast";

        // The panel's own reference resolution, before the interface size option scaled it (the asset is shared, so the
        // first scene keeps it for every later one; the Editor puts it back when Play Mode ends).
        private static PanelSettings scaledPanel;
        private static Vector2Int panelReference;

        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartOptions;

        [Header("Tuning")]
        [Tooltip("The game's speed with the slow mode option on.")]
        [SerializeField, Range(0.25f, 1f)] private float slowSpeed = 0.75f;
        [Tooltip("The render scale of the Low quality tier, in builds (the Editor keeps the project's, so the asset is not changed).")]
        [SerializeField, Range(0.5f, 1f)] private float lowRenderScale = 0.75f;
        [Tooltip("Threats' colour with the colour-blind option on: bright pink reads against green, brown and grey ground under\nprotanopia, deuteranopia and tritanopia alike.")]
        [SerializeField] private Color colorSafeThreat = new Color(1f, 0.32f, 0.86f);

        private GameSession session;
        private SaveService save;
        private UniversalAdditionalCameraData cameraData;
        private Light moon;
        private bool postProcessing, moonShadowsOn;
        private LightShadows moonShadows;
        private bool appliedFullscreen;
        private Vector2Int appliedResolution;
        private UIDocument[] documents = new UIDocument[0];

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
            appliedResolution = Vector2Int.zero;
            documents = FindObjectsByType<UIDocument>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Apply(settings);
            if (save != null) save.OnSettingsChanged += Apply;
        }

        private void Apply(GameSettings settings)
        {
            Shader.SetGlobalFloat(FlashDimId, 1f - settings.flashes);
            Shader.SetGlobalFloat(EffectFadeId, 1f - settings.effectOpacity);
            session.SetSpeed(settings.slowMode ? slowSpeed : 1f);
            ApplyQuality(settings.lowQuality, settings.renderScale);
            ApplyDisplay(settings);
            ApplyReadability(settings);

            // Only when the option itself changes: the player may leave fullscreen with the browser's own Esc.
            if (settings.fullscreen != appliedFullscreen)
            {
                appliedFullscreen = settings.fullscreen;
                Screen.fullScreen = settings.fullscreen;
            }
        }

        // VSync, the frame cap and the resolution: the desktop build's (a browser page keeps its own; the Editor keeps the
        // project's quality settings, so tests and Play Mode never change them).
        private void ApplyDisplay(GameSettings settings)
        {
#if !UNITY_EDITOR
            if (Application.platform == RuntimePlatform.WebGLPlayer) return;
            QualitySettings.vSyncCount = settings.vSync ? 1 : 0;
            Application.targetFrameRate = settings.frameCap > 0 ? settings.frameCap : -1;
            var wanted = new Vector2Int(settings.resolutionWidth, settings.resolutionHeight);
            if (wanted != appliedResolution)
            {
                appliedResolution = wanted;
                Resolution native = Screen.currentResolution;
                int width = wanted.x > 0 ? wanted.x : native.width, height = wanted.y > 0 ? wanted.y : native.height;
                Screen.SetResolution(width, height, Screen.fullScreenMode);
            }
#endif
        }

        private void ApplyReadability(GameSettings settings)
        {
            Color threat = colorSafeThreat;
            threat.a = settings.colorSafe ? 1f : 0f;
            Shader.SetGlobalColor(ThreatColorId, threat);
            Shader.SetGlobalFloat(ThreatContrastId, settings.highContrast ? 1f : 0f);
            foreach (UIDocument document in documents)
            {
                if (document == null) continue;
                document.rootVisualElement?.EnableInClassList(HighContrastClass, settings.highContrast);
                ScalePanel(document.panelSettings, settings.interfaceScale);
            }
        }

        // A larger interface is a smaller reference resolution: the panel scales up to fill the same screen.
        private static void ScalePanel(PanelSettings panel, float scale)
        {
            if (panel == null) return;
            if (scaledPanel != panel)
            {
                RestorePanel();
                scaledPanel = panel;
                panelReference = panel.referenceResolution;
#if UNITY_EDITOR
                UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeChanged;
                UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeChanged;
#endif
            }
            float s = Mathf.Clamp(scale, GameSettings.MinInterfaceScale, GameSettings.MaxInterfaceScale);
            var reference = new Vector2Int(Mathf.RoundToInt(panelReference.x / s), Mathf.RoundToInt(panelReference.y / s));
            if (panel.referenceResolution != reference) panel.referenceResolution = reference;
        }

        private static void RestorePanel()
        {
            if (scaledPanel != null) scaledPanel.referenceResolution = panelReference;
            scaledPanel = null;
        }

#if UNITY_EDITOR
        // The panel settings are an asset: leave it as it was when Play Mode ends.
        private static void OnPlayModeChanged(UnityEditor.PlayModeStateChange change)
        {
            if (change == UnityEditor.PlayModeStateChange.ExitingPlayMode) RestorePanel();
        }
#endif

        private void ApplyQuality(bool low, float renderScale)
        {
            if (cameraData != null) cameraData.renderPostProcessing = postProcessing && !low;
            if (moonShadowsOn) moon.shadows = low ? LightShadows.None : moonShadows;
#if !UNITY_EDITOR
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
                urp.renderScale = (low ? lowRenderScale : 1f) * Mathf.Clamp(renderScale, GameSettings.MinRenderScale, 1f);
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
