using System;

namespace Hordebreak.Core
{
    /// <summary>What unlocks a hero. Heroes are earned by play, never bought (GDD, "Characters").</summary>
    public enum HeroGoal
    {
        /// <summary>Open from the start.</summary>
        None = 0,
        /// <summary>Kill this many bosses, over every run (the first is a stage's Warden at 5:00).</summary>
        DefeatBosses = 1,
        /// <summary>Survive this many seconds in one run, on any stage.</summary>
        SurviveSeconds = 2,
        /// <summary>Kill this many enemies, over every run.</summary>
        TotalKills = 3
    }

    /// <summary>
    /// Whether a hero's goal is met, and how far along it is, read from the save file. Pure, so tests cover it.
    /// <code>
    /// bool open = HeroUnlocks.IsMet(HeroGoal.DefeatBosses, 1, save);
    /// string line = $"{HeroUnlocks.Progress(HeroGoal.DefeatBosses, save)} / 1";
    /// </code>
    /// </summary>
    public static class HeroUnlocks
    {
        /// <summary>The goal's current value in the save: bosses killed, the longest run in seconds, or total kills.</summary>
        public static int Progress(HeroGoal goal, SaveData save)
        {
            if (save == null) return 0;
            switch (goal)
            {
                case HeroGoal.DefeatBosses: return save.bossKills;
                case HeroGoal.SurviveSeconds: return (int)Math.Floor(save.LongestRun());
                case HeroGoal.TotalKills: return save.totalKills;
                default: return 0;
            }
        }

        /// <summary>True when the goal is met: always for <see cref="HeroGoal.None"/>.</summary>
        public static bool IsMet(HeroGoal goal, int amount, SaveData save) =>
            goal == HeroGoal.None || Progress(goal, save) >= Math.Max(1, amount);
    }
}
