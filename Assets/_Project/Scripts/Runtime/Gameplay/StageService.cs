using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// The place this scene is: a stage or the lobby. When the scene starts it sets the night to the stage's
    /// <see cref="StageMood"/> (sky, fog, moon); when a run is over, Esc goes back to the lobby. Other services read
    /// <see cref="Stage"/> to show its name. Design: GDD, "Stages" and "Lobby".
    /// <code>
    /// services.Get&lt;StageService&gt;().Enter(stage);   // the lobby's gates
    /// services.Get&lt;StageService&gt;().ReturnToLobby(); // the end-of-run screen
    /// </code>
    /// </summary>
    public sealed class StageService : MonoBehaviour, IGameService, ITickService
    {
        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartStage;
        [SerializeField] private int tickPriority = ServicePriorities.TickStage;

        [Header("Place")]
        [Tooltip("The stage (or the lobby) this scene is.")]
        [SerializeField] private StageDefinition stage;
        [Tooltip("Every stage and the lobby: where Esc goes after a run.")]
        [SerializeField] private StageCatalog catalog;

        [Header("Scene")]
        [Tooltip("The moon: the scene's directional light.")]
        [SerializeField] private Light moon;

        private GameSession session;
        private bool leaving;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        /// <summary>The place this scene is. Null on a scene not set up by the content builder.</summary>
        public StageDefinition Stage => stage;
        public StageCatalog Catalog => catalog;

        /// <summary>The moon: the scene's directional light (null if none is set).</summary>
        public Light Moon => moon;

        /// <summary>True in the lobby (the catalog's lobby), false on a stage.</summary>
        public bool IsLobby => catalog != null && stage != null && catalog.Lobby == stage;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            leaving = false;
            if (stage == null) return;
            bool hasCamera = services.TryGet(out CameraFollow follow);
            Camera view = hasCamera ? follow.View : Camera.main;
            ApplyMood(stage.Mood, hasCamera ? follow.Settings : null, moon, view);
        }

        public void Tick(float deltaTime)
        {
            if (leaving || IsLobby) return;
            if (RunPhaseRules.IsOver(session.Phase) && GameInput.PausePressed) ReturnToLobby();
        }

        /// <summary>Loads <paramref name="target"/>'s scene.</summary>
        public void Enter(StageDefinition target)
        {
            if (leaving || target == null) return;
            leaving = SceneFlow.Load(target.SceneName);
        }

        /// <summary>Loads the lobby. Does nothing without a catalog.</summary>
        public void ReturnToLobby()
        {
            if (catalog != null) Enter(catalog.Lobby);
        }

        /// <summary>
        /// Sets the sky colour, the fog's colour and the moon from <paramref name="mood"/>, and the linear fog's distances
        /// from the shared <paramref name="camera"/> settings (left as they are when it is null). Null light or view are skipped.
        /// </summary>
        public static void ApplyMood(StageMood mood, CameraConfig camera, Light moon, Camera view)
        {
            if (mood == null) return;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = mood.Fog;
            if (camera != null)
            {
                RenderSettings.fogStartDistance = camera.FogStart;
                RenderSettings.fogEndDistance = camera.FogEnd;
            }
            if (view != null)
            {
                view.clearFlags = CameraClearFlags.SolidColor;
                view.backgroundColor = mood.Sky;
            }
            if (moon != null)
            {
                moon.transform.rotation = Quaternion.Euler(mood.MoonAngles);
                moon.color = mood.MoonColor;
                moon.intensity = mood.MoonIntensity;
            }
        }
    }
}
