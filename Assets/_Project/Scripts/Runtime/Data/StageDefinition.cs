using System;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>
    /// A place's light and air: the night sky behind the map, the colour of the fog that fades into it, the moon (colour,
    /// angle, strength) and the stage's accent colour (its lobby portal and card). Where the fog starts and ends belongs
    /// to the shared camera (CameraConfig), so every stage is seen the same way. Applied when the scene starts by
    /// StageService, and baked into the scene by the content builder so the Editor shows the same night.
    /// </summary>
    [Serializable]
    public sealed class StageMood
    {
        [Tooltip("The camera's clear colour: the night past the edge of the map.")]
        [SerializeField] private Color sky = new Color(0.035f, 0.05f, 0.055f);
        [Tooltip("The fog's colour. Its distances are the shared camera's (CameraConfig).")]
        [SerializeField] private Color fog = new Color(0.05f, 0.075f, 0.09f);
        [SerializeField] private Color moonColor = new Color(0.72f, 0.82f, 1f);
        [Tooltip("The moon's rotation in degrees: high behind the camera's left keeps fronts lit and shadows falling up the screen.")]
        [SerializeField] private Vector3 moonAngles = new Vector3(55f, 35f, 0f);
        [SerializeField, Min(0f)] private float moonIntensity = 1.1f;
        [Tooltip("The stage's own colour: its lobby portal and the accent of its card.")]
        [SerializeField] private Color accent = new Color(0.34f, 0.79f, 0.75f);

        public StageMood() { }

        public StageMood(Color sky, Color fog, Color moonColor, Vector3 moonAngles, float moonIntensity, Color accent)
        {
            this.sky = sky;
            this.fog = fog;
            this.moonColor = moonColor;
            this.moonAngles = moonAngles;
            this.moonIntensity = moonIntensity;
            this.accent = accent;
        }

        public Color Sky => sky;
        public Color Fog => fog;
        public Color MoonColor => moonColor;
        public Vector3 MoonAngles => moonAngles;
        public float MoonIntensity => moonIntensity;
        public Color Accent => accent;
    }

    /// <summary>
    /// One place the hero can go: a stage (a ten-minute run with its own map, monsters and hazard) or the lobby the
    /// stages are chosen from. Its scene holds the map; its <see cref="Run"/> holds the run's tuning.
    /// Design: GDD, "Stages" and "Lobby".
    /// </summary>
    [CreateAssetMenu(menuName = "Hordebreak/Stage", fileName = "Stage")]
    public sealed class StageDefinition : ScriptableObject
    {
        [SerializeField] private string displayName = "Stage";
        [Tooltip("One line under the name on the lobby card.")]
        [SerializeField, TextArea(1, 3)] private string tagline = "";
        [Tooltip("What the ground does, in a few words, for the lobby card. Empty when it does nothing.")]
        [SerializeField] private string hazard = "";
        [Tooltip("The scene to load, by name. It must be in the build profile's scene list.")]
        [SerializeField] private string sceneName = "";
        [Tooltip("The run's tuning: player, waves, map, weapons, upgrades.")]
        [SerializeField] private RunConfig run;
        [SerializeField] private StageMood mood = new StageMood();
        [Tooltip("The stage's music in three stems (calm, drums, full) that build as the night goes on.")]
        [SerializeField] private MusicTrack music = new MusicTrack();
        [Tooltip("0.1: how far past the hero the camera looks, in ground units up the screen. 0 centres the hero; the lobby looks towards its ring of gates.")]
        [SerializeField, Min(0f)] private float cameraLead;
        [Tooltip("0.1 polish: how high the floor the hero walks on stands above the ground, in world units. 0 on the stages; the lobby's plaza is one voxel tall, so what lies flat under the hero (its ring, its shadow) is lifted onto it.")]
        [SerializeField, Min(0f)] private float floorHeight;

        public string DisplayName => displayName;
        public string Tagline => tagline;
        public string Hazard => hazard;
        public string SceneName => sceneName;
        public RunConfig Run => run;
        public StageMood Mood => mood;
        public MusicTrack Music => music;
        /// <summary>Ground units the camera looks past the hero, up the screen (0: the hero in the middle).</summary>
        public float CameraLead => cameraLead;
        /// <summary>World units the walkable floor stands above the ground: flat things under the hero are drawn this much higher.</summary>
        public float FloorHeight => floorHeight;
    }
}
