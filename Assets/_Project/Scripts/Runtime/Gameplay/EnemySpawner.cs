using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// Spawns the wave table (<see cref="WaveConfig"/>) on a ring around the player, outside the view.
    /// The timing rule is <see cref="SpawnSchedule"/>; this service only places enemies, never inside a cliff. A wave
    /// with elites leads its burst with them, the pack gathered round one point; bosses always find room (the farthest
    /// ordinary monster gives way). Nothing spawns during the dawn harvest. In endless mode the table plays from
    /// <see cref="GameSession.WaveClock"/>: each loop replays its second half, bosses and elite packs included, with the
    /// loop's health on every monster (<see cref="EndlessLoop.HealthMultiplier"/>). Design: GDD "Waves", "Elites", "End of
    /// run and endless mode".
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
        private CameraFollow view;
        private WaveConfig waves;
        private SpawnSchedule schedule;
        private int[] counts;
        private int[] elitesLeft;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        /// <summary>
        /// Set by KeeperService while a curse runs (GDD: Graveyard keepers, Swarm): wave spawn rates are multiplied by
        /// this; bursts are not, and the horde's cap still holds. 1 outside a trial.
        /// </summary>
        public float RateMultiplier { get; set; } = 1f;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            player = services.Get<PlayerService>();
            enemies = services.Get<EnemyService>();
            services.TryGet(out terrain);
            services.TryGet(out view);
            waves = session.Config.Waves;
            schedule = new SpawnSchedule(waves.Waves);
            counts = new int[schedule.WaveCount];
            elitesLeft = new int[schedule.WaveCount];
            for (int i = 0; i < elitesLeft.Length; i++) elitesLeft[i] = waves.Waves[i].Elites;
            RateMultiplier = 1f;
            session.OnLoopStarted += OnLoopStarted;
        }

        // A new loop: the second half's bursts (bosses, elite packs) come again, and every monster is tougher from now on.
        private void OnLoopStarted(int loop)
        {
            EndlessTimings t = session.EndlessTimings;
            schedule.RearmBursts(t.LoopStart);
            for (int i = 0; i < elitesLeft.Length; i++)
                if (waves.Waves[i] != null && waves.Waves[i].StartTime >= t.LoopStart) elitesLeft[i] = waves.Waves[i].Elites;
            enemies.HealthMultiplier = EndlessLoop.HealthMultiplier(loop, t);
            Debug.Log($"[Hordebreak] Loop {loop}: enemy health x{enemies.HealthMultiplier:0.##}.");
        }

        private void OnDestroy()
        {
            if (session != null) session.OnLoopStarted -= OnLoopStarted;
        }

        /// <summary>
        /// The enemy of the latest open wave that is not a boss (the current wave's), or null when none is open.
        /// </summary>
        public EnemyDefinition CurrentEnemy()
        {
            EnemyDefinition current = null;
            for (int i = 0; i < waves.Waves.Count; i++)
            {
                SpawnWave wave = waves.Waves[i];
                if (wave != null && wave.Enemy != null && !wave.Enemy.IsBoss && SpawnSchedule.IsOpen(wave, session.WaveClock))
                    current = wave.Enemy;
            }
            return current;
        }

        /// <summary>
        /// Spawns an elite pack of the current wave's enemy round <paramref name="centre"/>: an elite leader and
        /// <paramref name="followers"/> ordinary ones (the keeper's hounds, GDD: Graveyard keepers). The pack comes even
        /// at the horde's cap. Returns how many spawned.
        /// </summary>
        public int SpawnPack(Vector2 centre, int followers)
        {
            EnemyDefinition enemy = CurrentEnemy();
            if (enemy == null) return 0;
            int spawned = 0;
            for (int n = 0; n <= followers; n++)
                if (enemies.Spawn(enemy, PackPoint(centre, n, enemy.Radius), n == 0, true)) spawned++;
            return spawned;
        }

        public void Tick(float deltaTime)
        {
            if (!session.IsRunning || session.IsHarvest) return;

            schedule.Advance(session.WaveClock, deltaTime * RateMultiplier, counts);
            for (int i = 0; i < counts.Length; i++)
            {
                SpawnWave wave = waves.Waves[i];
                EnemyDefinition enemy = wave.Enemy;
                if (enemy == null || counts[i] <= 0) continue;
                // A pack (a wave with elites) gathers round one point on the ring; everything else scatters.
                bool pack = wave.Elites > 0;
                Vector2 centre = pack ? SpawnPoint(enemy.Radius * waves.EliteScale, enemy.IsBoss) : Vector2.zero;
                for (int n = 0; n < counts[i]; n++)
                {
                    bool elite = elitesLeft[i] > 0;
                    if (elite) elitesLeft[i]--;
                    Vector2 at = pack ? PackPoint(centre, n, enemy.Radius) : SpawnPoint(enemy.Radius, enemy.IsBoss);
                    // The horde is full: skip the rest of this wave, not the frame, so a boss burst later in the table
                    // still comes this frame (it makes room for itself).
                    if (!enemies.Spawn(enemy, at, elite, enemy.IsBoss || elite) && !enemy.IsBoss) break;
                }
            }
        }

        // The n-th member of a pack: the leader at the centre, the rest on a widening spiral round it.
        private static Vector2 PackPoint(Vector2 centre, int n, float radius)
        {
            if (n == 0) return centre;
            float angle = n * 137.5f;
            return centre + GroundPlane.Direction(angle) * (radius * 2.2f * Mathf.Sqrt(n));
        }

        // A random point on the ring (pushed out past the camera's reach, EnemyService.Ring); on a stage with cliffs, a few more tries for open ground (the last try stands: the
        // body may start in the rock, and TerrainMap.Move lets it walk out). A boss never comes from straight up the screen,
        // where it would first be seen under the HUD's timer and boss bar (BossEntry, WaveConfig.BossTopGap).
        private Vector2 SpawnPoint(float radius, bool boss = false)
        {
            Vector2 point = Vector2.zero;
            for (int attempt = 0; attempt < SpawnAttempts; attempt++)
            {
                double draw = session.Random.NextDouble();
                float angle = boss && view != null
                    ? GroundPlane.Angle(view.ScreenToGround(GroundPlane.Direction(BossEntry.ScreenAngle(draw, waves.BossTopGap))))
                    : (float)(draw * 360.0);
                SpawnRing ring = enemies.Ring;
                float distance = Mathf.Lerp(ring.Min, ring.Max, (float)session.Random.NextDouble());
                point = player.Position + GroundPlane.Direction(angle) * distance;
                if (terrain == null || terrain.IsOpen(point, radius)) break;
            }
            return point;
        }
    }
}
