using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// Spawns the wave table (<see cref="WaveConfig"/>) on a ring around the player, outside the view.
    /// The timing rule is <see cref="SpawnSchedule"/>; this service only places enemies, never inside a cliff.
    /// Design: design/game-brief.md, "Waves".
    /// </summary>
    public sealed class EnemySpawner : MonoBehaviour, IGameService, ITickService
    {
        /// <summary>Tries for a spawn point clear of cliffs before giving up and using the last.</summary>
        private const int SpawnAttempts = 6;

        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartSpawner;
        [SerializeField] private int tickPriority = ServicePriorities.TickSpawner;

        private GameSession session;
        private PlayerService player;
        private EnemyService enemies;
        private TerrainService terrain;
        private WaveConfig waves;
        private SpawnSchedule schedule;
        private int[] counts;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            player = services.Get<PlayerService>();
            enemies = services.Get<EnemyService>();
            services.TryGet(out terrain);
            waves = session.Config.Waves;
            schedule = new SpawnSchedule(waves.Waves);
            counts = new int[schedule.WaveCount];
        }

        public void Tick(float deltaTime)
        {
            if (!session.IsRunning) return;

            schedule.Advance(session.Elapsed, deltaTime, counts);
            for (int i = 0; i < counts.Length; i++)
            {
                EnemyDefinition enemy = waves.Waves[i].Enemy;
                for (int n = 0; n < counts[i]; n++)
                {
                    if (!enemies.Spawn(enemy, SpawnPoint(enemy.Radius))) return; // The horde is full.
                }
            }
        }

        // A random point on the ring; on a stage with cliffs, a few more tries for open ground (the last try stands: the
        // body may start in the rock, and TerrainMap.Move lets it walk out).
        private Vector2 SpawnPoint(float radius)
        {
            Vector2 point = Vector2.zero;
            for (int attempt = 0; attempt < SpawnAttempts; attempt++)
            {
                float angle = (float)(session.Random.NextDouble() * 360.0);
                float distance = Mathf.Lerp(waves.SpawnDistanceMin, waves.SpawnDistanceMax, (float)session.Random.NextDouble());
                point = player.Position + GroundPlane.Direction(angle) * distance;
                if (terrain == null || terrain.IsOpen(point, radius)) break;
            }
            return point;
        }
    }
}
