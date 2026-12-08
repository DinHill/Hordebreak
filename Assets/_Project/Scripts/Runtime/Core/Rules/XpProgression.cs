using System;

namespace Hordebreak.Core
{
    /// <summary>
    /// The XP bar: current level, XP toward the next level, and the curve between levels.
    /// XP needed to go from <c>level</c> to <c>level + 1</c>:
    /// <c>round((baseXp + linearGrowth * (level - 1)) * exponentialGrowth ^ (level - 1))</c>, at least 1.
    /// </summary>
    public sealed class XpProgression
    {
        private readonly int baseXp;
        private readonly int linearGrowth;
        private readonly float exponentialGrowth;

        /// <summary>The current level, starting at 1.</summary>
        public int Level { get; private set; } = 1;

        /// <summary>XP collected toward the next level.</summary>
        public int Xp { get; private set; }

        /// <summary>XP the current level needs in total.</summary>
        public int XpToNext => XpRequired(Level);

        /// <summary>How full the bar is, 0 to 1.</summary>
        public float Fraction => (float)Xp / XpToNext;

        public XpProgression(int baseXp, int linearGrowth, float exponentialGrowth)
        {
            if (baseXp < 1) throw new ArgumentOutOfRangeException(nameof(baseXp), "Base XP must be at least 1.");
            if (linearGrowth < 0) throw new ArgumentOutOfRangeException(nameof(linearGrowth), "Linear growth cannot be negative.");
            if (exponentialGrowth < 1f) throw new ArgumentOutOfRangeException(nameof(exponentialGrowth), "Exponential growth must be at least 1.");
            this.baseXp = baseXp;
            this.linearGrowth = linearGrowth;
            this.exponentialGrowth = exponentialGrowth;
        }

        /// <summary>XP needed to go from <paramref name="level"/> to the next one.</summary>
        public int XpRequired(int level)
        {
            int steps = Math.Max(0, level - 1);
            double required = (baseXp + (double)linearGrowth * steps) * Math.Pow(exponentialGrowth, steps);
            if (required >= int.MaxValue) return int.MaxValue;
            return Math.Max(1, (int)Math.Round(required, MidpointRounding.AwayFromZero));
        }

        /// <summary>Adds XP and returns how many levels it gained (0 or more). Leftover XP carries over.</summary>
        public int Add(int amount)
        {
            if (amount <= 0) return 0;

            long total = (long)Xp + amount;
            int gained = 0;
            while (total >= XpToNext)
            {
                total -= XpToNext;
                Level++;
                gained++;
            }
            Xp = (int)total;
            return gained;
        }
    }
}
