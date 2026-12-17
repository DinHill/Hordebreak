using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>
    /// The pixel art grid and the heights things are drawn at. Every sprite is drawn at one scale
    /// (<see cref="PixelsPerUnit"/> art pixels per world unit), and the 3D scene renders at a resolution where one art
    /// pixel is about one rendered pixel at the player. The camera looks down at an angle, so the depth buffer sorts
    /// upright sprites and voxel props by where they stand; the small heights below only keep flat ground layers apart.
    /// <code>
    /// batch.Add(enemy.Position, PixelGrid.ActorLayer, frame);       // stands on the ground
    /// shadows.Add(enemy.Position, PixelGrid.ShadowLayer, 0);         // lies on the ground, over decals
    /// </code>
    /// </summary>
    public static class PixelGrid
    {
        /// <summary>Art pixels per world unit, for every sheet. The hero is 41 px tall: about 1.7 units.</summary>
        public const int PixelsPerUnit = 24;

        // Flat layers, lying on the ground, bottom to top: far enough apart not to z-fight at the camera's distance.
        public const float GroundLayer = 0f;
        /// <summary>The top of the flat hazard tiles (water, ash, ice): squashed under the decals, so auras, shadows and
        /// warning marks draw over a patch, not under it. Edge rims sit a hair above it.</summary>
        public const float TerrainLayer = 0.01f;
        public const float DecalLayer = 0.02f;
        public const float LightLayer = 0.04f;
        public const float ShadowLayer = 0.06f;

        // Upright layers: the height of the sprite's pivot above the ground.
        /// <summary>Bodies and props stand with their feet on the ground.</summary>
        public const float ActorLayer = 0f;
        /// <summary>Projectiles fly at about chest height.</summary>
        public const float ProjectileLayer = 0.6f;
        /// <summary>Effects are centred a little above the ground.</summary>
        public const float VfxLayer = 0.3f;

        /// <summary><paramref name="value"/> rounded to the nearest multiple of <paramref name="step"/>.</summary>
        public static float Snap(float value, float step) => step > 0f ? Mathf.Round(value / step) * step : value;

        /// <summary>A ground point snapped to the art pixel grid, so sprites never land between pixels.</summary>
        public static Vector2 Snap(Vector2 point) =>
            new Vector2(Snap(point.x, 1f / PixelsPerUnit), Snap(point.y, 1f / PixelsPerUnit));
    }
}
