using System;
using Hordebreak.Core;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>
    /// What one weather does at full strength, and how it looks and sounds. A number left at 1 (a multiplier) or 0 (an
    /// amount) does nothing, so each weather sets only its own (GDD: "Weather system", Rules; numbers: balance sheet,
    /// Weather tab, where the names are <c>fog.enemySpeed</c> and so on).
    /// </summary>
    [Serializable]
    public sealed class WeatherSettings
    {
        [Tooltip("The name on the HUD banner.")]
        [SerializeField] private string displayName = "Weather";
        [Tooltip("The HUD forecast icon.")]
        [SerializeField] private Texture2D icon;

        [Header("Play")]
        [Tooltip("Enemy speed is multiplied by this (bosses too).")]
        [SerializeField, Range(0.1f, 1f)] private float enemySpeed = 1f;
        [Tooltip("The hero's speed is multiplied by this.")]
        [SerializeField, Range(0.1f, 1f)] private float heroSpeed = 1f;
        [Tooltip("Units around the hero that stay clear; past it the world fades into the weather. 0 = no limit.")]
        [SerializeField, Min(0f)] private float sightRadius;
        [Tooltip("Lightning weapons fire this many times as often.")]
        [SerializeField, Min(0.1f)] private float lightningRate = 1f;
        [Tooltip("Fire weapons' damage is multiplied by this.")]
        [SerializeField, Min(0f)] private float fireDamage = 1f;
        [Tooltip("Units per second flying shots (the hero's and the enemies') are pushed along the wind.")]
        [SerializeField, Min(0f)] private float shotPush;
        [Tooltip("Units per second the hero and the horde drift along the wind.")]
        [SerializeField, Min(0f)] private float drift;
        [Tooltip("Ice grip is multiplied by this: lower slides further.")]
        [SerializeField, Range(0.1f, 1f)] private float iceGrip = 1f;

        [Header("Embers (ash storm)")]
        [Tooltip("Embers per second at full strength.")]
        [SerializeField, Min(0f)] private float emberRate;
        [Tooltip("Seconds an ember's mark shows before it lands.")]
        [SerializeField, Min(0.1f)] private float emberWarning = 1f;
        [SerializeField, Min(0.1f)] private float emberRadius = 1.2f;
        [Tooltip("Embers land anywhere within this many units of the hero.")]
        [SerializeField, Min(0f)] private float emberSpread = 12f;
        [SerializeField, Min(0f)] private float emberHeroDamage = 6f;
        [SerializeField, Min(0f)] private float emberEnemyDamage = 25f;

        [Header("Look and sound")]
        [Tooltip("The sky colour at full strength (blended from the stage's).")]
        [SerializeField] private Color sky = new Color(0.04f, 0.05f, 0.06f);
        [Tooltip("The fog colour at full strength; also the colour the world fades to past the sight radius.")]
        [SerializeField] private Color fog = new Color(0.06f, 0.08f, 0.09f);
        [Tooltip("The moon's colour is multiplied by this at full strength.")]
        [SerializeField] private Color moonTint = Color.white;
        [Tooltip("The moon's strength is multiplied by this at full strength.")]
        [SerializeField, Range(0f, 2f)] private float moonDim = 1f;
        [Tooltip("The overlay's main colour (fog banks, rain, dust, smoke, snow); alpha is its strength.")]
        [SerializeField] private Color overlay = new Color(1f, 1f, 1f, 0.4f);
        [Tooltip("The overlay's second colour (rain splashes, leaves, embers, the lightning flash); alpha is its strength.")]
        [SerializeField] private Color overlayAccent = new Color(1f, 1f, 1f, 0f);
        [Tooltip("The world's colour is multiplied by this at full strength; alpha drains that share of its colour.")]
        [SerializeField] private Color grade = new Color(1f, 1f, 1f, 0f);
        [Tooltip("What settles on the ground and on top of things (snow, ash); alpha is the most of it covered.")]
        [SerializeField] private Color cover = new Color(1f, 1f, 1f, 0f);
        [Tooltip("How wet the ground and the tops of things get, 0 to 1: darker where the rain soaks in.")]
        [SerializeField, Range(0f, 1f)] private float wetness;
        [Tooltip("Seconds between lightning flashes at full strength, shortest and longest; 0 = no lightning.")]
        [SerializeField, Min(0f)] private float flashGapMin;
        [SerializeField, Min(0f)] private float flashGapMax;
        [Tooltip("How bright a lightning flash gets, 0 to 1 (Reduce flashing turns it down).")]
        [SerializeField, Range(0f, 1f)] private float flashStrength = 0.5f;
        [Tooltip("The loop that plays while it blows, louder with intensity.")]
        [SerializeField] private AudioClip loop;
        [SerializeField, Range(0f, 1f)] private float loopVolume = 0.5f;

        public string DisplayName => displayName;
        public Texture2D Icon => icon;
        public float EnemySpeed => enemySpeed;
        public float HeroSpeed => heroSpeed;
        public float SightRadius => sightRadius;
        public float LightningRate => lightningRate;
        public float FireDamage => fireDamage;
        public float ShotPush => shotPush;
        public float Drift => drift;
        public float IceGrip => iceGrip;
        public float EmberRate => emberRate;
        public float EmberWarning => emberWarning;
        public float EmberRadius => emberRadius;
        public float EmberSpread => emberSpread;
        public float EmberHeroDamage => emberHeroDamage;
        public float EmberEnemyDamage => emberEnemyDamage;
        public Color Sky => sky;
        public Color Fog => fog;
        public Color MoonTint => moonTint;
        public float MoonDim => moonDim;
        public Color Overlay => overlay;
        public Color OverlayAccent => overlayAccent;
        public Color Grade => grade;
        public Color Cover => cover;
        public float Wetness => wetness;
        public float FlashGapMin => flashGapMin;
        public float FlashGapMax => flashGapMax;
        public float FlashStrength => flashStrength;
        public AudioClip Loop => loop;
        public float LoopVolume => loopVolume;
    }

    /// <summary>
    /// The Weather system's tuning (GDD: "Weather system"; numbers: balance sheet, Weather tab): when events come and how
    /// strong they get, the speed floor, and one <see cref="WeatherSettings"/> per weather. A run without one (the lobby)
    /// has no weather. WeatherService rolls the run's weather from it.
    /// <code>
    /// WeatherSchedule schedule = WeatherSchedule.Roll(session.Random, config.Timings, run.RunDuration);
    /// WeatherSettings rain = config.For(WeatherKind.Rain);
    /// </code>
    /// </summary>
    [CreateAssetMenu(menuName = "Hordebreak/Weather Config", fileName = "WeatherConfig")]
    public sealed class WeatherConfig : ScriptableObject
    {
        [Header("Schedule")]
        [Tooltip("Seconds of notice (sky, HUD, sound) before an event.")]
        [SerializeField, Min(0f)] private float warningTime = 15f;
        [Tooltip("Seconds an event takes to reach full strength, and to fade out at its end.")]
        [SerializeField, Min(0f)] private float rampTime = 3f;
        [SerializeField, Min(1f)] private float minDuration = 60f;
        [SerializeField, Min(1f)] private float maxDuration = 75f;
        [Tooltip("Run seconds where each event's window opens (one event per window).")]
        [SerializeField] private float[] windowStarts = { 90f, 240f, 420f };
        [Tooltip("Seconds each window stays open: the event starts at a random moment inside it.")]
        [SerializeField, Min(0f)] private float windowLength = 60f;
        [Tooltip("Strength of each event in turn, 0 to 1: the night deepens.")]
        [SerializeField] private float[] strengths = { 0.7f, 0.85f, 1f };
        [Tooltip("Slowest the ground and the weather together may make anyone, as a share of their speed.")]
        [SerializeField, Range(0.1f, 1f)] private float speedFloor = 0.5f;
        [Tooltip("No event still blows this many seconds before the run length.")]
        [SerializeField, Min(0f)] private float calmBeforeDawn = 30f;
        [Header("Endless (past the run length)")]
        [SerializeField, Min(0f)] private float endlessGap = 120f;
        [SerializeField, Min(0f)] private float endlessGapShrink = 15f;
        [SerializeField, Min(0f)] private float endlessGapMin = 45f;

        [Header("Weathers")]
        [SerializeField] private WeatherSettings fog = new WeatherSettings();
        [SerializeField] private WeatherSettings rain = new WeatherSettings();
        [SerializeField] private WeatherSettings wind = new WeatherSettings();
        [SerializeField] private WeatherSettings ash = new WeatherSettings();
        [SerializeField] private WeatherSettings blizzard = new WeatherSettings();

        [Header("Shared look and sound")]
        [Tooltip("Farthest the sight radius eases in from; the screen's own reach (its corners) is used when nearer.")]
        [SerializeField, Min(1f)] private float clearSightRadius = 40f;
        [Tooltip("Units over which the world fades out past the sight radius.")]
        [SerializeField, Min(0.1f)] private float sightFade = 4f;
        [Tooltip("The ember's ground mark (gold, so it never reads as a boss warning).")]
        [SerializeField] private SpriteSheet emberMark;
        [SerializeField] private VfxCue emberLandVfx = new VfxCue();
        [SerializeField] private SfxCue emberLandSfx = new SfxCue();
        [Tooltip("The burning coal that falls onto the ember's mark (FallingEmber: head on the centre, tail back along +z).")]
        [SerializeField] private VoxelModel emberFallModel;
        [Tooltip("The cinders it sheds behind it as it falls (Fx_Cinder).")]
        [SerializeField] private VoxelModel emberTrailModel;
        [Tooltip("Seconds the ember is in the air: the last part of its mark's warning.")]
        [SerializeField, Min(0.05f)] private float emberFallSeconds = 0.55f;
        [Tooltip("Units above the ground the ember appears at.")]
        [SerializeField, Min(0f)] private float emberFallHeight = 10f;
        [Tooltip("Units it slants across the screen on the way down (it comes in from the left).")]
        [SerializeField] private float emberFallSlant = 3.5f;
        [Tooltip("The falling ember's size (its model's scale).")]
        [SerializeField, Min(0.1f)] private float emberFallScale = 1.1f;
        [Tooltip("Degrees per second the ember tumbles about its fall.")]
        [SerializeField] private float emberFallSpin = 540f;
        [Tooltip("Cinders in its trail, and the seconds between them along its path.")]
        [SerializeField, Range(0, 12)] private int emberTrailPieces = 7;
        [SerializeField, Min(0.005f)] private float emberTrailGap = 0.03f;
        [Tooltip("The rumble when a warning starts.")]
        [SerializeField] private SfxCue warningSfx = new SfxCue();
        [Tooltip("The screen overlay (Hordebreak/WeatherOverlay): fog banks, rain and splashes, gusts and leaves, smoke, ash and embers, snow.")]
        [SerializeField] private Material overlayMaterial;
        [Tooltip("Units round the hero the overlay's fog, smoke and blowing snow stay thin, so the fight stays readable.")]
        [SerializeField, Min(0f)] private float overlayClearRadius = 4f;
        [Tooltip("Units past that over which they thicken to full.")]
        [SerializeField, Min(0.1f)] private float overlayClearFade = 7f;
        [Tooltip("Seconds snow or ash takes to settle fully on the ground, and to clear after the event.")]
        [SerializeField, Min(0f)] private float coverSettleTime = 25f;
        [SerializeField, Min(0f)] private float coverClearTime = 12f;
        [Tooltip("The builder's look version: it moves an older asset onto the current look once, then leaves it to tuning.")]
        [SerializeField, HideInInspector] private int lookVersion;

        public float SpeedFloor => speedFloor;
        public float ClearSightRadius => clearSightRadius;
        public float SightFade => sightFade;
        public SpriteSheet EmberMark => emberMark;
        public VfxCue EmberLandVfx => emberLandVfx;
        public SfxCue EmberLandSfx => emberLandSfx;
        public VoxelModel EmberFallModel => emberFallModel;
        public VoxelModel EmberTrailModel => emberTrailModel;
        public float EmberFallSeconds => emberFallSeconds;
        public float EmberFallHeight => emberFallHeight;
        public float EmberFallSlant => emberFallSlant;
        public float EmberFallScale => emberFallScale;
        public float EmberFallSpin => emberFallSpin;
        public int EmberTrailPieces => emberTrailPieces;
        public float EmberTrailGap => emberTrailGap;
        public SfxCue WarningSfx => warningSfx;
        public Material OverlayMaterial => overlayMaterial;
        public float OverlayClearRadius => overlayClearRadius;
        public float OverlayClearFade => overlayClearFade;
        public float CoverSettleTime => coverSettleTime;
        public float CoverClearTime => coverClearTime;
        public int LookVersion => lookVersion;

        /// <summary>The schedule numbers for <see cref="WeatherSchedule.Roll"/>.</summary>
        public WeatherTimings Timings => new WeatherTimings
        {
            WarningTime = warningTime, RampTime = rampTime, MinDuration = minDuration, MaxDuration = maxDuration,
            WindowStarts = windowStarts, WindowLength = windowLength, Strengths = strengths, CalmBeforeDawn = calmBeforeDawn,
            EndlessGap = endlessGap, EndlessGapShrink = endlessGapShrink, EndlessGapMin = endlessGapMin
        };

        /// <summary>The settings of <paramref name="kind"/>; null for None.</summary>
        public WeatherSettings For(WeatherKind kind)
        {
            switch (kind)
            {
                case WeatherKind.Fog: return fog;
                case WeatherKind.Rain: return rain;
                case WeatherKind.Wind: return wind;
                case WeatherKind.AshStorm: return ash;
                case WeatherKind.Blizzard: return blizzard;
                default: return null;
            }
        }
    }
}
