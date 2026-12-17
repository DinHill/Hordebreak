using Hordebreak.Core;
using Hordebreak.Data;
using UnityEditor;
using UnityEngine;

namespace Hordebreak.EditorTools
{
    /// <summary>
    /// 0.0.7's Weather system as assets (GDD: "Weather system"; numbers: balance sheet, Weather tab): the shared
    /// WeatherConfig every stage run links to, and the element tags rain reads on the weapons. Tuned numbers and colours
    /// survive a rebuild; icons, sounds, the ember's mark, fall models and landing are refreshed on every build.
    /// </summary>
    public static partial class SurvivorContentBuilder
    {
        private static WeatherConfig BuildWeather()
        {
            WeatherConfig config = Asset<WeatherConfig>("Run/WeatherConfig", a =>
            {
                Set(a, ("warningTime", 15f), ("rampTime", 3f), ("minDuration", 60f), ("maxDuration", 75f), ("windowLength", 60f),
                    ("speedFloor", 0.5f), ("calmBeforeDawn", 30f), ("endlessGap", 120f), ("endlessGapShrink", 15f),
                    ("endlessGapMin", 45f), ("clearSightRadius", 40f), ("sightFade", 4f));
                Put(a, "windowStarts", new[] { 90f, 240f, 420f });
                Put(a, "strengths", new[] { 0.7f, 0.85f, 1f });

                Set(a, ("fog.displayName", "Fog"), ("fog.enemySpeed", 0.9f), ("fog.sightRadius", 12f));

                Set(a, ("rain.displayName", "Rain"), ("rain.enemySpeed", 0.8f), ("rain.heroSpeed", 0.9f),
                    ("rain.lightningRate", 1.5f), ("rain.fireDamage", 0.8f));

                Set(a, ("wind.displayName", "Wind"), ("wind.shotPush", 3f), ("wind.drift", 0.6f));

                Set(a, ("ash.displayName", "Ash storm"), ("ash.sightRadius", 16f), ("ash.emberRate", 3f), ("ash.emberWarning", 1f),
                    ("ash.emberRadius", 1.2f), ("ash.emberSpread", 12f), ("ash.emberHeroDamage", 6f), ("ash.emberEnemyDamage", 25f));

                Set(a, ("blizzard.displayName", "Blizzard"), ("blizzard.enemySpeed", 0.7f), ("blizzard.heroSpeed", 0.85f),
                    ("blizzard.sightRadius", 14f), ("blizzard.iceGrip", 0.5f));
                Looks(a);
            });

            // Looks: set when the asset is made, and once more when an older asset predates the current look.
            if (config.LookVersion < LookVersion) Looks(config);

            // Looks and sounds: refreshed on every build.
            (string field, string name)[] kinds =
                { ("fog", "Fog"), ("rain", "Rain"), ("wind", "Wind"), ("ash", "Ash"), ("blizzard", "Blizzard") };
            foreach ((string field, string name) in kinds)
                Set(config, ($"{field}.icon", Icon("Weather_" + name)), ($"{field}.loop", Clip("Weather_" + name)));
            Set(config, ("emberMark", sheets.TryGetValue("EmberMark", out SpriteSheet mark) ? mark : Sheet("Telegraph")));
            // The ember's own fall and landing (0.0.7): the EmberImpact splash sized to the ember's reach, its cinders,
            // ash and scorch; the burning coal and the cinders it sheds on the way down.
            float emberReach = Mathf.Max(0.1f, config.For(WeatherKind.AshStorm).EmberRadius);
            SetCue(config, "emberLandVfx", new VfxCue(Fx("EmberImpact"), emberReach, minInterval: 0.02f,
                sheet: Sheet("EmberImpact"), sheetScale: emberReach / 1.25f));
            Set(config, ("emberFallModel", TryModel("FallingEmber")), ("emberTrailModel", TryModel("Fx_Cinder")));
            Put(config, "emberLandSfx", Sfx(0.5f, 0.08f, 3, "Weather_Ember"));
            Put(config, "warningSfx", Sfx(0.8f, 1f, 1, "Weather_Warning"));
            Set(config, ("overlayMaterial", OverlayMaterial()));
            EditorUtility.SetDirty(config);
            return config;
        }

        private const string OverlayMaterialPath = Root + "/Art/Shaders/M_Fx_WeatherOverlay.mat";

        /// <summary>The weather overlay's material, made once from its shader (a Shader.Find would be stripped from builds).</summary>
        private static Material OverlayMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(OverlayMaterialPath);
            if (material != null) return material;
            Shader shader = Shader.Find("Hordebreak/WeatherOverlay");
            if (shader == null)
            {
                Debug.LogWarning("[Hordebreak] No shader Hordebreak/WeatherOverlay: the weather has no screen overlay.");
                return null;
            }
            material = new Material(shader) { name = "M_Fx_WeatherOverlay" };
            AssetDatabase.CreateAsset(material, OverlayMaterialPath);
            return material;
        }

        /// <summary>The look the weather is built with; raise it when <see cref="Looks"/> changes, to move older assets on.</summary>
        private const int LookVersion = 3;

