using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>
    /// What one weapon level adds on top of the one before (level 2 is the first step). Percent fields take whole
    /// percents. Design: GDD, "Weapon levels, slots and evolutions".
    /// </summary>
    [Serializable]
    public struct WeaponLevelStep
    {
        [Tooltip("+% damage.")]
        public float DamagePercent;
        [Tooltip("-% cooldown (multiplies: two steps of 15% give 72.25%).")]
        public float CooldownPercent;
        [Tooltip("+ projectiles, strikes, sweeps or clouds per attack.")]
        public int Projectiles;
        [Tooltip("+ enemies each projectile passes through.")]
        public int Pierce;
        [Tooltip("+% area radius (blasts, strikes, auras, clouds, sweep reach).")]
        public float AreaPercent;
        [Tooltip("+% projectile lifetime and cloud duration.")]
        public float DurationPercent;
        [Tooltip("The card's text for this level. Empty: written from the numbers.")]
        public string Text;

        public WeaponLevelStep(float damagePercent = 0f, float cooldownPercent = 0f, int projectiles = 0, int pierce = 0,
            float areaPercent = 0f, float durationPercent = 0f, string text = "")
        {
            DamagePercent = damagePercent;
            CooldownPercent = cooldownPercent;
            Projectiles = projectiles;
            Pierce = pierce;
            AreaPercent = areaPercent;
            DurationPercent = durationPercent;
            Text = text;
        }

        /// <summary>The GDD's default table: level 2 +1 count, 3 +25% damage, 4 -15% cooldown, 5 +1 count and +25% damage.</summary>
        public static List<WeaponLevelStep> DefaultTable() => new List<WeaponLevelStep>
        {
            new WeaponLevelStep(projectiles: 1),
            new WeaponLevelStep(damagePercent: 25f),
            new WeaponLevelStep(cooldownPercent: 15f),
            new WeaponLevelStep(damagePercent: 25f, projectiles: 1),
        };
    }
}
