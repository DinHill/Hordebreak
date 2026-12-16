using System;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// The Sexton (GDD: "End of run and endless mode"): at 20:00 of an endless night a gaunt bell-ringer steps out of the
    /// dark outside the view and walks at the hero at one and a half times the hero's base speed, so in the end it always
    /// catches up. It cannot be hurt, slowed or Broken: it is not part of the horde. Its hand bell rings faster as it nears,
    /// the HUD shows a banner and an arrow to it, and its touch ends the run whatever health or Second wind is left
    /// (<see cref="PlayerService.Fall"/>). Only the cheat panel's god mode stops it. Off in a run with no
    /// <see cref="RunConfig.Endless"/> and before the hero stays the night.
    /// <code>
    /// if (sexton.IsComing) PlaceArrow(cam, area, sexton.Position);
    /// </code>
    /// </summary>
    public sealed class SextonService : MonoBehaviour, IGameService, ITickService
    {
        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartSexton;
        [SerializeField] private int tickPriority = ServicePriorities.TickSexton;

        private GameSession session;
        private PlayerService player;
        private AudioService audioService;
        private VfxService vfx;
        private EndlessConfig config;
        private RigBatch batch;
        private System.Random random;
        private float clock, bellWait;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        /// <summary>False in a run with no EndlessConfig (the lobby).</summary>
        public bool Enabled => config != null;

        /// <summary>True from the moment the Sexton appears.</summary>
        public bool IsComing { get; private set; }

        /// <summary>Where the Sexton walks (valid while <see cref="IsComing"/>).</summary>
        public Vector2 Position { get; private set; }

        /// <summary>Raised when the Sexton appears.</summary>
        public event Action OnArrived;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            config = session.Config != null ? session.Config.Endless : null;
            IsComing = false;
            if (config == null) return;

            player = services.Get<PlayerService>();
            services.TryGet(out audioService);
            services.TryGet(out vfx);
            random = new System.Random(session.Random.Next());
            clock = bellWait = 0f;
            if (batch == null && config.SextonRig != null) batch = new RigBatch(config.SextonRig, 1);
        }

        public void Tick(float deltaTime)
        {
            if (config == null) return;
            if (session.IsRunning)
            {
                clock += deltaTime;
                Simulate(deltaTime);
            }
            Render();
        }

        private void Simulate(float deltaTime)
        {
            if (!IsComing)
            {
                if (session.Endless && EndlessLoop.SextonDue(session.Elapsed, session.EndlessTimings)) Arrive();
                return;
            }

            // Straight at the hero, through everything: nothing on the ground holds it.
            Vector2 to = player.Position - Position;
            float distance = to.magnitude;
            float step = config.SextonSpeed * player.BaseMoveSpeed * deltaTime;
            if (distance > 1e-4f) Position += to / distance * Mathf.Min(step, distance);

            float reach = config.SextonRadius + player.Radius;
            if ((player.Position - Position).sqrMagnitude <= reach * reach)
            {
                if (!player.GodMode) Debug.Log($"[Hordebreak] The Sexton takes the hero at {session.Elapsed:0.0}s.");
                player.Fall();
                return;
            }

            // The bell rings faster as it nears.
            bellWait -= deltaTime;
            if (bellWait <= 0f)
            {
                audioService?.Play(config.SextonBellSfx);
                float near = Mathf.InverseLerp(config.BellNearDistance, config.SextonDistance, distance);
                bellWait = Mathf.Lerp(config.BellGapNear, config.BellGapFar, near);
            }
        }

        private void Arrive()
        {
            float angle = (float)(random.NextDouble() * 360.0);
            Position = player.Position + GroundPlane.Direction(angle) * config.SextonDistance;
            IsComing = true;
            bellWait = config.BellGapFar;
            audioService?.Play(config.SextonArriveSfx);
            vfx?.Play(config.SextonArriveVfx, Position, 0f);
            Debug.Log($"[Hordebreak] The Sexton comes at {session.Elapsed:0.0}s.");
            OnArrived?.Invoke();
        }

        private void Render()
        {
            if (batch == null) return;
            batch.Clear();
            if (IsComing) batch.Add(Position, RigPose.YawToward(player.Position - Position), clock, 1f, false, config.SextonScale);
            batch.Draw();
        }

        /// <summary>
        /// Testing only: the Sexton comes now. Before dawn it starts the night first (see
        /// <see cref="GameSession.CheatStartNight"/>), so one press brings him from anywhere in a run.
        /// </summary>
        public void CheatComeNow()
        {
            if (config == null || IsComing) return;
            if (!session.CheatStartNight()) return;
            if (session.IsRunning) Arrive();
        }
    }
}
