using System.Collections.Generic;
using System.Text;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>A weapon's stats at its current level, as multipliers and additions on its base values.</summary>
    public readonly struct WeaponBoost
    {
        public readonly float Damage;
        public readonly float Cooldown;
        public readonly int Projectiles;
        public readonly int Pierce;
        public readonly float Area;
        public readonly float Duration;

        public WeaponBoost(float damage, float cooldown, int projectiles, int pierce, float area, float duration)
        {
            Damage = damage;
            Cooldown = cooldown;
            Projectiles = projectiles;
            Pierce = pierce;
            Area = area;
            Duration = duration;
        }

        /// <summary>Level 1: the weapon's base values.</summary>
        public static WeaponBoost None => new WeaponBoost(1f, 1f, 0, 0, 1f, 1f);
    }

    /// <summary>
    /// Weapon levels: level 1 is the base weapon and each later level applies one <see cref="WeaponLevelStep"/>. Pure, so
    /// tests cover it. Formula (GDD): weapon stat at level L = base × product of the level table entries up to L.
    /// <code>
    /// WeaponBoost boost = WeaponLevels.Evaluate(weapon.Levels, level);
    /// float damage = weapon.Damage * boost.Damage * stats.DamageMultiplier;
    /// </code>
    /// </summary>
    public static class WeaponLevels
    {
        /// <summary>The highest level of a weapon with <paramref name="steps"/>: one more than the steps.</summary>
        public static int MaxLevel(IReadOnlyList<WeaponLevelStep> steps) => 1 + (steps?.Count ?? 0);

        /// <summary>The boost at <paramref name="level"/> (clamped to 1..max).</summary>
        public static WeaponBoost Evaluate(IReadOnlyList<WeaponLevelStep> steps, int level)
        {
            float damage = 1f, cooldown = 1f, area = 1f, duration = 1f;
            int projectiles = 0, pierce = 0;
            int last = Mathf.Min(level, MaxLevel(steps)) - 1;
            for (int i = 0; i < last; i++)
            {
                WeaponLevelStep s = steps[i];
                damage *= 1f + s.DamagePercent / 100f;
                cooldown *= Mathf.Max(0.05f, 1f - s.CooldownPercent / 100f);
                area *= 1f + s.AreaPercent / 100f;
                duration *= 1f + s.DurationPercent / 100f;
                projectiles += s.Projectiles;
                pierce += s.Pierce;
            }
            return new WeaponBoost(damage, cooldown, projectiles, pierce, area, duration);
        }

        /// <summary>The card text for reaching <paramref name="level"/>: the step's own text, or one written from its numbers.</summary>
        public static string Describe(IReadOnlyList<WeaponLevelStep> steps, int level)
        {
            int index = level - 2;
            if (steps == null || index < 0 || index >= steps.Count) return "";
            WeaponLevelStep s = steps[index];
            if (!string.IsNullOrEmpty(s.Text)) return s.Text;
            var text = new StringBuilder();
            void Part(string part)
            {
                if (text.Length > 0) text.Append(", ");
                text.Append(part);
            }
            if (s.Projectiles != 0) Part($"+{s.Projectiles} {(s.Projectiles == 1 ? "projectile" : "projectiles")}");
            if (s.DamagePercent != 0f) Part($"+{s.DamagePercent:0}% damage");
            if (s.CooldownPercent != 0f) Part($"fires {s.CooldownPercent:0}% faster");
            if (s.Pierce != 0) Part($"pierces {s.Pierce} more");
            if (s.AreaPercent != 0f) Part($"+{s.AreaPercent:0}% area");
            if (s.DurationPercent != 0f) Part($"lasts {s.DurationPercent:0}% longer");
            return text.Length > 0 ? char.ToUpperInvariant(text[0]) + text.ToString(1, text.Length - 1) + "." : "";
        }
    }
}
