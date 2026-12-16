using System;

namespace Hordebreak.Core
{
    /// <summary>Hit points: damage, healing and a maximum that upgrades can raise.</summary>
    public sealed class Health
    {
        public float Max { get; private set; }
        public float Current { get; private set; }
        public bool IsDead => Current <= 0f;

        /// <summary>Current divided by max, 0 to 1.</summary>
        public float Fraction => Max > 0f ? Current / Max : 0f;

        public Health(float max)
        {
            if (max <= 0f) throw new ArgumentOutOfRangeException(nameof(max), "Max health must be positive.");
            Max = max;
            Current = max;
        }

        /// <summary>Removes health and returns true only on the hit that kills. Ignored once dead.</summary>
        public bool TakeDamage(float amount)
        {
            if (IsDead || amount <= 0f) return false;
            Current = Math.Max(0f, Current - amount);
            return IsDead;
        }

        /// <summary>Restores health up to the maximum. Does nothing once dead.</summary>
        public void Heal(float amount)
        {
            if (IsDead || amount <= 0f) return;
            Current = Math.Min(Max, Current + amount);
        }

        /// <summary>Brings the dead back with <paramref name="fraction"/> of the maximum (the shop's Second wind). Ignored while alive.</summary>
        public void Revive(float fraction)
        {
            if (!IsDead) return;
            Current = Math.Max(1f, Max * Math.Min(1f, Math.Max(0f, fraction)));
        }

        /// <summary>
        /// Raises the maximum and heals by the same amount times <paramref name="healShare"/>, so the gain is felt at once.
        /// A share of 0 raises the maximum only (a keeper's Bloodless curse: no healing in any way).
        /// <code>health.IncreaseMax(20f);          // max +20, current +20
        /// health.IncreaseMax(20f, 0f);      // max +20, current unchanged</code>
        /// </summary>
        public void IncreaseMax(float amount, float healShare = 1f)
        {
            if (amount <= 0f) return;
            Max += amount;
            Heal(amount * Math.Max(0f, healShare));
        }

        /// <summary>
        /// Lowers the maximum by <paramref name="amount"/>, never below 1, and trims current health to it (the cheat
        /// panel's passive removal).
        /// <code>health.DecreaseMax(20f);   // max 120 -> 100, current 115 -> 100</code>
        /// </summary>
        public void DecreaseMax(float amount)
        {
            if (amount <= 0f) return;
            Max = Math.Max(1f, Max - amount);
            if (Current > Max) Current = Max;
        }
    }
}
