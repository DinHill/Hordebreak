namespace Hordebreak.Core
{
    /// <summary>
    /// The states of one run (design/game-brief.md, "Run loop"). Transitions:
    /// <list type="bullet">
    /// <item>Playing -> LevelUp: XP fills the bar and there is at least one upgrade to offer.</item>
    /// <item>LevelUp -> Playing: the player picks an upgrade.</item>
    /// <item>Playing or LevelUp -> Won: the run timer reaches the run duration.</item>
    /// <item>Playing or LevelUp -> Lost: the player's health reaches zero.</item>
    /// <item>Playing -> Chest: the player walks onto a chest; Chest -> Playing once its reveal is closed.</item>
    /// <item>Playing -> Deal: the player reaches a graveyard keeper; Deal -> Playing once a deal is taken or refused.</item>
    /// <item>Playing -> Dawn: the harvest after dawn ends; Dawn -> Won (Leave) or Dawn -> Playing (Stay the night, endless).</item>
    /// </list>
    /// Won and Lost are final: only a restart leaves them. Time is frozen in every phase but Playing.
    /// </summary>
    public enum RunPhase
    {
        Playing,
        LevelUp,
        Won,
        Lost,
        /// <summary>A chest's reveal: the world frozen while its items show (GDD, "Chests and rewards").</summary>
        Chest,
        /// <summary>A graveyard keeper's deal panel: the world frozen while the player picks (GDD, "Graveyard keepers").</summary>
        Deal,
        /// <summary>The dawn choice: Leave (the win) or Stay the night, the world frozen (GDD, "End of run and endless mode").</summary>
        Dawn
    }

    /// <summary>Which phase changes are allowed. Kept apart from the session so tests cover it without a scene.</summary>
    public static class RunPhaseRules
    {
        /// <summary>True when the run may move from <paramref name="from"/> to <paramref name="to"/>.</summary>
        public static bool CanChange(RunPhase from, RunPhase to)
        {
            if (from == to) return false;
            switch (from)
            {
                case RunPhase.Playing: return true;
                case RunPhase.LevelUp: return true;
                case RunPhase.Chest: return true;
                case RunPhase.Deal: return true;
                case RunPhase.Dawn: return to == RunPhase.Won || to == RunPhase.Playing;
                default: return false; // Won and Lost are final.
            }
        }

        /// <summary>True for the two phases that end a run.</summary>
        public static bool IsOver(RunPhase phase) => phase == RunPhase.Won || phase == RunPhase.Lost;
    }
}
