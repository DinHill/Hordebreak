using System;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>
    /// One row of the wave table: which enemy spawns, during which seconds of the run, and how fast.
    /// The rate ramps linearly from <see cref="RateAtStart"/> to <see cref="RateAtEnd"/> across the window.
    /// </summary>
    [Serializable]
    public sealed class SpawnWave
    {
        [SerializeField] private EnemyDefinition enemy;
        [Tooltip("Run time (seconds) the wave opens.")]
        [SerializeField, Min(0f)] private float startTime;
        [Tooltip("Run time (seconds) the wave closes. 0 = stays open until the run ends.")]
        [SerializeField, Min(0f)] private float endTime;
        [Tooltip("Spawns per second when the wave opens.")]
        [SerializeField, Min(0f)] private float rateAtStart = 1f;
        [Tooltip("Spawns per second when the wave closes (or at its start if it never closes).")]
        [SerializeField, Min(0f)] private float rateAtEnd = 1f;
        [Tooltip("Enemies spawned at once when the wave opens (bosses, elite packs).")]
        [SerializeField, Min(0)] private int burstCount;
        [Tooltip("How many of the burst arrive as elites, leading the rest (GDD: an elite at the head of a pack).")]
        [SerializeField, Min(0)] private int elites;

        public EnemyDefinition Enemy => enemy;
        public float StartTime => startTime;
        public float EndTime => endTime;
        public float RateAtStart => rateAtStart;
        public float RateAtEnd => rateAtEnd;
        public int BurstCount => burstCount;
        public int Elites => Mathf.Min(elites, burstCount);

        public SpawnWave() { }

        /// <summary>For tests and tools; the game reads waves from a <see cref="WaveConfig"/> asset.</summary>
        public SpawnWave(EnemyDefinition enemy, float startTime, float endTime, float rateAtStart, float rateAtEnd, int burstCount = 0, int elites = 0)
        {
            this.elites = elites;
            this.enemy = enemy;
            this.startTime = startTime;
            this.endTime = endTime;
            this.rateAtStart = rateAtStart;
            this.rateAtEnd = rateAtEnd;
            this.burstCount = burstCount;
        }
    }
}
