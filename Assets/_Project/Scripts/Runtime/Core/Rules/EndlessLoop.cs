using System;

namespace Hordebreak.Core
{
    /// <summary>The numbers endless mode runs on (Run_Globals tab of the balance sheet).</summary>
    [Serializable]
    public struct EndlessTimings
    {
        /// <summary>The main run's length in seconds: endless mode starts here (10:00).</summary>
        public float RunLength;
        /// <summary>The wave-table time each loop replays from (5:00).</summary>
        public float LoopStart;
        /// <summary>Seconds in one loop.</summary>
        public float LoopLength;
        /// <summary>Enemy health added per loop, as a share of the base: 0.5 = +50% a loop.</summary>
        public float HealthPerLoop;
        /// <summary>Gold added per loop, as a share: 0.25 = +25% a loop.</summary>
        public float GoldPerLoop;
        /// <summary>Run seconds at which the Sexton arrives (20:00).</summary>
        public float SextonTime;

        /// <summary>The GDD's starting numbers (GDD 1.19: "End of run and endless mode").</summary>
        public static EndlessTimings Default => new EndlessTimings
        {
            RunLength = 600f, LoopStart = 300f, LoopLength = 300f, HealthPerLoop = 0.5f, GoldPerLoop = 0.25f, SextonTime = 1200f
        };
    }

    /// <summary>
    /// Endless mode's clock (GDD: "End of run and endless mode", Formulas): past the run's length the wave table replays
    /// from <see cref="EndlessTimings.LoopStart"/> in loops of <see cref="EndlessTimings.LoopLength"/>, each tougher and
    /// richer than the last, until the Sexton comes. Loop 0 is the main run.
    /// <code>
    /// int loop = EndlessLoop.LoopOf(session.Elapsed, timings);
    /// schedule.Advance(EndlessLoop.WaveTime(session.Elapsed, timings), deltaTime, counts);
    /// float health = definition.MaxHealth * EndlessLoop.HealthMultiplier(loop, timings);
    /// </code>
    /// </summary>
    public static class EndlessLoop
    {
        /// <summary>The loop at run time <paramref name="elapsed"/>: 0 in the main run, then 1, 2, ...</summary>
        public static int LoopOf(float elapsed, in EndlessTimings timings)
        {
            if (elapsed < timings.RunLength || timings.LoopLength <= 0f) return 0;
            return 1 + (int)Math.Floor((elapsed - timings.RunLength) / timings.LoopLength);
        }

        /// <summary>
        /// The wave-table time to play at run time <paramref name="elapsed"/>: the clock itself in the main run, then
        /// LoopStart + (elapsed - RunLength) mod LoopLength.
        /// </summary>
        public static float WaveTime(float elapsed, in EndlessTimings timings)
        {
            if (elapsed < timings.RunLength || timings.LoopLength <= 0f) return elapsed;
            float into = (elapsed - timings.RunLength) % timings.LoopLength;
            return timings.LoopStart + into;
        }

        /// <summary>The run time loop <paramref name="loop"/> (1 or more) starts at.</summary>
        public static float StartOf(int loop, in EndlessTimings timings) =>
            timings.RunLength + Math.Max(0, loop - 1) * timings.LoopLength;

        /// <summary>Enemy health multiplier in loop <paramref name="loop"/>: 1 + HealthPerLoop × n.</summary>
        public static float HealthMultiplier(int loop, in EndlessTimings timings) =>
            1f + timings.HealthPerLoop * Math.Max(0, loop);

        /// <summary>Gold multiplier in loop <paramref name="loop"/>: 1 + GoldPerLoop × n.</summary>
        public static float GoldMultiplier(int loop, in EndlessTimings timings) =>
            1f + timings.GoldPerLoop * Math.Max(0, loop);

        /// <summary>True once the clock reaches the Sexton's time.</summary>
        public static bool SextonDue(float elapsed, in EndlessTimings timings) => elapsed >= timings.SextonTime;

        /// <summary>How many loops start before the Sexton comes: 2 with the GDD's numbers (10:00 and 15:00).</summary>
        public static int LoopsBeforeSexton(in EndlessTimings timings)
        {
            if (timings.LoopLength <= 0f || timings.SextonTime <= timings.RunLength) return 0;
            return (int)Math.Ceiling((timings.SextonTime - timings.RunLength) / timings.LoopLength);
        }

        /// <summary>
        /// True when the clock crossed into a new loop between <paramref name="previous"/> and <paramref name="now"/>:
        /// the spawner re-arms its bursts then, so each loop's bosses come again.
        /// </summary>
        public static bool StartedLoop(float previous, float now, in EndlessTimings timings) =>
            LoopOf(now, timings) > LoopOf(previous, timings);
    }
}
