using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// Spawns the wave table (<see cref="WaveConfig"/>) on a ring around the player, outside the view.
    /// The timing rule is <see cref="SpawnSchedule"/>; this service only places enemies.
    /// Design: design/game-brief.md, "Waves".
    /// </summary>
    public sealed class EnemySpawner : MonoBehaviour, IGameService, ITickService
    {
        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartSpawner;
        [SerializeField] private int tickPriority = ServicePriorities.TickSpawner;

        private GameSession session;
        private PlayerService player;
        private EnemyService enemies;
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
                    if (!enemies.Spawn(enemy, SpawnPoint())) return; // The horde is full.
                }
            }
        }

        private Vector2 SpawnPoint()
        {
            float angle = (float)(session.Random.NextDouble() * 360.0);
            float distance = Mathf.Lerp(waves.SpawnDistanceMin, waves.SpawnDistanceMax, (float)session.Random.NextDouble());
            return player.Position + GroundPlane.Direction(angle) * distance;
        }
    }
}
