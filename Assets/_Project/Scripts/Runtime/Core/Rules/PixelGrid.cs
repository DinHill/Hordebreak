using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>
    /// The pixel art grid. Every sprite is drawn at one scale (<see cref="PixelsPerUnit"/> art pixels per world unit) and
    /// the camera shows a whole number of screen pixels per art pixel (the zoom), so no art pixel is ever stretched.
    /// The camera looks straight down at the XZ ground, so draw order is height: each layer has a band of heights and,
    /// inside the actor band, things lower on screen (smaller z) sit higher, in front.
    /// </summary>
    public static class PixelGrid
    {
        /// <summary>Art pixels per world unit, for every sheet. The hero is 35 px tall: about 1.5 units.</summary>
        public const int PixelsPerUnit = 24;

        // Draw heights, bottom to top. The actor band is sorted by ground z (see SortHeight).
        public const float GroundLayer = 0f;
        public const float DecalLayer = 0.02f;
        public const float LightLayer = 0.04f;
        public const float ShadowLayer = 0.06f;
        public const float ActorLayer = 0.4f;
        public const float ProjectileLayer = 0.8f;
        public const float VfxLayer = 0.9f;

        /// <summary>How far from the origin actor sorting stays exact; past it, things share the edge height.</summary>
        public const float SortRange = 250f;
        private const float SortStep = 0.0004f;

        /// <summary>The integer zoom that shows about <paramref name="visibleUnits"/> world units of height. At least 1.</summary>
        public static int ZoomFor(int screenHeight, int pixelsPerUnit, float visibleUnits)
        {
            if (screenHeight <= 0 || pixelsPerUnit <= 0 || visibleUnits <= 0f) return 1;
            return Mathf.Max(1, Mathf.RoundToInt(screenHeight / (pixelsPerUnit * visibleUnits)));
        }

        /// <summary>The orthographic size (half the view height in units) at that zoom.</summary>
        public static float OrthographicSize(int screenHeight, int pixelsPerUnit, int zoom) =>
            screenHeight / (2f * pixelsPerUnit * Mathf.Max(1, zoom));

        /// <summary><paramref name="value"/> rounded to the nearest multiple of <paramref name="step"/>.</summary>
        public static float Snap(float value, float step) => step > 0f ? Mathf.Round(value / step) * step : value;

        /// <summary>A ground point snapped to the art pixel grid, so sprites never land between pixels.</summary>
        public static Vector2 Snap(Vector2 point) =>
            new Vector2(Snap(point.x, 1f / PixelsPerUnit), Snap(point.y, 1f / PixelsPerUnit));

        /// <summary>The draw height of something standing at ground z <paramref name="groundZ"/> in a layer.</summary>
        public static float SortHeight(float layer, float groundZ) =>
            layer - Mathf.Clamp(groundZ, -SortRange, SortRange) * SortStep;
    }
}
