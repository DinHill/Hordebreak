namespace Hordebreak.Core
{
    /// <summary>
    /// What a level-up upgrade changes. Percent kinds take whole percents (10 = +10%).
    /// </summary>
    public enum UpgradeKind
    {
        /// <summary>+amount max health, and heals the same amount.</summary>
        MaxHealth,
        /// <summary>Heals amount health at once.</summary>
        Heal,
        /// <summary>+amount% move speed.</summary>
        MoveSpeed,
        /// <summary>+amount% XP pickup radius.</summary>
        PickupRadius,
        /// <summary>+amount% damage for every weapon.</summary>
        Damage,
        /// <summary>-amount% weapon cooldowns (multiplicative, floored).</summary>
        Cooldown,
        /// <summary>+amount% projectile speed.</summary>
        ProjectileSpeed,
        /// <summary>+amount projectiles per shot for every weapon.</summary>
        ExtraProjectile,
        /// <summary>+amount enemies each projectile passes through.</summary>
        Pierce,
        /// <summary>+amount% XP from gems.</summary>
        XpGain,
        /// <summary>+amount health regenerated per second.</summary>
        Regeneration,
        /// <summary>Adds the upgrade's weapon to the player's arsenal.</summary>
        NewWeapon,
        /// <summary>+amount gold (a fallback card).</summary>
        Gold,
        /// <summary>+% size for the area weapons (Breadth, the Ashwitch). Last, so saved kinds keep their numbers.</summary>
        Area
    }
}