        /// <summary>
        /// Every weather's look (GDD: "Weather system", Visual effects), modelled on how other games show weather: the
        /// world reacts (wet ground, settling snow and ash, a colour shift, lightning lighting the scene), the air carries
        /// layered particles that move with the world, and banks of fog, smoke and blowing snow stay thin round the hero.
        /// </summary>
        private static void Looks(WeatherConfig a)
        {
            Set(a, ("overlayClearRadius", 4f), ("overlayClearFade", 7f), ("coverSettleTime", 25f), ("coverClearTime", 12f));

            Look(a, "fog", sky: new Color(0.10f, 0.11f, 0.12f), fog: new Color(0.16f, 0.17f, 0.18f),
                moonTint: new Color(0.85f, 0.88f, 0.9f), moonDim: 0.75f, overlay: new Color(0.36f, 0.40f, 0.45f, 0.55f),
                accent: new Color(0.55f, 0.60f, 0.66f, 0.2f), grade: new Color(0.88f, 0.92f, 0.96f, 0.35f),
                cover: Color.clear, wetness: 0.2f, loopVolume: 0.45f);

            Look(a, "rain", sky: new Color(0.03f, 0.04f, 0.06f), fog: new Color(0.05f, 0.07f, 0.10f),
                moonTint: new Color(0.75f, 0.82f, 1f), moonDim: 0.7f, overlay: new Color(0.62f, 0.72f, 0.88f, 0.5f),
                accent: new Color(0.75f, 0.85f, 1f, 0.7f), grade: new Color(0.82f, 0.88f, 1f, 0.25f),
                cover: Color.clear, wetness: 0.8f, loopVolume: 0.5f);
            Set(a, ("rain.flashGapMin", 7f), ("rain.flashGapMax", 15f), ("rain.flashStrength", 0.6f));

            Look(a, "wind", sky: new Color(0.05f, 0.05f, 0.045f), fog: new Color(0.09f, 0.085f, 0.07f),
                moonTint: new Color(1f, 0.95f, 0.85f), moonDim: 0.95f, overlay: new Color(0.84f, 0.88f, 0.92f, 0.32f),
                accent: new Color(0.72f, 0.52f, 0.26f, 0.95f), grade: new Color(1f, 0.97f, 0.9f, 0.1f),
                cover: Color.clear, wetness: 0f, loopVolume: 0.5f);

            Look(a, "ash", sky: new Color(0.12f, 0.05f, 0.03f), fog: new Color(0.18f, 0.08f, 0.05f),
                moonTint: new Color(1f, 0.55f, 0.35f), moonDim: 0.8f, overlay: new Color(0.36f, 0.20f, 0.13f, 0.6f),
                accent: new Color(1f, 0.62f, 0.22f, 1f), grade: new Color(1f, 0.8f, 0.68f, 0.2f),
                cover: new Color(0.25f, 0.23f, 0.22f, 0.45f), wetness: 0f, loopVolume: 0.5f);

            Look(a, "blizzard", sky: new Color(0.12f, 0.14f, 0.17f), fog: new Color(0.30f, 0.33f, 0.37f),
                moonTint: new Color(0.85f, 0.92f, 1f), moonDim: 0.85f, overlay: new Color(0.92f, 0.95f, 1f, 0.65f),
                accent: new Color(0.78f, 0.85f, 0.95f, 0.35f), grade: new Color(0.86f, 0.92f, 1f, 0.35f),
                cover: new Color(0.46f, 0.50f, 0.58f, 0.75f), wetness: 0f, loopVolume: 0.5f);

            Set(a, ("lookVersion", LookVersion));
        }

        private static void Look(WeatherConfig config, string field, Color sky, Color fog, Color moonTint, float moonDim,
            Color overlay, Color accent, Color grade, Color cover, float wetness, float loopVolume)
        {
            Set(config, ($"{field}.sky", sky), ($"{field}.fog", fog), ($"{field}.moonTint", moonTint), ($"{field}.moonDim", moonDim),
                ($"{field}.overlay", overlay), ($"{field}.overlayAccent", accent), ($"{field}.grade", grade),
                ($"{field}.cover", cover), ($"{field}.wetness", wetness), ($"{field}.loopVolume", loopVolume));
        }

        /// <summary>Rain's weapons (GDD: "Weather system", Rain): Fire and Lightning, evolutions included. Set on every build.</summary>
        private static void TagWeaponElements()
        {
            (string path, WeaponElement element)[] tags =
            {
                ("Weapons/Fireball", WeaponElement.Fire), ("Weapons/Evolved/MeteorFall", WeaponElement.Fire),
                ("Weapons/LightningStrike", WeaponElement.Lightning), ("Weapons/Evolved/Thunderhead", WeaponElement.Lightning)
            };
            foreach ((string path, WeaponElement element) in tags)
            {
                var weapon = AssetDatabase.LoadAssetAtPath<WeaponDefinition>($"{DataDir}/{path}.asset");
                if (weapon == null) Debug.LogWarning($"[Hordebreak] No weapon at {path} to tag {element}.");
                else Set(weapon, ("element", element));
            }
        }
    }
}
