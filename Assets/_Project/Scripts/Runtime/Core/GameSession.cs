using System;
using Hordebreak.Bootstrap;
using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>
    /// The session: the first service to start and to update. It owns pausing (Esc or gamepad Start
    /// freezes time). Grow it into the game's orchestrator: phases (title, playing, results), config,
    /// save data, and the calls other systems make when something happens.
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

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        public bool IsPaused { get; private set; }

        /// <summary>Raised with the new state whenever the game pauses or resumes.</summary>
        public event Action<bool> OnPauseChanged;

        public void Initialize(ServiceRegistry services)
        {
            // Fetch other services here, for example: player = services.Get<Player>();
            // Every service is registered before any starts, so order only decides who initialises first.
            IsPaused = false;
            Time.timeScale = 1f;
        }

        public void Tick(float deltaTime)
        {
            if (GameInput.PausePressed) SetPaused(!IsPaused);
        }

        /// <summary>Pauses (time scale 0) or resumes (time scale 1). Does nothing if already in that state.</summary>
        public void SetPaused(bool paused)
        {
            if (paused == IsPaused) return;
            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
            OnPauseChanged?.Invoke(paused);
        }

        private void OnDestroy() => Time.timeScale = 1f;
    }
}
