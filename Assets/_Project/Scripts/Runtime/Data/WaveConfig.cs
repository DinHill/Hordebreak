using System.Collections.Generic;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>The enemy schedule for a run and the limits of the horde.</summary>
    [CreateAssetMenu(menuName = "Hordebreak/Wave Config", fileName = "WaveConfig")]
    public sealed class WaveConfig : ScriptableObject
    {
        [SerializeField] private List<SpawnWave> waves = new List<SpawnWave>();
        [Tooltip("Enemies alive at once. Also the pool size, filled before play. Spawns past it are skipped.")]
        [SerializeField, Min(1)] private int maxAliveEnemies = 600;
        [Tooltip("Enemies spawn on a ring around the player between these distances (keep it outside the camera view).")]
        [SerializeField, Min(0f)] private float spawnDistanceMin = 18f;
        [SerializeField, Min(0f)] private float spawnDistanceMax = 22f;
        [Tooltip("Enemies farther than this from the player are moved back onto the spawn ring.")]
        [SerializeField, Min(1f)] private float despawnDistance = 40f;
        [Tooltip("How hard enemies push apart (0 = they stack).")]
        [SerializeField, Min(0f)] private float separation = 4f;
        [Tooltip("Spatial grid cell size; about twice the common enemy radius.")]
        [SerializeField, Min(0.25f)] private float gridCellSize = 2f;

        public IReadOnlyList<SpawnWave> Waves => waves;
        public int MaxAliveEnemies => maxAliveEnemies;
        public float SpawnDistanceMin => spawnDistanceMin;
        public float SpawnDistanceMax => Mathf.Max(spawnDistanceMin, spawnDistanceMax);
        public float DespawnDistance => despawnDistance;
        public float Separation => separation;
        public float GridCellSize => gridCellSize;
    }
}
