using System.Collections.Generic;
using System.Reflection;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Tests.EditMode
{
    /// <summary>
    /// Makes weapon and upgrade assets in memory for the build, chest and level tests, setting their private serialized
    /// fields by name. Destroy what it made in TearDown with <see cref="DestroyAll"/>.
    /// </summary>
    public sealed class BuildFixtures
    {
        private readonly List<Object> made = new List<Object>();

        public WeaponDefinition Weapon(string name, List<WeaponLevelStep> levels = null, bool isEvolution = false)
        {
            var w = ScriptableObject.CreateInstance<WeaponDefinition>();
            w.name = name;
            Set(w, "displayName", name);
            if (levels != null) Set(w, "levels", levels);
            Set(w, "isEvolution", isEvolution);
            made.Add(w);
            return w;
        }

        public UpgradeDefinition Card(WeaponDefinition weapon, float weight = 1f)
        {
            UpgradeDefinition u = Upgrade("Card " + weapon.name, UpgradeKind.NewWeapon, 1, weight);
            Set(u, "weapon", weapon);
            return u;
        }

        public UpgradeDefinition Upgrade(string name, UpgradeKind kind, int maxStacks = 5, float weight = 1f)
        {
            var u = ScriptableObject.CreateInstance<UpgradeDefinition>();
            u.name = name;
            Set(u, "title", name);
            Set(u, "kind", kind);
            Set(u, "maxStacks", maxStacks);
            Set(u, "weight", weight);
            made.Add(u);
            return u;
        }

        /// <summary>Makes <paramref name="evolution"/> what <paramref name="weapon"/> becomes with <paramref name="partner"/>.</summary>
        public void Pair(WeaponDefinition weapon, WeaponDefinition evolution, UpgradeDefinition partner)
        {
            Set(weapon, "evolution", evolution);
            Set(weapon, "partner", partner);
        }

        public void DestroyAll()
        {
            foreach (Object o in made) Object.DestroyImmediate(o);
            made.Clear();
        }

        private static void Set(object target, string field, object value)
        {
            FieldInfo f = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (f == null) throw new MissingFieldException(target.GetType().Name, field);
            f.SetValue(target, value);
        }

        private sealed class MissingFieldException : System.Exception
        {
            public MissingFieldException(string type, string field) : base($"{type} has no field '{field}'.") { }
        }
    }
}
