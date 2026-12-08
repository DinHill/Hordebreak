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

        /// <summary>Raises the maximum and heals by the same amount, so the gain is felt at once.</summary>
        public void IncreaseMax(float amount)
        {
            if (amount <= 0f) return;
            Max += amount;
            Heal(amount);
        }
    }
}
