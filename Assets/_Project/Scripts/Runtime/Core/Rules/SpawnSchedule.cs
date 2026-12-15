using System;
using System.Collections.Generic;
using Hordebreak.Data;

namespace Hordebreak.Core
{
    /// <summary>
    /// Turns the wave table into "how many of each enemy to spawn this frame". Each wave spawns at a
    /// rate that ramps linearly from its start rate to its end rate across its time window; fractions
    /// carry over between frames, so 0.5 per second spawns one every two seconds. A wave's burst spawns
    /// once, the first frame its window is open (bosses, elite packs).
    /// </summary>
    public sealed class SpawnSchedule
    {
        private readonly IReadOnlyList<SpawnWave> waves;
        private readonly float[] owed;
        private readonly bool[] burstDone;

        public SpawnSchedule(IReadOnlyList<SpawnWave> waves)
        {
            this.waves = waves ?? throw new ArgumentNullException(nameof(waves));
            owed = new float[waves.Count];
            burstDone = new bool[waves.Count];
        }

        /// <summary>The number of waves; <see cref="Advance"/> fills one count per wave.</summary>
        public int WaveCount => waves.Count;

        /// <summary>
        /// Advances by <paramref name="deltaTime"/> at run time <paramref name="time"/> and writes how many
        /// enemies each wave spawns this frame into <paramref name="counts"/> (one slot per wave).
        /// </summary>
        public void Advance(float time, float deltaTime, int[] counts)
        {
            if (counts == null || counts.Length < waves.Count)
                throw new ArgumentException("Counts needs one slot per wave.", nameof(counts));

            for (int i = 0; i < waves.Count; i++)
            {
                counts[i] = 0;
                SpawnWave wave = waves[i];
                if (wave == null || !IsOpen(wave, time)) continue;

                if (!burstDone[i])
                {
                    burstDone[i] = true;
                    counts[i] += Math.Max(0, wave.BurstCount);
                }

                owed[i] += RateAt(wave, time) * Math.Max(0f, deltaTime);
                int whole = (int)owed[i];
                owed[i] -= whole;
                counts[i] += whole;
            }
        }

        /// <summary>
        /// Lets every wave that opens at or after <paramref name="fromTime"/> fire its burst again: endless mode calls it
        /// as each loop starts, so the loop's bosses and elite packs come back (GDD 1.19). Earlier waves keep theirs spent.
        /// <code>
        /// if (EndlessLoop.StartedLoop(previous, session.Elapsed, timings)) schedule.RearmBursts(timings.LoopStart);
        /// </code>
        /// </summary>
        public void RearmBursts(float fromTime)
        {
            for (int i = 0; i < waves.Count; i++)
            {
                if (waves[i] != null && waves[i].StartTime >= fromTime) burstDone[i] = false;
            }
        }

        /// <summary>True while <paramref name="time"/> is inside the wave's window. An end time of 0 or less never closes.</summary>
        public static bool IsOpen(SpawnWave wave, float time) =>
            time >= wave.StartTime && (wave.EndTime <= 0f || time < wave.EndTime);

        /// <summary>Spawns per second at <paramref name="time"/>: the start rate ramping to the end rate across the window.</summary>
        public static float RateAt(SpawnWave wave, float time)
        {
            if (!IsOpen(wave, time)) return 0f;
            if (wave.EndTime <= wave.StartTime) return Math.Max(0f, wave.RateAtStart);

            float t = (time - wave.StartTime) / (wave.EndTime - wave.StartTime);
            t = Math.Min(1f, Math.Max(0f, t));
            return Math.Max(0f, wave.RateAtStart + (wave.RateAtEnd - wave.RateAtStart) * t);
        }
    }
}
