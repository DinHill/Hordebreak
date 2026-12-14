using System;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// The Weather system (GDD: "Weather system"; numbers: balance sheet, Weather tab). Each stage run rolls one weather
    /// (<see cref="WeatherSchedule"/>) from the run's seed: three events that start inside their windows, warn 15 s ahead
    /// and grow stronger as the night deepens, then more past the run length. The service samples the schedule from the
    /// run clock every frame, so a pause or a level-up stops the weather and a Break's slow time or the cheat speed scales
    /// it, and gives the other services this frame's numbers: speeds through the 50% floor (<see cref="HeroSpeedOn"/>,
    /// <see cref="EnemySpeedOn"/>), the wind (<see cref="Drift"/>, <see cref="ShotPush"/>), rain's weapon factors, the
    /// blizzard's ice grip. It drops the ash storm's embers, blends the sky, fog and moon, sets the shaders' sight radius,
    /// draws the screen overlay and plays the loop. Off in a run with no <see cref="RunConfig.Weather"/> (the lobby).
    /// <code>
    /// float factor = weather != null ? weather.HeroSpeedOn(groundFactor) : groundFactor;
    /// p.Position += (p.Velocity + (weather != null ? weather.ShotPush : Vector2.zero)) * deltaTime;
    /// </code>
    /// </summary>
    public sealed class WeatherService : MonoBehaviour, IGameService, ITickService
    {
        /// <summary>How much of the weather's look the warning brings in before the event starts.</summary>
        private const float WarningLook = 0.35f;
        /// <summary>How much of the overlay and the loop the warning brings in: a first drizzle.</summary>
        private const float WarningPresence = 0.15f;
        /// <summary>The loop's share while the run is paused or on a level-up.</summary>
        private const float PausedLoop = 0.4f;
        private const float BoundsSize = 10000f;
        /// <summary>Art pixels down the screen, as in SH_Fx_WeatherOverlay: its grid scrolls with the camera on it.</summary>
        private const float ArtRows = 360f;
        /// <summary>Art pixels per unit when the camera is not orthographic (the stage camera is).</summary>
        private const float FallbackPixelsPerUnit = 24f;
        /// <summary>How much brighter the moon burns at a lightning flash's peak, so the world lights up, not just the glass.</summary>
        private const float FlashMoonBoost = 3f;
        /// <summary>Testing only: seconds of clear sky the cheat's "stop" keeps before the next event's warning can start.</summary>
        private const float CheatCalm = 60f;

        private static readonly int SightId = Shader.PropertyToID("_HordebreakWeatherSight");
        private static readonly int SightFogId = Shader.PropertyToID("_HordebreakWeatherFog");
        private static readonly int ModeId = Shader.PropertyToID("_WeatherMode");
        private static readonly int ColorId = Shader.PropertyToID("_WeatherColor");
        private static readonly int IntensityId = Shader.PropertyToID("_WeatherIntensity");
        private static readonly int WindId = Shader.PropertyToID("_WeatherWind");
        private static readonly int AccentId = Shader.PropertyToID("_WeatherAccent");
        private static readonly int GroundId = Shader.PropertyToID("_WeatherGround");
        private static readonly int GroundUpId = Shader.PropertyToID("_WeatherGroundUp");
        private static readonly int ScrollId = Shader.PropertyToID("_WeatherScroll");
        private static readonly int ClearId = Shader.PropertyToID("_WeatherClear");
        private static readonly int GradeId = Shader.PropertyToID("_HordebreakWeatherGrade");
        private static readonly int CoverId = Shader.PropertyToID("_HordebreakWeatherCover");
        private static readonly int WetId = Shader.PropertyToID("_HordebreakWeatherWet");
        private static readonly int FlashDimId = Shader.PropertyToID("_HordebreakFlashDim");

        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartWeather;
        [SerializeField] private int tickPriority = ServicePriorities.TickWeather;

        private GameSession session;
        private PlayerService player;
        private TelegraphService telegraphs;
        private AudioService audioService;
        private CameraFollow follow;
        private Light moon;
        private WeatherConfig config;
        private WeatherSchedule schedule;
        private WeatherSettings settings;
        private System.Random random;
        private WeatherSample now;
        private WeatherPhase lastPhase;
        private int windEvent = -1;
        private Vector2 wind = Vector2.right;
        private float emberCarry, look;
        // What has settled on the world (snow or ash) and how wet it is, 0 to 1; the lightning's clock.
        private float cover, wet;
        private bool flashArmed;
        private float flashWait, flashAge = float.PositiveInfinity, flash;

        // The stage's own night, blended toward the weather's.
        private Color baseSky, baseFog, baseMoonColor;
        private float baseMoonIntensity;
        private bool hasBase;

        private Mesh overlayMesh;
        private MaterialPropertyBlock overlayProperties;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        /// <summary>False in a run with no WeatherConfig (the lobby): every number below is neutral.</summary>
        public bool Enabled => schedule != null && schedule.Kind != WeatherKind.None;

        /// <summary>The run's weather; None when off.</summary>
        public WeatherKind Kind => schedule != null ? schedule.Kind : WeatherKind.None;

        /// <summary>The run's weather settings (name, icon, numbers); null when off.</summary>
        public WeatherSettings Settings => settings;

        /// <summary>The weather this frame: phase, event, seconds to the next, intensity.</summary>
        public WeatherSample Now => now;

        /// <summary>The strength the current or coming event reaches, 0 to 1.</summary>
        public float NextStrength => schedule != null && now.EventIndex >= 0 ? schedule.EventAt(now.EventIndex).Strength : 0f;

        /// <summary>The wind's direction on the ground this event (a unit vector).</summary>
        public Vector2 WindDirection => wind;

        /// <summary>Velocity the hero and the horde drift at along the wind, units per second.</summary>
        public Vector2 Drift { get; private set; }

        /// <summary>Velocity flying shots are pushed at along the wind, units per second.</summary>
        public Vector2 ShotPush { get; private set; }

        /// <summary>Lightning weapons' fire rate is multiplied by this (rain).</summary>
        public float LightningRate { get; private set; } = 1f;

        /// <summary>Fire weapons' damage is multiplied by this (rain).</summary>
        public float FireDamage { get; private set; } = 1f;

        /// <summary>Ice grip is multiplied by this (blizzard).</summary>
        public float IceGrip { get; private set; } = 1f;

        private float heroSpeed = 1f, enemySpeed = 1f;

        /// <summary>Raised when the weather's phase changes (a warning starts, an event starts or ends).</summary>
        public event Action<WeatherPhase> OnPhaseChanged;

        /// <summary>The hero's speed factor on ground of <paramref name="groundFactor"/>, with the weather, never below the floor.</summary>
        public float HeroSpeedOn(float groundFactor) =>
            heroSpeed >= 1f ? groundFactor : WeatherEffects.StackSpeed(groundFactor, heroSpeed, config.SpeedFloor);

        /// <summary>An enemy's speed factor on ground of <paramref name="groundFactor"/>, with the weather, never below the floor.</summary>
        public float EnemySpeedOn(float groundFactor) =>
            enemySpeed >= 1f ? groundFactor : WeatherEffects.StackSpeed(groundFactor, enemySpeed, config.SpeedFloor);

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            ResetGlobals();
            schedule = null;
            settings = null;
            now = new WeatherSample { Phase = WeatherPhase.Clear, EventIndex = -1, SecondsToNext = float.PositiveInfinity };
            ClearNumbers();
            config = session.Config != null ? session.Config.Weather : null;
            if (config == null) return;

            services.TryGet(out player);
            services.TryGet(out telegraphs);
            services.TryGet(out audioService);
            services.TryGet(out follow);
            if (services.TryGet(out StageService stage)) moon = stage.Moon;

            // The weather keeps its own generator, seeded once from the run's, so embers and wind never shift the rest.
            schedule = WeatherSchedule.Roll(session.Random, config.Timings, session.Config.RunDuration);
            random = new System.Random(session.Random.Next());
            settings = config.For(schedule.Kind);
            lastPhase = WeatherPhase.Clear;
            windEvent = -1;
            emberCarry = look = cover = wet = flash = 0f;
            flashArmed = false;
            flashAge = float.PositiveInfinity;
            hasBase = false;
            if (overlayMesh == null) overlayMesh = FullScreenTriangle();
            overlayProperties ??= new MaterialPropertyBlock();
            Debug.Log($"[Hordebreak] Weather: {schedule.Kind}, events at " + DescribeEvents());
        }

        public void Tick(float deltaTime)
        {
            if (schedule == null || settings == null) return;
            CaptureBase();

            now = RunPhaseRules.IsOver(session.Phase)
                ? new WeatherSample { Phase = WeatherPhase.Clear, EventIndex = -1, SecondsToNext = float.PositiveInfinity }
                : schedule.Sample(session.Elapsed);
            if (now.Phase != lastPhase)
            {
                if (now.Phase == WeatherPhase.Warning) audioService?.Play(config.WarningSfx);
                lastPhase = now.Phase;
                OnPhaseChanged?.Invoke(now.Phase);
            }
            if (now.Phase == WeatherPhase.Active && now.EventIndex != windEvent)
            {
                windEvent = now.EventIndex;
                WeatherEffects.WindDirection((float)random.NextDouble(), out float x, out float y);
                wind = new Vector2(x, y);
            }

            float i = now.Phase == WeatherPhase.Active ? now.Intensity : 0f;
            heroSpeed = WeatherEffects.Scaled(settings.HeroSpeed, i);
            enemySpeed = WeatherEffects.Scaled(settings.EnemySpeed, i);
            LightningRate = WeatherEffects.Scaled(settings.LightningRate, i);
            FireDamage = WeatherEffects.Scaled(settings.FireDamage, i);
            IceGrip = WeatherEffects.Scaled(settings.IceGrip, i);
            Drift = wind * WeatherEffects.Scaled(0f, settings.Drift, i);
            ShotPush = wind * WeatherEffects.Scaled(0f, settings.ShotPush, i);

            if (session.IsRunning) DropEmbers(i, deltaTime);
            TickLightning(i, deltaTime);
            UpdateLook(deltaTime);
        }

        /// <summary>
        /// Testing only (the cheat panel): <paramref name="kind"/> blows now at full strength, and keeps blowing until
        /// <see cref="CheatStop"/>. A weather already blowing turns into this one without ramping in again.
        /// </summary>
        public void CheatStart(WeatherKind kind)
        {
            if (schedule == null || config == null || kind == WeatherKind.None) return;
            schedule.SetKind(kind);
            settings = config.For(kind);
            schedule.HoldAt(session.Elapsed);
            windEvent = -1;
            flashArmed = false;
            Debug.Log($"[Hordebreak] Cheat: {kind} blows until stopped.");
        }

        /// <summary>
        /// Testing only (the cheat panel): the weather fades out now (or a warning is called off), and the next event
        /// waits at least a minute.
        /// </summary>
        public void CheatStop()
        {
            if (schedule == null) return;
            schedule.EndAt(session.Elapsed, CheatCalm);
            Debug.Log("[Hordebreak] Cheat: weather stopped.");
        }

        /// <summary>Testing only (the cheat panel): the next event's warning starts now.</summary>
        public void CheatWarnNow() => schedule?.StartNextAt(session.Elapsed + (config != null ? config.Timings.WarningTime : 0f));

        // ---------------- Ash storm ----------------

        private void DropEmbers(float intensity, float deltaTime)
        {
            if (telegraphs == null || player == null || settings.EmberRate <= 0f) return;
            int count = WeatherEffects.EmbersDue(ref emberCarry, settings.EmberRate, intensity, deltaTime);
            for (int n = 0; n < count; n++)
            {
                WeatherEffects.EmberOffset((float)random.NextDouble(), (float)random.NextDouble(), settings.EmberSpread, out float x, out float y);
                telegraphs.Ember(player.Position + new Vector2(x, y), settings.EmberRadius, settings.EmberWarning,
                    settings.EmberHeroDamage, settings.EmberEnemyDamage, config.EmberLandVfx, config.EmberLandSfx);
            }
        }

        // ---------------- Lightning (rain) ----------------

        // A flash now and then while a storm with lightning blows: the first comes within half a gap of the start.
        private void TickLightning(float intensity, float deltaTime)
        {
            flashAge += deltaTime;
            if (settings.FlashGapMax <= 0f || intensity <= 0f)
            {
                flashArmed = false;
            }
            else
            {
                if (!flashArmed)
                {
                    flashArmed = true;
                    flashWait = NextFlashGap(intensity) * 0.5f;
                }
                flashWait -= deltaTime;
                if (flashWait <= 0f)
                {
                    flashAge = 0f;
                    flashWait = NextFlashGap(intensity);
                }
            }
            // Reduce flashing (the Hit flashes option) turns the lightning down with every other flash.
            float allowed = 1f - Mathf.Clamp01(Shader.GetGlobalFloat(FlashDimId));
            flash = WeatherEffects.FlashCurve(flashAge) * settings.FlashStrength * allowed;
        }

        private float NextFlashGap(float intensity) =>
            WeatherEffects.FlashGap((float)random.NextDouble(), settings.FlashGapMin, settings.FlashGapMax, intensity);

        // ---------------- Look and sound ----------------

        private void CaptureBase()
        {
            if (hasBase) return;
            hasBase = true;
            baseFog = RenderSettings.fogColor;
            Camera view = follow != null ? follow.View : null;
            baseSky = view != null ? view.backgroundColor : baseFog;
            baseMoonColor = moon != null ? moon.color : Color.white;
            baseMoonIntensity = moon != null ? moon.intensity : 1f;
        }

        private void UpdateLook(float deltaTime)
        {
            // The look follows the warning in, then the event's intensity, holding the warning's share until the ramp
            // passes it, so the sky never dips as the event starts.
            float strength = NextStrength;
            float target;
            float presence;
            switch (now.Phase)
            {
                case WeatherPhase.Warning:
                    target = WarningLook * strength * now.WarningProgress;
                    presence = WarningPresence * strength * now.WarningProgress;
                    break;
                case WeatherPhase.Active:
                    WeatherEvent e = schedule.EventAt(now.EventIndex);
                    bool rising = session.Elapsed - e.Start < e.Duration * 0.5f;
                    target = rising ? Mathf.Max(now.Intensity, WarningLook * strength) : now.Intensity;
                    presence = rising ? Mathf.Max(now.Intensity, WarningPresence * strength) : now.Intensity;
                    break;
                default:
                    target = presence = 0f;
                    break;
            }
            look = Mathf.MoveTowards(look, target, deltaTime / Mathf.Max(0.1f, config.Timings.RampTime));

            Color fog = Color.Lerp(baseFog, settings.Fog, look);
            RenderSettings.fogColor = fog;
            Camera view = follow != null ? follow.View : null;
            if (view != null) view.backgroundColor = Color.Lerp(baseSky, settings.Sky, look);
            if (moon != null)
            {
                moon.color = baseMoonColor * Color.Lerp(Color.white, settings.MoonTint, look);
                moon.intensity = baseMoonIntensity * Mathf.Lerp(1f, settings.MoonDim, look) * (1f + flash * FlashMoonBoost);
            }

            // The world takes the weather: a colour shift with the look, snow or ash settling slowly, rain soaking in.
            Color grade = settings.Grade;
            Shader.SetGlobalVector(GradeId, new Vector4((grade.r - 1f) * look, (grade.g - 1f) * look, (grade.b - 1f) * look, grade.a * look));
            cover = WeatherEffects.Settle(cover, settings.Cover.a * look, config.CoverSettleTime, config.CoverClearTime, deltaTime);
            wet = WeatherEffects.Settle(wet, settings.Wetness * look, config.Timings.RampTime * 2f, config.CoverClearTime, deltaTime);
            // A global colour is not converted for the linear project as a material's is: pass it linear, so the
            // cover shows as the colour picked.
            Color settled = settings.Cover.linear;
            settled.a = cover;
            Shader.SetGlobalColor(CoverId, settled);
            Shader.SetGlobalFloat(WetId, wet);

            bool sight = settings.SightRadius > 0f && now.Phase == WeatherPhase.Active && now.Intensity > 0f;
            float radius = WeatherEffects.SightRadius(ClearSight(view), settings.SightRadius, now.Intensity);
            Shader.SetGlobalVector(SightId, new Vector4(radius, config.SightFade, sight ? 1f : 0f, 0f));
            Shader.SetGlobalColor(SightFogId, fog);

            float loop = settings.LoopVolume * presence * (session.IsRunning ? 1f : PausedLoop);
            audioService?.Ambience(settings.Loop, loop);

            if (presence > 0f || flash > 0f) DrawOverlay(view, presence);
        }

        // Where the sight radius eases in from: the screen's own reach (its corners, on the ground), so the fog starts
        // closing in the moment the event does; never past the config's limit.
        private float ClearSight(Camera view)
        {
            if (follow == null || view == null || follow.Settings == null) return config.ClearSightRadius;
            CameraConfig camera = follow.Settings;
            return Mathf.Min(config.ClearSightRadius, CameraRig.VisibleGroundRadius(camera.Pitch, camera.VisibleHeight, view.aspect));
        }

        private void DrawOverlay(Camera view, float intensity)
        {
            Material material = config.OverlayMaterial;
            if (material == null || view == null || overlayMesh == null) return;
            Vector3 onScreen = view.transform.InverseTransformDirection(GroundPlane.ToWorld(wind, 0f));
            Vector2 screenWind = new Vector2(onScreen.x, onScreen.y);
            if (screenWind.sqrMagnitude < 1e-6f) screenWind = Vector2.right;
            Vector3 groundWind = GroundPlane.ToWorld(wind, 0f);
            Vector3 g0 = OnGround(view, 0f, 0f), right = OnGround(view, 1f, 0f) - g0, up = OnGround(view, 0f, 1f) - g0;
            float pixelsPerUnit = view.orthographic ? ArtRows / (2f * view.orthographicSize) : FallbackPixelsPerUnit;
            Vector3 camera = view.transform.position;
            float scrollX = Vector3.Dot(camera, view.transform.right) * pixelsPerUnit;
            float scrollY = Vector3.Dot(camera, view.transform.up) * pixelsPerUnit;

            overlayProperties.SetFloat(ModeId, OverlayMode(schedule.Kind));
            overlayProperties.SetColor(ColorId, settings.Overlay);
            overlayProperties.SetColor(AccentId, settings.OverlayAccent);
            overlayProperties.SetFloat(IntensityId, intensity);
            screenWind.Normalize();
            overlayProperties.SetVector(WindId, new Vector4(screenWind.x, screenWind.y, groundWind.x, groundWind.z));
            overlayProperties.SetVector(GroundId, new Vector4(g0.x, g0.z, right.x, right.z));
            overlayProperties.SetVector(GroundUpId, new Vector4(up.x, up.z, 0f, 0f));
            overlayProperties.SetVector(ScrollId, new Vector4(scrollX, scrollY, flash, 0f));
            overlayProperties.SetVector(ClearId, new Vector4(config.OverlayClearRadius, config.OverlayClearFade, 0f, 0f));
            var draw = new RenderParams(material)
            {
                camera = view,
                matProps = overlayProperties,
                worldBounds = new Bounds(view.transform.position, Vector3.one * BoundsSize),
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                layer = view.gameObject.layer
            };
            Graphics.RenderMesh(draw, overlayMesh, 0, Matrix4x4.identity);
        }

        private static float OverlayMode(WeatherKind kind)
        {
            switch (kind)
            {
                case WeatherKind.Fog: return 1f;
                case WeatherKind.Rain: return 2f;
                case WeatherKind.Wind: return 3f;
                case WeatherKind.AshStorm: return 4f;
                case WeatherKind.Blizzard: return 5f;
                default: return 0f;
            }
        }

        // Where a point of the screen (viewport, 0..1) lands on the ground (height 0).
        private static Vector3 OnGround(Camera view, float x, float y)
        {
            Ray ray = view.ViewportPointToRay(new Vector3(x, y, 0f));
            if (Mathf.Abs(ray.direction.y) < 1e-4f) return ray.origin;
            return ray.origin + ray.direction * (-ray.origin.y / ray.direction.y);
        }

        // One triangle that covers the screen; its positions are clip space (the overlay shader passes them through).
        private static Mesh FullScreenTriangle()
        {
            var mesh = new Mesh { name = "WeatherOverlay_Triangle" };
            mesh.vertices = new[] { new Vector3(-1f, -1f, 0f), new Vector3(3f, -1f, 0f), new Vector3(-1f, 3f, 0f) };
            mesh.triangles = new[] { 0, 1, 2 };
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * BoundsSize);
            return mesh;
        }

        private void ClearNumbers()
        {
            heroSpeed = enemySpeed = 1f;
            LightningRate = FireDamage = IceGrip = 1f;
            Drift = ShotPush = Vector2.zero;
        }

        private static void ResetGlobals()
        {
            Shader.SetGlobalVector(SightId, Vector4.zero);
            Shader.SetGlobalColor(SightFogId, Color.clear);
            Shader.SetGlobalVector(GradeId, Vector4.zero);
            Shader.SetGlobalColor(CoverId, Color.clear);
            Shader.SetGlobalFloat(WetId, 0f);
        }

        private string DescribeEvents()
        {
            var text = new System.Text.StringBuilder();
            for (int k = 0; k < schedule.RegularCount; k++)
            {
                WeatherEvent e = schedule.EventAt(k);
                if (k > 0) text.Append(", ");
                text.Append($"{e.Start:0}s for {e.Duration:0}s at {e.Strength:P0}");
            }
            return text.ToString();
        }

        // Shader globals outlive the scene: a stage left mid-fog must not carry it into the lobby.
        private void OnDestroy()
        {
            ResetGlobals();
            if (overlayMesh != null) Destroy(overlayMesh);
        }
    }
}
