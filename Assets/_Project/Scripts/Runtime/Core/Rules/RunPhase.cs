namespace Hordebreak.Core
{
    /// <summary>
    /// The states of one run (design/game-brief.md, "Run loop"). Transitions:
    /// <list type="bullet">
    /// <item>Playing -> LevelUp: XP fills the bar and there is at least one upgrade to offer.</item>
    /// <item>LevelUp -> Playing: the player picks an upgrade.</item>
    /// <item>Playing or LevelUp -> Won: the run timer reaches the run duration.</item>
    /// <item>Playing or LevelUp -> Lost: the player's health reaches zero.</item>
    /// </list>
    /// Won and Lost are final: only a restart leaves them. Time is frozen in every phase but Playing.
    /// </summary>
    public enum RunPhase
    {
        Playing,
        LevelUp,
        Won,
        Lost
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
                default: return false; // Won and Lost are final.
            }
        }

        /// <summary>True for the two phases that end a run.</summary>
        public static bool IsOver(RunPhase phase) => phase == RunPhase.Won || phase == RunPhase.Lost;
    }
}
