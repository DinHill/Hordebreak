using System;
using System.Collections.Generic;
using Hordebreak.Data;

namespace Hordebreak.Core
{
    /// <summary>Where a boss is in its attack cycle.</summary>
    public enum BossState
    {
        /// <summary>Walking at the hero, waiting out the next attack's cooldown.</summary>
        Chasing = 0,
        /// <summary>Standing still while the attack is shown on the ground.</summary>
        Windup = 1,
        /// <summary>Carrying the attack out over time (a charge's dash).</summary>
        Acting = 2,
        /// <summary>A short pause after an attack, before chasing again.</summary>
        Recovering = 3,
    }

    /// <summary>What happened in one <see cref="BossBrain.Advance"/>, for the service to act on.</summary>
    public enum BossEvent
    {
        None = 0,
        /// <summary>The current attack's windup began: show its telegraph.</summary>
        WindupStarted = 1,
        /// <summary>The windup ended: the attack lands (or its dash begins).</summary>
        Landed = 2,
        /// <summary>The attack's action ended (the dash stops).</summary>
        ActEnded = 3,
    }

    /// <summary>
    /// A boss's attack cycle, as an explicit state machine with no scene dependencies (tests cover it). It cycles through
    /// the boss's attacks in order. Transitions:
    /// <list type="table">
    /// <item><term>Chasing</term><description>to Windup once the current attack's cooldown has passed (WindupStarted).</description></item>
    /// <item><term>Windup</term><description>to Acting once the windup has passed (Landed); straight to Recovering when the attack has no action time.</description></item>
    /// <item><term>Acting</term><description>to Recovering once the action time has passed (ActEnded).</description></item>
    /// <item><term>Recovering</term><description>to Chasing after <see cref="RecoverSeconds"/>; the next attack becomes current.</description></item>
    /// </list>
    /// A boss with no attacks only chases. Design: GDD, "Elites and bosses".
    /// <code>
    /// var brain = new BossBrain(definition.Attacks);
    /// switch (brain.Advance(deltaTime)) { case BossEvent.WindupStarted: ShowTelegraph(brain.Current); break; ... }
    /// </code>
    /// </summary>
    public sealed class BossBrain
    {
        /// <summary>Seconds a boss pauses after each attack.</summary>
        public const float RecoverSeconds = 0.6f;

        private IReadOnlyList<BossAttack> attacks;
        private float timer;

        public BossState State { get; private set; } = BossState.Chasing;

        /// <summary>The index of the attack being waited for, shown or carried out.</summary>
        public int AttackIndex { get; private set; }

        /// <summary>The attack being waited for, shown or carried out; null for a boss with no attacks.</summary>
        public BossAttack Current => attacks != null && attacks.Count > 0 ? attacks[AttackIndex] : null;

        /// <summary>Seconds spent in the current state.</summary>
        public float StateTime => timer;

        public BossBrain(IReadOnlyList<BossAttack> attacks = null)
        {
            Reset(attacks);
        }

        /// <summary>Starts the cycle over with <paramref name="newAttacks"/>: chasing, toward the first attack. Lets a pooled brain serve a new boss.</summary>
        public void Reset(IReadOnlyList<BossAttack> newAttacks)
        {
            attacks = newAttacks;
            AttackIndex = 0;
            Enter(BossState.Chasing);
        }

        /// <summary>Moves the cycle on by <paramref name="deltaTime"/> and reports the one transition that happened, if any.</summary>
        public BossEvent Advance(float deltaTime)
        {
            BossAttack attack = Current;
            if (attack == null) return BossEvent.None;
            timer += Math.Max(0f, deltaTime);

            switch (State)
            {
                case BossState.Chasing:
                    if (timer < attack.Cooldown) return BossEvent.None;
                    Enter(BossState.Windup);
                    return BossEvent.WindupStarted;
                case BossState.Windup:
                    if (timer < attack.Windup) return BossEvent.None;
                    Enter(attack.ActSeconds > 0f ? BossState.Acting : BossState.Recovering);
                    return BossEvent.Landed;
                case BossState.Acting:
                    if (timer < attack.ActSeconds) return BossEvent.None;
                    Enter(BossState.Recovering);
                    return BossEvent.ActEnded;
                default:
                    if (timer < RecoverSeconds) return BossEvent.None;
                    AttackIndex = (AttackIndex + 1) % attacks.Count;
                    Enter(BossState.Chasing);
                    return BossEvent.None;
            }
        }

        /// <summary>True while the boss should walk at the hero; false while it stands for a windup or recovers.</summary>
        public bool Walks => State == BossState.Chasing;

        private void Enter(BossState state)
        {
            State = state;
            timer = 0f;
        }
    }
}
