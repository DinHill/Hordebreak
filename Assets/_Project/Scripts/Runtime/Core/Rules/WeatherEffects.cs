using System;

namespace Hordebreak.Core
{
    /// <summary>
    /// The weather's formulas (GDD: "Weather system", Formulas), with no scene in sight. A weather's number is written at
    /// full strength (rain's 0.8 enemy speed); <see cref="Scaled"/> eases it in by the event's intensity. Speeds from the
    /// ground and from the weather multiply, but never below the floor (<see cref="StackSpeed"/>).
    /// <code>
    /// float weather = WeatherEffects.Scaled(0.8f, sample.Intensity);              // rain, enemies
    /// float speed = WeatherEffects.StackSpeed(terrain.SpeedFactor(ground), weather, 0.5f);
    /// float push = WeatherEffects.Scaled(0f, 3f, sample.Intensity);              // wind, units per second
    /// int embers = WeatherEffects.EmbersDue(ref carry, 3f, sample.Intensity, deltaTime);
    /// </code>
    /// </summary>
    public static class WeatherEffects
    {
        /// <summary>
        /// A multiplier eased in by intensity: 1 − (1 − m) × i. At intensity 0 it is 1 (no effect), at 1 it is
        /// <paramref name="multiplier"/>. Example: <c>Scaled(0.8f, 0.5f)</c> is 0.9.
        /// </summary>
        public static float Scaled(float multiplier, float intensity) => 1f - (1f - multiplier) * Clamp01(intensity);

        /// <summary>
        /// A value eased from <paramref name="clear"/> (intensity 0) to <paramref name="full"/> (intensity 1). Used for
        /// amounts that start at 0, such as the wind push, and for the sight radius.
        /// Example: <c>Scaled(0f, 3f, 0.7f)</c> is 2.1.
        /// </summary>
        public static float Scaled(float clear, float full, float intensity) => clear + (full - clear) * Clamp01(intensity);

        /// <summary>
        /// The ground's speed factor and the weather's together: max(floor, hazard × weather). The floor only stops the
        /// weather slowing further; ground that is already slower than the floor keeps its own speed.
        /// Example: water 0.7 in rain 0.8 is 0.56; water 0.7 in a blizzard 0.7 is 0.49, held at 0.5.
        /// </summary>
        public static float StackSpeed(float hazard, float weather, float floor) =>
            Math.Max(Math.Min(floor, hazard), hazard * weather);

        /// <summary>
        /// The sight radius, in units, at <paramref name="intensity"/>: from <paramref name="clearRadius"/> (as far as the
        /// screen reaches) down to <paramref name="sightRadius"/> at full strength.
        /// </summary>
        public static float SightRadius(float clearRadius, float sightRadius, float intensity) =>
            Scaled(clearRadius, sightRadius, intensity);

        /// <summary>
        /// How many embers fall this frame at <paramref name="ratePerSecond"/> × intensity. The fraction carries over in
        /// <paramref name="carry"/>, so 3 per second at 60 frames a second lands exactly 3 a second.
        /// </summary>
        public static int EmbersDue(ref float carry, float ratePerSecond, float intensity, float deltaTime)
        {
            if (ratePerSecond <= 0f || intensity <= 0f || deltaTime <= 0f)
            {
                carry = 0f;
                return 0;
            }
            carry += ratePerSecond * Clamp01(intensity) * deltaTime;
            int count = (int)Math.Floor(carry);
            carry -= count;
            return count;
        }

        /// <summary>
        /// An ember's landing spot: <paramref name="u"/> and <paramref name="v"/> in 0..1 pick a point spread evenly over a
        /// disc of <paramref name="spread"/> around the hero (square root of <paramref name="u"/> for the radius).
        /// </summary>
        public static void EmberOffset(float u, float v, float spread, out float x, out float y)
        {
            float radius = Math.Max(0f, spread) * (float)Math.Sqrt(Clamp01(u));
            double angle = Clamp01(v) * Math.PI * 2.0;
            x = radius * (float)Math.Cos(angle);
            y = radius * (float)Math.Sin(angle);
        }

        /// <summary>A wind direction from a 0..1 roll: a unit vector at that share of a full turn.</summary>
        public static void WindDirection(float roll, out float x, out float y)
        {
            double angle = Clamp01(roll) * Math.PI * 2.0;
            x = (float)Math.Cos(angle);
            y = (float)Math.Sin(angle);
        }

        /// <summary>
        /// Moves <paramref name="current"/> toward <paramref name="target"/> (snow or ash settling on the ground, rain
        /// soaking in): it rises over <paramref name="settleTime"/> seconds and clears over <paramref name="clearTime"/>,
        /// both measured from 0 to 1. Example: settling 20 s from 0 toward 1, 5 s gives 0.25.
        /// </summary>
        public static float Settle(float current, float target, float settleTime, float clearTime, float deltaTime)
        {
            float time = target >= current ? settleTime : clearTime;
            if (time <= 0f) return target;
            float step = Math.Max(0f, deltaTime) / time;
            return target >= current ? Math.Min(target, current + step) : Math.Max(target, current - step);
        }

        /// <summary>
        /// Seconds to the next lightning flash: <paramref name="u"/> in 0..1 picks between <paramref name="minGap"/> and
        /// <paramref name="maxGap"/>, and a weaker storm flashes less often (the gap divided by the intensity, at least
        /// 0.25). Example: 8 to 16 s with u 0.5 at full strength gives 12 s; at half strength, 24 s.
        /// </summary>
        public static float FlashGap(float u, float minGap, float maxGap, float intensity)
        {
            float low = Math.Max(0.1f, minGap);
            float gap = low + Clamp01(u) * Math.Max(0f, maxGap - low);
            return gap / Math.Max(0.25f, Clamp01(intensity));
        }

        /// <summary>Seconds a lightning flash lasts, from its first strike to dark.</summary>
        public const float FlashLength = 0.5f;

        /// <summary>
        /// A lightning flash's brightness, 0 to 1, <paramref name="age"/> seconds after it strikes: a strike, a dip, a
        /// second strike, then a fade to dark at <see cref="FlashLength"/>.
        /// </summary>
        public static float FlashCurve(float age)
        {
            if (age < 0f || age >= FlashLength) return 0f;
            if (age < 0.06f) return 1f;
            if (age < 0.12f) return 0.3f;
            if (age < 0.18f) return 0.8f;
            return 0.8f * (FlashLength - age) / (FlashLength - 0.18f);
        }

        /// <summary>
        /// Where an ash storm's ember is on its way down, <paramref name="left"/> seconds before it lands on its mark: false
        /// before it appears (more than <paramref name="fallSeconds"/> left) and once it has landed. <paramref name="along"/>
        /// is the share of its path still to fall, 1 where it appears and 0 on the mark; the caller scales the height and
        /// the sideways slant by it, so the path is a straight line. The ember speeds up as it falls: it lands three times
        /// as fast as it starts. Example: 0.25 s left of a 0.5 s fall gives 0.625.
        /// </summary>
        public static bool EmberFall(float left, float fallSeconds, out float along)
        {
            along = 0f;
            if (fallSeconds <= 0f || left < 0f || left > fallSeconds) return false;
            float s = left / fallSeconds;
            along = s * (3f - s) * 0.5f;
            return true;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
