using System;
using System.Collections.Generic;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// Break the horde, the lead hook (GDD: "Break the horde"; numbers: balance sheet, Break tab). Kills fill the Break
    /// meter (<see cref="BreakMeter"/>): an ordinary kill a point, an elite more, a boss fills it. When it is full the
    /// player fires it with <see cref="GameInput.BreakPressed"/>: every ordinary enemy near the hero dies, elites and bosses
    /// lose a share of their health and are pushed back, and the world runs slow for a moment (<see cref="GameSession.SetBreakSlow"/>)
    /// while the hero moves at full speed and takes no damage (<see cref="PlayerService.BreakGuard"/>). The slow time counts
    /// real seconds of play, so a pause or a level-up stops it. Off in a run with no <see cref="RunConfig.Break"/> (the lobby).
    /// </summary>
    public sealed class BreakService : MonoBehaviour, IGameService, ITickService
    {
        /// <summary>The longest real frame the slow time counts, so a stall (a dragged window) does not end it at once.</summary>
        private const float MaxRealStep = 0.1f;
        private const float SecondsPerMinute = 60f;

        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartBreak;
        [SerializeField] private int tickPriority = ServicePriorities.TickBreak;

        private GameSession session;
        private PlayerService player;
        private EnemyService enemies;
        private CameraFollow view;
        private VfxService vfx;
        private AudioService audioService;
        private BreakConfig config;
        private BreakMeter meter;
        private bool wasFull;
        private readonly List<Enemy> hits = new List<Enemy>(1024);

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        /// <summary>False in a run with no BreakConfig: no meter, nothing to show.</summary>
        public bool Enabled => meter != null;

        /// <summary>How full the meter is, 0 to 1.</summary>
        public float Fill => meter != null ? meter.Fill : 0f;

        /// <summary>Full and waiting for the press.</summary>
        public bool IsReady => meter != null && meter.IsFull && !meter.IsSlowing;

        /// <summary>A Break's slow time is running.</summary>
        public bool IsSlowing => meter != null && meter.IsSlowing;

        /// <summary>Raised once when the meter fills.</summary>
        public event Action OnReady;

        /// <summary>Raised when the burst goes off, with how many enemies it killed.</summary>
        public event Action<int> OnBurst;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            config = session.Config != null ? session.Config.Break : null;
            if (config == null) return;

            player = services.Get<PlayerService>();
            enemies = services.Get<EnemyService>();
            services.TryGet(out view);
            services.TryGet(out vfx);
            services.TryGet(out audioService);
            meter = new BreakMeter(config.BasePoints, config.PointsPerMinute, config.DrainDelay, config.DrainPerSecond, config.SlowDuration);
            wasFull = false;
            Sealed = false;
            session.SetBreakSlow(1f);
            player.BreakGuard = false;
            enemies.OnEnemyKilled += OnEnemyKilled;
        }

        public void Tick(float deltaTime)
        {
            if (meter == null || !session.IsRunning) return;

            if (meter.IsSlowing && meter.TickSlow(Mathf.Min(Time.unscaledDeltaTime, MaxRealStep))) EndSlowTime();

            meter.Tick(deltaTime);
            if (meter.IsFull && !wasFull)
            {
                audioService?.Play(config.ReadySfx);
                OnReady?.Invoke();
            }
            wasFull = meter.IsFull;

            if (!GameInput.BreakPressed) return;
            if (!Sealed && meter.TryFire()) Burst();
            else audioService?.Play(config.NotReadySfx);
        }

        /// <summary>Testing only (the cheat panel): fills the meter.</summary>
        public void CheatFill() => meter?.FillUp();

        /// <summary>Fills the meter at once (a keeper's Full Break, GDD: Graveyard keepers).</summary>
        public void FillUp() => meter?.FillUp();

        /// <summary>
        /// Set by KeeperService while Sealed Break runs: the meter still fills but cannot be fired; a full meter stays full
        /// for after the trial.
        /// </summary>
        public bool Sealed { get; set; }

        private void OnEnemyKilled(Enemy enemy)
        {
            // The burst's own kills land during slow time, which the meter ignores. A broken lantern is no kill.
            if (enemy.Definition.IsProp) return;
            if (enemy.Definition.IsBoss) meter.FillUp();
            else meter.AddPoints(enemy.Elite ? config.ElitePoints : config.KillPoints, session.Elapsed / SecondsPerMinute);
        }

        private void Burst()
        {
            Vector2 at = player.Position;
            session.SetBreakSlow(config.SlowSpeed);
            player.BreakGuard = true;

            // Two passes: a splitter's children land where it died, inside the burst, and go too.
            int killed = Sweep(at, true) + Sweep(at, false);

            vfx?.Play(config.BurstVfx, at, 0f);
            audioService?.Play(config.BurstSfx);
            view?.Shake(config.BurstShake);
            OnBurst?.Invoke(killed);
        }

        // Kills the ordinary enemies in range; on the first pass also wounds and pushes back elites and bosses.
        private int Sweep(Vector2 at, bool hitTough)
        {
            float radius = config.BurstRadius;
            enemies.QueryNear(at, radius + enemies.MaxRadius, hits);
            int killed = 0;
            for (int i = 0; i < hits.Count; i++)
            {
                Enemy e = hits[i];
                if (!e.Alive) continue;
                Vector2 away = e.Position - at;
                float reach = radius + e.Radius;
                if (away.sqrMagnitude > reach * reach) continue;

                if (e.Elite || e.Definition.IsBoss)
                {
                    if (!hitTough) continue;
                    if (away.sqrMagnitude > 1e-6f) e.Position += away.normalized * config.Knockback;
                    enemies.Damage(e, e.MaxHealth * config.BossDamageShare);
                    continue;
                }
                enemies.Slay(e);
                killed++;
            }
            hits.Clear();
            return killed;
        }

        private void EndSlowTime()
        {
            session.SetBreakSlow(1f);
            player.BreakGuard = false;
        }

        private void OnDestroy()
        {
            if (enemies != null && meter != null) enemies.OnEnemyKilled -= OnEnemyKilled;
        }
    }
}
