using System;
using System.Collections.Generic;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// The bosses on the field: warns of each one <see cref="WaveConfig.BossWarningSeconds"/> before its wave, runs each
    /// one's attack cycle (<see cref="BossBrain"/>) and carries its attacks out: Summon (monsters round it), Slam (a ring
    /// that lands where it stands), Charge (a warning line, then a dash), Volley (a fan or ring of shots) and Rain (marked
    /// spots that are struck from above). Keeps <see cref="GameSession.BossesAlive"/>, so the run is not won while one
    /// lives, and names the boss the health bar shows (<see cref="Featured"/>). Design: GDD "Elites and bosses".
    /// <code>
    /// bosses.OnBossWarning += def => hud.ShowBanner(def.DisplayName);
    /// Enemy boss = bosses.Featured; if (boss != null) bar.value = boss.Health / boss.MaxHealth;
    /// </code>
    /// </summary>
    public sealed class BossService : MonoBehaviour, IGameService, ITickService
    {
        /// <summary>Bosses tracked at once; more than this fight with no attacks (only chase).</summary>
        public const int MaxBosses = 4;

        private sealed class Slot
        {
            public Enemy Enemy;
            public readonly BossBrain Brain = new BossBrain();
            public Vector2 ChargeDirection;
        }

        private struct Warning
        {
            public float Time;
            public EnemyDefinition Boss;
            public bool Shown;
        }

        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartBosses;
        [SerializeField] private int tickPriority = ServicePriorities.TickBosses;

        private GameSession session;
        private PlayerService player;
        private EnemyService enemies;
        private TelegraphService telegraphs;
        private HostileShotService hostile;
        private CameraFollow cameraFollow;
        private VfxConfig vfx;
        private readonly Slot[] slots = new Slot[MaxBosses];
        private readonly List<Warning> warnings = new List<Warning>(8);

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        /// <summary>The boss the health bar follows: the living one with the most health left, or null.</summary>
        public Enemy Featured { get; private set; }

        /// <summary>Raised <see cref="WaveConfig.BossWarningSeconds"/> before a boss wave starts.</summary>
        public event Action<EnemyDefinition> OnBossWarning;

        /// <summary>Raised when a boss arrives on the field.</summary>
        public event Action<Enemy> OnBossArrived;

        /// <summary>Raised when a boss dies.</summary>
        public event Action<Enemy> OnBossDefeated;

        /// <summary>Raised when a boss starts winding an attack up, at where it stands.</summary>
        public event Action<BossAttack, Vector2> OnAttackWindup;

        /// <summary>Raised when a boss's attack lands (a dash begins, shots fly, monsters appear).</summary>
        public event Action<BossAttack, Vector2> OnAttackLanded;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            player = services.Get<PlayerService>();
            enemies = services.Get<EnemyService>();
            telegraphs = services.Get<TelegraphService>();
            hostile = services.Get<HostileShotService>();
            services.TryGet(out cameraFollow);
            vfx = session.Config.Vfx;
            for (int i = 0; i < slots.Length; i++) slots[i] = new Slot();
            session.BossesAlive = 0;
            Featured = null;

            warnings.Clear();
            WaveConfig waves = session.Config.Waves;
            if (waves != null)
            {
                foreach (SpawnWave wave in waves.Waves)
                {
                    if (wave?.Enemy == null || !wave.Enemy.IsBoss) continue;
                    warnings.Add(new Warning { Time = wave.StartTime - waves.BossWarningSeconds, Boss = wave.Enemy });
                }
            }

            enemies.OnEnemySpawned += OnEnemySpawned;
            enemies.OnEnemyKilled += OnEnemyKilled;
        }

        public void Tick(float deltaTime)
        {
            if (!session.IsRunning) return;
            CheckWarnings();

            Featured = null;
            for (int i = 0; i < slots.Length; i++)
            {
                Slot slot = slots[i];
                if (slot.Enemy == null) continue;
                if (!slot.Enemy.Alive)
                {
                    Release(slot); // Removed without a kill event: should not happen, but never leave the run unwinnable.
                    continue;
                }
                Act(slot, deltaTime);
                if (Featured == null || slot.Enemy.Health > Featured.Health) Featured = slot.Enemy;
            }
        }

        private void CheckWarnings()
        {
            for (int i = 0; i < warnings.Count; i++)
            {
                Warning w = warnings[i];
                if (w.Shown || session.Elapsed < w.Time) continue;
                w.Shown = true;
                warnings[i] = w;
                OnBossWarning?.Invoke(w.Boss);
            }
        }

        private void OnEnemySpawned(Enemy enemy)
        {
            if (!enemy.Definition.IsBoss) return;
            session.BossesAlive++;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i].Enemy != null) continue;
                slots[i].Enemy = enemy;
                slots[i].Brain.Reset(enemy.Definition.Attacks);
                break;
            }
            OnBossArrived?.Invoke(enemy);
        }

        private void OnEnemyKilled(Enemy enemy)
        {
            if (!enemy.Definition.IsBoss) return;
            bool tracked = false;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i].Enemy != enemy) continue;
                Release(slots[i]);
                tracked = true;
                break;
            }
            if (!tracked) session.BossesAlive = Mathf.Max(0, session.BossesAlive - 1);
            if (Featured == enemy) Featured = null;
            OnBossDefeated?.Invoke(enemy);
        }

        private void Release(Slot slot)
        {
            slot.Enemy.HoldStill = false;
            slot.Enemy = null;
            slot.Brain.Reset(null);
            session.BossesAlive = Mathf.Max(0, session.BossesAlive - 1);
        }

        private void Act(Slot slot, float deltaTime)
        {
            Enemy boss = slot.Enemy;
            BossBrain brain = slot.Brain;
            BossEvent happened = brain.Advance(deltaTime);
            boss.HoldStill = !brain.Walks;
            BossAttack attack = brain.Current;
            if (attack == null || happened == BossEvent.None || happened == BossEvent.ActEnded) return;

            Vector2 toHero = player.Position - boss.Position;
            if (happened == BossEvent.WindupStarted)
            {
                Windup(slot, attack, toHero);
                OnAttackWindup?.Invoke(attack, boss.Position);
                return;
            }
            Land(slot, attack, toHero);
            OnAttackLanded?.Invoke(attack, boss.Position);
        }

        private void Windup(Slot slot, BossAttack attack, Vector2 toHero)
        {
            Enemy boss = slot.Enemy;
            switch (attack.Kind)
            {
                case BossAttackKind.Slam:
                    // The ring lands by itself after the windup, hurting the hero if still inside.
                    telegraphs.Strike(boss.Position, attack.Radius + boss.Radius, attack.Windup, attack.Damage, attack.LandVfx,
                        attack.LandSfx, attack.FallModel, false, boss.Definition.DisplayName);
                    break;
                case BossAttackKind.Charge:
                    slot.ChargeDirection = toHero.sqrMagnitude > 1e-6f ? toHero.normalized : Vector2.right;
                    telegraphs.Warn(boss.Position, slot.ChargeDirection, attack.Range, boss.Radius, attack.Windup);
                    break;
                case BossAttackKind.Rain:
                    // Each spot lands after its own windup, the first under the hero.
                    telegraphs.Rain(attack, player.Position, session.Random, boss.Definition.DisplayName);
                    break;
            }
        }

        private void Land(Slot slot, BossAttack attack, Vector2 toHero)
        {
            Enemy boss = slot.Enemy;
            switch (attack.Kind)
            {
                case BossAttackKind.Summon:
                    if (attack.Summon == null) break;
                    for (int i = 0; i < attack.Count; i++)
                    {
                        float angle = 360f * i / Mathf.Max(1, attack.Count);
                        Vector2 at = boss.Position + GroundPlane.Direction(angle) * (attack.Radius + boss.Radius);
                        if (!enemies.Spawn(attack.Summon, at)) break;
                    }
                    break;
                case BossAttackKind.Slam:
                    if (cameraFollow != null && vfx != null) cameraFollow.Shake(vfx.BossShake);
                    break;
                case BossAttackKind.Charge:
                    // The dash covers the warning line in the attack's duration, at least the boss's speed times the multiplier.
                    float speed = Mathf.Max(boss.Definition.MoveSpeed * attack.SpeedMultiplier, attack.Range / Mathf.Max(0.05f, attack.Duration));
                    boss.ForcedVelocity = slot.ChargeDirection * speed;
                    boss.ForcedTimer = attack.Duration;
                    break;
                case BossAttackKind.Volley:
                    if (attack.Shot != null && attack.Shot.IsSet) hostile.Fire(attack.Shot, boss.Position, toHero, boss.Definition.DisplayName);
                    break;
            }
        }
    }
}
