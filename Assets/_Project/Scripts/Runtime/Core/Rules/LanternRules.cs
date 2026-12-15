using System;

namespace Hordebreak.Core
{
    /// <summary>What a broken lantern leaves on the ground (GDD: "XP gems and pickups", Planned pickups).</summary>
    public enum LanternDrop
    {
        /// <summary>Floor food: heals on touch.</summary>
        Food,
        /// <summary>A few gold.</summary>
        Gold,
        /// <summary>The Vacuum: pulls every gem on the map to the hero.</summary>
        Vacuum
    }

    /// <summary>The lanterns' numbers (Pickups tab of the balance sheet).</summary>
    [Serializable]
    public struct LanternOdds
    {
        /// <summary>Lanterns standing at once, at most.</summary>
        public int MaxStanding;
        /// <summary>Seconds between lanterns lighting, while fewer than the max stand.</summary>
        public float Interval;
        /// <summary>Drop weights.</summary>
        public float FoodWeight, GoldWeight, VacuumWeight;
        /// <summary>No Vacuum before this run time, in seconds.</summary>
        public float VacuumEarliest;
        /// <summary>No Vacuum within this many seconds of the last one.</summary>
        public float VacuumCooldown;

        /// <summary>The GDD's starting numbers (GDD 1.19).</summary>
        public static LanternOdds Default => new LanternOdds
        {
            MaxStanding = 6, Interval = 20f, FoodWeight = 0.6f, GoldWeight = 0.3f, VacuumWeight = 0.1f,
            VacuumEarliest = 180f, VacuumCooldown = 180f
        };
    }

    /// <summary>
    /// Breakable lanterns (GDD: "XP gems and pickups", Planned pickups): when a new one lights, what a broken one drops,
    /// and who eats floor food. A broken lantern always drops something: a Vacuum that cannot come yet becomes food.
    /// <code>
    /// if (LanternRules.ShouldLight(standing, sinceLast, odds)) Light();
    /// LanternDrop drop = LanternRules.Roll(session.Random, session.Elapsed, lastVacuumAt, odds);
    /// </code>
    /// </summary>
    public static class LanternRules
    {
        /// <summary>Marks "no Vacuum yet this run" for <see cref="Roll"/>'s last-Vacuum time.</summary>
        public const float NeverDropped = float.NegativeInfinity;

        /// <summary>True when a new lantern should light: fewer than the max stand and the interval has passed.</summary>
        public static bool ShouldLight(int standing, float sinceLast, in LanternOdds odds) =>
            standing < odds.MaxStanding && sinceLast >= odds.Interval;

        /// <summary>
        /// True when a Vacuum may drop at run time <paramref name="elapsed"/>: past the earliest time and the cooldown
        /// since <paramref name="lastVacuumAt"/> (<see cref="NeverDropped"/> if none dropped yet).
        /// </summary>
        public static bool VacuumAllowed(float elapsed, float lastVacuumAt, in LanternOdds odds) =>
            elapsed >= odds.VacuumEarliest && elapsed - lastVacuumAt >= odds.VacuumCooldown;

        /// <summary>
        /// Draws a broken lantern's drop by weight. A Vacuum drawn when <see cref="VacuumAllowed"/> is false becomes food,
        /// so the odds of food rise early in the run and right after a Vacuum. With every weight at 0 it drops food.
        /// </summary>
        public static LanternDrop Roll(Random random, float elapsed, float lastVacuumAt, in LanternOdds odds)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            float food = Math.Max(0f, odds.FoodWeight), gold = Math.Max(0f, odds.GoldWeight), vacuum = Math.Max(0f, odds.VacuumWeight);
            float total = food + gold + vacuum;
            if (total <= 0f) return LanternDrop.Food;

            double roll = random.NextDouble() * total;
            LanternDrop drop = roll < food ? LanternDrop.Food : roll < food + gold ? LanternDrop.Gold : LanternDrop.Vacuum;
            if (drop == LanternDrop.Vacuum && !VacuumAllowed(elapsed, lastVacuumAt, odds)) return LanternDrop.Food;
            return drop;
        }

        /// <summary>Floor food is eaten only by a hero below full health; otherwise it stays on the ground.</summary>
        public static bool Eats(float health, float maxHealth) => health < maxHealth;
    }
}
