using System;
using Hordebreak.Bootstrap;
using Hordebreak.Data;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hordebreak.Core
{
    /// <summary>
    /// The session: the first service to start and to update. It owns the run: its config, its phase
    /// (<see cref="RunPhase"/>), the run clock, the kill count, the run's random numbers and pausing.
    /// Time is frozen (time scale 0) while paused and in every phase but <see cref="RunPhase.Playing"/>.
    /// It is also the reference example of a service: priorities editable in the Inspector, no Awake,
    /// Start or Update, and other services fetched in <see cref="Initialize"/>.
    /// </summary>
    public sealed class GameSession : MonoBehaviour, IGameService, ITickService
    {
        [Header("Bootstrap")]
        [Tooltip("Lower starts first. Default: ServicePriorities.StartCore.")]
        [SerializeField] private int startPriority = ServicePriorities.StartCore;
        [Tooltip("Lower updates first. Default: ServicePriorities.TickCore.")]
        [SerializeField] private int tickPriority = ServicePriorities.TickCore;

        [Header("Run")]
        [Tooltip("The run to play: player, waves, XP curve, weapons and upgrades.")]
        [SerializeField] private RunConfig config;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        /// <summary>The run's tuning. Every gameplay service reads its data from here.</summary>
        public RunConfig Config => config;

        public bool IsPaused { get; private set; }
        public RunPhase Phase { get; private set; } = RunPhase.Playing;

        /// <summary>True while the world simulates: playing and not paused.</summary>
        public bool IsRunning => Phase == RunPhase.Playing && !IsPaused;

        /// <summary>Seconds of play this run (frozen time does not count).</summary>
        public float Elapsed { get; private set; }

        public int Kills { get; private set; }

        /// <summary>Gold picked up this run (chests, Gold cards); banked into the save when the run ends.</summary>
        public int Gold { get; private set; }

        /// <summary>
        /// Bosses alive now, kept by BossService. While any lives the timer may pass the run's length, but the run is won
        /// only once every boss is dead (GDD, "Elites and bosses").
        /// </summary>
        public int BossesAlive { get; set; }

        /// <summary>Raised with the gold total whenever gold is added.</summary>
        public event Action<int> OnGoldChanged;

        /// <summary>The run's random numbers, seeded from the config (0 = a new seed each run).</summary>
        public System.Random Random { get; private set; } = new System.Random();

        /// <summary>Raised with the new state whenever the game pauses or resumes.</summary>
        public event Action<bool> OnPauseChanged;

        /// <summary>Raised with the new phase whenever it changes.</summary>
        public event Action<RunPhase> OnPhaseChanged;

        public void Initialize(ServiceRegistry services)
        {
            IsPaused = false;
            Phase = RunPhase.Playing;
            Elapsed = 0f;
            Kills = 0;
            Gold = 0;
            BossesAlive = 0;
            int seed = config != null && config.RandomSeed != 0 ? config.RandomSeed : Environment.TickCount;
            Random = new System.Random(seed);
            ApplyTimeScale();
        }

        /// <summary>
        /// Restarts the run's random numbers from <paramref name="seed"/>, so a run plays out the same way every time:
        /// for replays and tests. Call it before the first tick. Example: <c>session.Reseed(2);</c>
        /// </summary>
        public void Reseed(int seed) => Random = new System.Random(seed);

        public void Tick(float deltaTime)
        {
            if (RunPhaseRules.IsOver(Phase))
            {
                if (GameInput.ConfirmPressed) Restart();
                return;
            }

            if (Phase == RunPhase.Playing && (config == null || config.AllowPause) && GameInput.PausePressed && !GameInput.IsRebinding)
                SetPaused(!IsPaused);
            if (!IsRunning) return;

            Elapsed += deltaTime;
            if (config != null && config.RunDuration > 0f && Elapsed >= config.RunDuration && BossesAlive <= 0) EndRun(true);
        }

        /// <summary>Pauses or resumes. Does nothing if already in that state.</summary>
        public void SetPaused(bool paused)
        {
            if (paused == IsPaused) return;
            IsPaused = paused;
            ApplyTimeScale();
            OnPauseChanged?.Invoke(paused);
        }

        /// <summary>Moves the run to <paramref name="phase"/> if <see cref="RunPhaseRules.CanChange"/> allows it.</summary>
        public bool SetPhase(RunPhase phase)
        {
            if (!RunPhaseRules.CanChange(Phase, phase)) return false;
            Phase = phase;
            if (phase != RunPhase.Playing) IsPaused = false;
            ApplyTimeScale();
            OnPhaseChanged?.Invoke(phase);
            if (RunPhaseRules.IsOver(phase))
                Debug.Log($"[Hordebreak] Run {(phase == RunPhase.Won ? "won" : "lost")} at {Elapsed:0.0}s with {Kills} kills.", this);
            return true;
        }

        /// <summary>Ends the run, won or lost. Ignored once the run is over.</summary>
        public void EndRun(bool won) => SetPhase(won ? RunPhase.Won : RunPhase.Lost);

        /// <summary>Adds gold to this run's total.</summary>
        public void AddGold(int amount)
        {
            if (amount <= 0) return;
            Gold += amount;
            OnGoldChanged?.Invoke(Gold);
        }

        /// <summary>Counts one enemy killed.</summary>
        public void AddKill() => Kills++;

        /// <summary>Reloads the scene for a fresh run.</summary>
        public void Restart()
        {
            Time.timeScale = 1f;
            Scene scene = SceneManager.GetActiveScene();
            SceneManager.LoadScene(scene.buildIndex >= 0 ? scene.buildIndex : 0);
        }

        /// <summary>How fast the world runs while playing: 1, or less for the slow mode option (OptionsService).</summary>
        public float Speed { get; private set; } = 1f;

        /// <summary>Sets <see cref="Speed"/> (kept between 0.25 and 1) and applies it at once.</summary>
        public void SetSpeed(float speed)
        {
            Speed = Mathf.Clamp(speed, 0.25f, 1f);
            ApplyTimeScale();
        }

        /// <summary>The cheat panel's game speed (x0.5 to x4), on top of <see cref="Speed"/>. 1 outside testing.</summary>
        public float CheatSpeed { get; private set; } = 1f;

        /// <summary>
        /// Sets <see cref="CheatSpeed"/> (kept between 0.1 and 8) and applies it at once; it lasts through pauses and
        /// level-ups until the scene reloads. Example: <c>session.SetCheatSpeed(4f);</c>
        /// </summary>
        public void SetCheatSpeed(float speed)
        {
            CheatSpeed = Mathf.Clamp(speed, 0.1f, 8f);
            ApplyTimeScale();
        }

        /// <summary>The world's speed during a Break's slow time (BreakService), on top of the others; 1 otherwise.</summary>
        public float BreakSlow { get; private set; } = 1f;

        /// <summary>
        /// Sets <see cref="BreakSlow"/> (kept between 0.05 and 1) and applies it at once. Example: <c>session.SetBreakSlow(0.3f);</c>,
        /// then <c>session.SetBreakSlow(1f);</c> when the slow time ends.
        /// </summary>
        public void SetBreakSlow(float speed)
        {
            BreakSlow = Mathf.Clamp(speed, 0.05f, 1f);
            ApplyTimeScale();
        }

        private void ApplyTimeScale() => Time.timeScale = IsPaused || Phase != RunPhase.Playing ? 0f : Speed * CheatSpeed * BreakSlow;

        private void OnDestroy() => Time.timeScale = 1f;
    }
}
