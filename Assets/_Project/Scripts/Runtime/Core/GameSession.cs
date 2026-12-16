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
    /// Time is frozen (time scale 0) while paused and in every phase but <see cref="RunPhase.Playing"/>. With an
    /// <see cref="RunConfig.Endless"/>, the run's length brings dawn instead of the win (GDD, "End of run and endless mode"):
    /// <see cref="OnDawn"/> and a harvest with the clock stopped, then <see cref="RunPhase.Dawn"/>, where the hero leaves
    /// (<see cref="Leave"/>: the win) or stays the night (<see cref="Stay"/>: <see cref="Endless"/>, the wave table looping
    /// from <see cref="WaveClock"/> until the hero falls).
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

        /// <summary>True once the hero stayed the night: endless mode, which only ends when the hero falls.</summary>
        public bool Endless { get; private set; }

        /// <summary>Seconds of the dawn harvest left: the clock is stopped, nothing spawns. 0 outside it.</summary>
        public float HarvestLeft { get; private set; }

        /// <summary>True during the dawn harvest.</summary>
        public bool IsHarvest => HarvestLeft > 0f;

        /// <summary>The endless loop numbers for this run (from its EndlessConfig; the defaults without one).</summary>
        public EndlessTimings EndlessTimings { get; private set; } = EndlessTimings.Default;

        /// <summary>The endless loop the night is in (1, 2, ...); 0 before the night.</summary>
        public int Loop => Endless ? EndlessLoop.LoopOf(Elapsed, EndlessTimings) : 0;

        /// <summary>The wave table's clock: the run clock, or in endless mode the loop's place in the table's second half.</summary>
        public float WaveClock => Endless ? EndlessLoop.WaveTime(Elapsed, EndlessTimings) : Elapsed;

        /// <summary>Raised when dawn breaks at the run's length: the horde turns to ash and the harvest starts.</summary>
        public event Action OnDawn;

        /// <summary>Raised when the hero stays the night, after the win is recorded.</summary>
        public event Action OnNightBegan;

        /// <summary>Raised with the loop number when an endless loop starts (the first as the night begins).</summary>
        public event Action<int> OnLoopStarted;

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
            Endless = false;
            HarvestLeft = 0f;
            EndlessTimings = config != null && config.Endless != null ? config.Endless.TimingsFor(config.RunDuration) : EndlessTimings.Default;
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

            if (Phase == RunPhase.Dawn)
            {
                if (Time.unscaledTime - dawnOpenedAt < DawnInputDelay) return;
                if (GameInput.ChoicePressed(0)) Leave();
                else if (GameInput.ChoicePressed(1)) Stay();
                return;
            }

            if (Phase == RunPhase.Playing && (config == null || config.AllowPause) && GameInput.PausePressed && !GameInput.IsRebinding)
                SetPaused(!IsPaused);
            if (!IsRunning) return;

            if (IsHarvest)
            {
                // The clock stands still while the hero gathers the ash's XP.
                HarvestLeft = Mathf.Max(0f, HarvestLeft - deltaTime);
                if (HarvestLeft <= 0f) OpenDawn();
                return;
            }

            float before = Elapsed;
            Elapsed += deltaTime;
            if (Endless)
            {
                if (EndlessLoop.StartedLoop(before, Elapsed, EndlessTimings)) OnLoopStarted?.Invoke(Loop);
                return;
            }
            if (config != null && config.RunDuration > 0f && Elapsed >= config.RunDuration && BossesAlive <= 0)
            {
                if (config.Endless != null) BreakDawn();
                else EndRun(true);
            }
        }

        /// <summary>Seconds the dawn choice ignores keys after it opens, so a held key does not choose.</summary>
        private const float DawnInputDelay = 0.35f;
        private float dawnOpenedAt;

        // Dawn: the run's length is reached with no boss alive. The horde turns to ash (EnemyService), then the harvest.
        private void BreakDawn()
        {
            HarvestLeft = Mathf.Max(0f, config.Endless.HarvestSeconds);
            Debug.Log($"[Hordebreak] Dawn at {Elapsed:0.0}s: {HarvestLeft:0} s of harvest.", this);
            OnDawn?.Invoke();
            if (HarvestLeft <= 0f) OpenDawn();
        }

        private void OpenDawn()
        {
            HarvestLeft = 0f;
            if (!SetPhase(RunPhase.Dawn)) return;
            dawnOpenedAt = Time.unscaledTime;
        }

        /// <summary>At the dawn choice: leave with the win. Ignored elsewhere.</summary>
        public void Leave()
        {
            if (Phase == RunPhase.Dawn) EndRun(true);
        }

        /// <summary>
        /// At the dawn choice: stay the night. The win is banked first (SaveService, on <see cref="OnNightBegan"/>), then the
        /// first loop starts. Ignored elsewhere.
        /// </summary>
        public void Stay()
        {
            if (Phase != RunPhase.Dawn) return;
            Endless = true;
            if (!SetPhase(RunPhase.Playing)) return;
            Debug.Log($"[Hordebreak] The hero stays the night at {Elapsed:0.0}s.", this);
            OnNightBegan?.Invoke();
            OnLoopStarted?.Invoke(Loop);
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
                Debug.Log($"[Hordebreak] Run {(phase == RunPhase.Won ? "won" : Endless ? "ended in the night" : "lost")} at {Elapsed:0.0}s with {Kills} kills.", this);
            return true;
        }

        /// <summary>Ends the run, won or lost. Ignored once the run is over.</summary>
        public void EndRun(bool won) => SetPhase(won ? RunPhase.Won : RunPhase.Lost);

        /// <summary>
        /// Testing only (the cheat panel): moves the run clock forward to <paramref name="seconds"/> (never back), to reach
        /// dawn or the Sexton quickly. Example: <c>session.CheatSkipTo(590f);</c>
        /// </summary>
        public void CheatSkipTo(float seconds)
        {
            if (seconds <= Elapsed || IsHarvest || !RunPhaseRules.CanChange(Phase, RunPhase.Won)) return;
            float before = Elapsed;
            Elapsed = seconds;
            Debug.Log($"[Hordebreak] Cheat: clock moved to {seconds:0.0}s.", this);
            if (Endless && EndlessLoop.StartedLoop(before, Elapsed, EndlessTimings)) OnLoopStarted?.Invoke(Loop);
        }

        /// <summary>
        /// Testing (the cheat panel): starts endless mode from anywhere in a run, as if the hero had reached dawn and
        /// stayed. At the dawn choice it stays; while playing it skips the rest of the night and the harvest, moves the
        /// clock to the run's length and begins the night, the win banked as staying banks it. True once the run is
        /// endless; false in a run with no endless mode, or paused, in a level-up or over.
        /// </summary>
        public bool CheatStartNight()
        {
            if (Endless) return true;
            if (config == null || config.Endless == null) return false;
            if (Phase == RunPhase.Dawn)
            {
                Stay();
                return Endless;
            }
            if (!IsRunning) return false;
            HarvestLeft = 0f;
            if (Elapsed < config.RunDuration) Elapsed = config.RunDuration;
            Endless = true;
            Debug.Log($"[Hordebreak] Cheat: the night begins at {Elapsed:0.0}s.", this);
            OnNightBegan?.Invoke();
            OnLoopStarted?.Invoke(Loop);
            return true;
        }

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
