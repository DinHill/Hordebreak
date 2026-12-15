using System.Collections.Generic;
using Hordebreak.Data;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// Every enemy type a run can put on the field: its waves' enemies, what they split into, what its bosses summon, and its
    /// breakable lantern.
    /// Services make their batches and pools for all of them at start, so nothing allocates mid-run. Allocates: call it
    /// once, in Initialize.
    /// <code>foreach (EnemyDefinition e in RunEnemies.All(session.Config)) EnsureBatch(e);</code>
    /// </summary>
    public static class RunEnemies
    {
        public static List<EnemyDefinition> All(RunConfig run)
        {
            var found = new List<EnemyDefinition>();
            if (run == null || run.Waves == null) return found;
            foreach (SpawnWave wave in run.Waves.Waves) Add(wave?.Enemy, found);
            Add(run.LanternEnemy, found);
            return found;
        }

        private static void Add(EnemyDefinition enemy, List<EnemyDefinition> found)
        {
            if (enemy == null || found.Contains(enemy)) return;
            found.Add(enemy);
            Add(enemy.SplitInto, found);
            foreach (BossAttack attack in enemy.Attacks) Add(attack?.Summon, found);
        }

        /// <summary>Every weapon a run can own: its starting weapon, its weapon cards, and what they evolve into.</summary>
        public static List<WeaponDefinition> Weapons(RunConfig run)
        {
            var found = new List<WeaponDefinition>();
            if (run == null) return found;
            AddWeapon(run.StartingWeapon, found);
            foreach (UpgradeDefinition upgrade in run.Upgrades) AddWeapon(upgrade?.Weapon, found);
            return found;
        }

        private static void AddWeapon(WeaponDefinition weapon, List<WeaponDefinition> found)
        {
            if (weapon == null || found.Contains(weapon)) return;
            found.Add(weapon);
            AddWeapon(weapon.Evolution, found);
        }
    }
}
