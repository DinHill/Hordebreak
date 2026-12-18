using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>
    /// Where a boss comes on screen from (GDD: "Bosses", Version_0.1 polish): anywhere round the hero except a sector
    /// straight up the screen, where the HUD's timer, boss bar and banners sit, so a boss is never first seen under
    /// them. Angles are screen angles in degrees, counter-clockwise from the screen's right (90 = up the screen).
    /// Pure, so EditMode tests cover it.
    /// <code>
    /// float screen = BossEntry.ScreenAngle(random01, waves.BossTopGap);
    /// Vector2 ground = CameraRig.ScreenToGround(GroundPlane.Direction(screen), yaw);
    /// </code>
    /// </summary>
    public static class BossEntry
    {
        /// <summary>Straight up the screen, in screen degrees.</summary>
        public const float Up = 90f;

        /// <summary>The widest half-gap allowed: past it no direction would be left.</summary>
        public const float MaxGap = 179f;

        /// <summary>
        /// A screen angle (degrees, 0..360) spread evenly over the circle outside the sector <paramref name="topGap"/>
        /// degrees either side of straight up. <paramref name="random01"/> is a uniform draw in [0, 1). A gap of 0 or
        /// less gives the whole circle.
        /// </summary>
        public static float ScreenAngle(double random01, float topGap)
        {
            float gap = Mathf.Clamp(topGap, 0f, MaxGap);
            float open = 360f - 2f * gap;
            float t = Mathf.Clamp01((float)random01);
            // Start at the gap's edge left of straight up and walk the open arc counter-clockwise round to its other edge.
            float angle = Up + gap + t * open;
            return Mathf.Repeat(angle, 360f);
        }

        /// <summary>True when <paramref name="screenAngle"/> lies inside the gap round straight up.</summary>
        public static bool InGap(float screenAngle, float topGap) =>
            Mathf.Abs(Mathf.DeltaAngle(screenAngle, Up)) < Mathf.Clamp(topGap, 0f, MaxGap);
    }
}
