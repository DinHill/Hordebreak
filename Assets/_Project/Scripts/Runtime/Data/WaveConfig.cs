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
        [Tooltip("On a screen that sees past the ring (ultrawide), the ring moves out to the view's reach plus this.")]
        [SerializeField, Min(0f)] private float spawnViewMargin = 2f;
        [Tooltip("How hard enemies push apart (0 = they stack).")]
        [SerializeField, Min(0f)] private float separation = 4f;
        [Tooltip("Spatial grid cell size; about twice the common enemy radius.")]
        [SerializeField, Min(0.25f)] private float gridCellSize = 2f;

        [Header("Elites (GDD: elites and bosses)")]
        [Tooltip("An elite's health against its kind's.")]
        [SerializeField, Min(1f)] private float eliteHealthMultiplier = 10f;
        [Tooltip("An elite's size and touch damage against its kind's.")]
        [SerializeField, Min(1f)] private float eliteScale = 1.5f;
        [SerializeField, Min(1f)] private float eliteDamageMultiplier = 1.5f;
        [Tooltip("An elite's XP gem against its kind's.")]
        [SerializeField, Min(1f)] private float eliteXpMultiplier = 5f;
        [Tooltip("The glowing ring under every elite.")]
        [SerializeField] private SpriteSheet eliteAura;
        [SerializeField, Min(0.25f)] private float eliteAuraScale = 1f;
        [SerializeField] private VfxCue eliteDeathVfx = new VfxCue();
        [SerializeField] private SfxCue eliteSpawnSfx = new SfxCue();
        [SerializeField] private SfxCue eliteDeathSfx = new SfxCue();
        [Tooltip("Seconds before a boss arrives that its warning shows.")]
        [SerializeField, Min(0f)] private float bossWarningSeconds = 3f;
        [Tooltip("Degrees either side of straight up the screen that a boss never comes from: the HUD's timer, boss bar and banners sit there (0.1 polish). 0: any side.")]
        [SerializeField, Range(0f, 179f)] private float bossTopGap = 60f;

        public IReadOnlyList<SpawnWave> Waves => waves;
        public int MaxAliveEnemies => maxAliveEnemies;
        public float SpawnDistanceMin => spawnDistanceMin;
        public float SpawnDistanceMax => Mathf.Max(spawnDistanceMin, spawnDistanceMax);
        public float DespawnDistance => despawnDistance;
        public float SpawnViewMargin => spawnViewMargin;
        public float Separation => separation;
        public float GridCellSize => gridCellSize;
        public float EliteHealthMultiplier => eliteHealthMultiplier;
        public float EliteScale => eliteScale;
        public float EliteDamageMultiplier => eliteDamageMultiplier;
        public float EliteXpMultiplier => eliteXpMultiplier;
        public SpriteSheet EliteAura => eliteAura;
        public float EliteAuraScale => eliteAuraScale;
        public VfxCue EliteDeathVfx => eliteDeathVfx;
        public SfxCue EliteSpawnSfx => eliteSpawnSfx;
        public SfxCue EliteDeathSfx => eliteDeathSfx;
        public float BossWarningSeconds => bossWarningSeconds;
        /// <summary>Degrees either side of straight up the screen that a boss never comes from (<see cref="Core.BossEntry"/>).</summary>
        public float BossTopGap => bossTopGap;
    }
}
