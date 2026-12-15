using System;

namespace Hordebreak.Core
{
    /// <summary>
    /// The player's stats that upgrades change, as base values and multipliers. Weapons read the
    /// multipliers when they fire, so an upgrade applies to every weapon, owned or found later.
    /// </summary>
    public sealed class PlayerStats
    {
        /// <summary>The lowest the cooldown multiplier can fall: weapons fire at most 4x as often.</summary>
        public const float MinCooldownMultiplier = 0.25f;

        public float MoveSpeed { get; private set; }
        public float PickupRadius { get; private set; }
        public float DamageMultiplier { get; private set; } = 1f;
        public float CooldownMultiplier { get; private set; } = 1f;
        public float ProjectileSpeedMultiplier { get; private set; } = 1f;
        public float XpMultiplier { get; private set; } = 1f;
        public int ExtraProjectiles { get; private set; }
        public int ExtraPierce { get; private set; }
        public float Regeneration { get; private set; }

        /// <summary>
        /// Size of the area weapons only (blasts, strikes, auras, clouds and the sweep's reach), 1 = unchanged. Percents
        /// add: the Ashwitch's +15% and two Breadth stacks give 1 + 0.15 + 0.2 = 1.35 (GDD, "Characters"). Projectiles
        /// and Nova Ring have no area, so it never touches them.
        /// </summary>
        public float AreaMultiplier { get; private set; } = 1f;

        /// <summary>Damage taken off every hit (the shop's Armour). A hit never falls below 1 damage.</summary>
        public float Armour { get; private set; }

        /// <summary>Adds armour (negative amounts are ignored).</summary>
        public void AddArmour(float amount)
        {
            if (amount > 0f) Armour += amount;
        }

        /// <summary>
        /// Formula (GDD, "Meta-progression"): damage taken = max(1, hit - armour), and a hit below 1 is never raised.
        /// Example: armour 2 turns a 6 damage hit into 4 and a 2 damage hit into 1.
        /// </summary>
        public float Mitigate(float amount)
        {
            if (amount <= 0f || Armour <= 0f) return amount;
            return Math.Max(Math.Min(1f, amount), amount - Armour);
        }

        public PlayerStats(float moveSpeed, float pickupRadius, float regeneration = 0f)
        {
            MoveSpeed = moveSpeed;
            PickupRadius = pickupRadius;
            Regeneration = regeneration;
        }

        /// <summary>
        /// Applies one stat upgrade. Returns false for kinds the stats do not own
        /// (<see cref="UpgradeKind.MaxHealth"/>, <see cref="UpgradeKind.Heal"/>, <see cref="UpgradeKind.NewWeapon"/>).
        /// </summary>
        public bool Apply(UpgradeKind kind, float amount)
        {
            float percent = amount / 100f;
            switch (kind)
            {
                case UpgradeKind.MoveSpeed: MoveSpeed *= 1f + percent; return true;
                case UpgradeKind.PickupRadius: PickupRadius *= 1f + percent; return true;
                case UpgradeKind.Damage: DamageMultiplier += percent; return true;
                case UpgradeKind.Cooldown:
                    CooldownMultiplier = Math.Max(MinCooldownMultiplier, CooldownMultiplier * (1f - percent));
                    return true;
                case UpgradeKind.ProjectileSpeed: ProjectileSpeedMultiplier += percent; return true;
                case UpgradeKind.XpGain: XpMultiplier += percent; return true;
                case UpgradeKind.ExtraProjectile: ExtraProjectiles += (int)Math.Round(amount); return true;
                case UpgradeKind.Pierce: ExtraPierce += (int)Math.Round(amount); return true;
                case UpgradeKind.Regeneration: Regeneration += amount; return true;
                case UpgradeKind.Area: AreaMultiplier += percent; return true;
                default: return false;
            }
        }
    }
}
