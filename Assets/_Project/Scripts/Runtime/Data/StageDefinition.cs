using System;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>
    /// A place's light and air: the night sky behind the map, the fog that fades into it, the moon (colour, angle,
    /// strength) and the stage's accent colour (its lobby portal and card). Applied when the scene starts by
    /// StageService, and baked into the scene by the content builder so the Editor shows the same night.
    /// </summary>
    [Serializable]
    public sealed class StageMood
    {
        [Tooltip("The camera's clear colour: the night past the edge of the map.")]
        [SerializeField] private Color sky = new Color(0.035f, 0.05f, 0.055f);
        [SerializeField] private Color fog = new Color(0.05f, 0.075f, 0.09f);
        [Tooltip("Linear fog, in world units from the camera.")]
        [SerializeField, Min(0f)] private float fogStart = 34f;
        [SerializeField, Min(1f)] private float fogEnd = 68f;
        [SerializeField] private Color moonColor = new Color(0.72f, 0.82f, 1f);
        [Tooltip("The moon's rotation in degrees: high behind the camera's left keeps fronts lit and shadows falling up the screen.")]
        [SerializeField] private Vector3 moonAngles = new Vector3(55f, 35f, 0f);
        [SerializeField, Min(0f)] private float moonIntensity = 1.1f;
        [Tooltip("The stage's own colour: its lobby portal and the accent of its card.")]
        [SerializeField] private Color accent = new Color(0.34f, 0.79f, 0.75f);

        public StageMood() { }

        public StageMood(Color sky, Color fog, float fogStart, float fogEnd, Color moonColor, Vector3 moonAngles, float moonIntensity, Color accent)
        {
            this.sky = sky;
            this.fog = fog;
            this.fogStart = fogStart;
            this.fogEnd = fogEnd;
            this.moonColor = moonColor;
            this.moonAngles = moonAngles;
            this.moonIntensity = moonIntensity;
            this.accent = accent;
        }

        public Color Sky => sky;
        public Color Fog => fog;
        public float FogStart => fogStart;
        public float FogEnd => Mathf.Max(fogEnd, fogStart + 1f);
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

        public string DisplayName => displayName;
        public string Tagline => tagline;
        public string Hazard => hazard;
        public string SceneName => sceneName;
        public RunConfig Run => run;
        public StageMood Mood => mood;
    }
}
