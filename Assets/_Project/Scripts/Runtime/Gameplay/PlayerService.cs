using System;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// The player: moves with <see cref="GameInput.Move"/> on the ground plane, owns health and stats,
    /// takes hits with a short invulnerability window, and ends the run on death.
    /// Design: design/game-brief.md, "Player".
    /// </summary>
    public sealed class PlayerService : MonoBehaviour, IGameService, ITickService
    {
        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartPlayer;
        [SerializeField] private int tickPriority = ServicePriorities.TickPlayer;

        [Header("Scene")]
        [Tooltip("The player's visible body, moved every frame. Defaults to this object's transform.")]
        [SerializeField] private Transform body;

        private GameSession session;
        private PlayerConfig config;
        private float arenaHalfSize;
        private float invulnerableFor;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        public PlayerStats Stats { get; private set; }
        public Health Health { get; private set; }

        /// <summary>Position on the ground plane.</summary>
        public Vector2 Position { get; private set; }

        /// <summary>The last direction the player moved in (unit length).</summary>
        public Vector2 Facing { get; private set; } = Vector2.up;

        public float Radius => config.Radius;
        public bool IsInvulnerable => invulnerableFor > 0f;

        /// <summary>Raised with the damage taken, after it is applied.</summary>
        public event Action<float> OnDamaged;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            RunConfig run = session.Config;
            if (run == null || run.Player == null)
                throw new InvalidOperationException("[Hordebreak] GameSession needs a RunConfig with a PlayerConfig. Run Tools > Hordebreak > Build Survivor Content.");

            config = run.Player;
            arenaHalfSize = run.ArenaHalfSize;
            if (body == null) body = transform;
            Stats = new PlayerStats(config.MoveSpeed, config.PickupRadius, config.Regeneration);
            Health = new Health(config.MaxHealth);
            Position = GroundPlane.FromWorld(body.position);
            invulnerableFor = 0f;
        }

        public void Tick(float deltaTime)
        {
            if (!session.IsRunning) return;

            Vector2 move = GameInput.Move;
            if (move.sqrMagnitude > 0.0001f)
            {
                Facing = move.normalized;
                Vector2 next = Position + move * (Stats.MoveSpeed * deltaTime);
                next.x = Mathf.Clamp(next.x, -arenaHalfSize, arenaHalfSize);
                next.y = Mathf.Clamp(next.y, -arenaHalfSize, arenaHalfSize);
                Position = next;
            }

            if (invulnerableFor > 0f) invulnerableFor -= deltaTime;
            if (Stats.Regeneration > 0f) Health.Heal(Stats.Regeneration * deltaTime);

            body.SetPositionAndRotation(GroundPlane.ToWorld(Position, body.position.y), GroundPlane.Facing(Facing));
        }

        /// <summary>Applies a hit unless the player is invulnerable, dead or the run is not running.</summary>
        public void TakeDamage(float amount)
        {
            if (amount <= 0f || invulnerableFor > 0f || Health.IsDead || !session.IsRunning) return;

            bool died = Health.TakeDamage(amount);
            invulnerableFor = config.InvulnerabilitySeconds;
            OnDamaged?.Invoke(amount);
            if (died) session.EndRun(false);
        }

        /// <summary>Applies a health or stat upgrade. Returns false for kinds the player does not own (NewWeapon).</summary>
        public bool ApplyUpgrade(UpgradeKind kind, float amount)
        {
            switch (kind)
            {
                case UpgradeKind.MaxHealth: Health.IncreaseMax(amount); return true;
                case UpgradeKind.Heal: Health.Heal(amount); return true;
                default: return Stats.Apply(kind, amount);
            }
        }
    }
}
