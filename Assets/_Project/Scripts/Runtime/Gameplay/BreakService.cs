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
    /// player fires it with <see cref="GameInput.BreakPressed"/>: a shockwave runs out from the hero (<see cref="BreakWave"/>,
    /// 0.1) and every ordinary enemy dies as its front reaches them, while elites and bosses it reaches lose a share of their
    /// health and are pushed back; the world runs slow for a moment (<see cref="GameSession.SetBreakSlow"/>)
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
        private readonly HashSet<Enemy> struck = new HashSet<Enemy>();
        private SpriteBatch waveRing;
        private bool waving;
        private float waveAge, waveFront;
        private Vector2 waveAt;
        private int waveKills;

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

        /// <summary>Raised when the burst goes off, before its wave has hit anything (the HUD's impact frame).</summary>
        public event Action OnBurstStarted;

        /// <summary>Raised when the burst's wave has run its course, with how many enemies it killed.</summary>
        public event Action<int> OnBurst;

        /// <summary>The Break tuning (the HUD reads the impact frame's timing from it); null before a run is set up.</summary>
        public BreakConfig Config => config;

        /// <summary>The wave is running out from the hero.</summary>
        public bool IsWaving => waving;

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
            waving = false;
            struck.Clear();
            waveRing = config.WaveSheet != null ? new SpriteBatch(config.WaveSheet, 1) : null;
            waveRing?.MarkAsEffect();
            enemies.OnEnemyKilled += OnEnemyKilled;
        }

        public void Tick(float deltaTime)
        {
            if (meter == null) return;
            if (waving) DrawWave();
            if (!session.IsRunning) return;
            // The wave runs on game time at full speed: slow time does not slow it, a pause or a level-up holds it.
            if (waving) StepWave(deltaTime / Mathf.Max(0.05f, session.BreakSlow));

            if (meter.IsSlowing && meter.TickSlow(Mathf.Min(Time.unscaledDeltaTime, MaxRealStep))) EndSlowTime();

            meter.Tick(deltaTime);
            if (meter.IsFull && !wasFull)
            {
                audioService?.Play(config.ReadySfx);
                OnReady?.Invoke();
            }
            wasFull = meter.IsFull;

            if (GameInput.BreakPressed) Fire();
        }

        /// <summary>
        /// Releases the burst if the meter is full and not sealed (the Break press; the Editor autopilot calls it too);
        /// otherwise plays the not-ready sound. Returns whether it fired. Example: <c>if (breaker.IsReady) breaker.Fire();</c>
        /// </summary>
        public bool Fire()
        {
            if (meter == null || !session.IsRunning) return false;
            if (!Sealed && meter.TryFire())
            {
                Burst();
                return true;
            }
            audioService?.Play(config.NotReadySfx);
            return false;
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
            waveAt = player.Position;
            session.SetBreakSlow(config.SlowSpeed);
            player.BreakGuard = true;
            waving = true;
            waveAge = 0f;
            waveKills = 0;
            struck.Clear();

            vfx?.Play(config.BurstVfx, waveAt, 0f);
            audioService?.Play(config.BurstSfx);
            view?.Shake(config.BurstShake);
            OnBurstStarted?.Invoke();
            StepWave(0f);
        }

        // Moves the front on and hits what it has reached: every ordinary enemy inside it dies (a splitter's children,
        // born where it died, go on the next step), and each elite or boss is wounded and pushed back once.
        private void StepWave(float deltaTime)
        {
            waveAge += deltaTime;
            waveFront = BreakWave.Front(waveAge, config.WaveSeconds, config.BurstRadius);
            enemies.QueryNear(waveAt, waveFront + enemies.MaxRadius, hits);
            for (int i = 0; i < hits.Count; i++)
            {
                Enemy e = hits[i];
                if (!e.Alive) continue;
                Vector2 away = e.Position - waveAt;
                if (!BreakWave.Reached(away.magnitude, e.Radius, waveFront)) continue;

                if (e.Elite || e.Definition.IsBoss)
                {
                    if (!struck.Add(e)) continue;
                    if (away.sqrMagnitude > 1e-6f) e.Position += away.normalized * config.Knockback;
                    enemies.Damage(e, e.MaxHealth * config.BossDamageShare);
                    continue;
                }
                enemies.Slay(e);
                waveKills++;
            }
            hits.Clear();

            if (!BreakWave.Done(waveAge, config.WaveSeconds)) return;
            waving = false;
            struck.Clear();
            OnBurst?.Invoke(waveKills);
        }

        // The ring at the front, flat on the ground, thinning and cooling through its frames as it spreads.
        private void DrawWave()
        {
            if (waveRing == null) return;
            waveRing.Clear();
            float scale = WeaponMath.ScaleToRadius(Mathf.Max(0.1f, waveFront), waveRing.Sheet.WorldWidth);
            waveRing.Add(waveAt, PixelGrid.LightLayer, BreakWave.Frame(waveAge, config.WaveSeconds, waveRing.Sheet.FrameCount),
                false, false, 0f, scale);
            waveRing.Draw();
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
