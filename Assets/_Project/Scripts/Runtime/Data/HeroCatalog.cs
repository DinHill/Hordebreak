using System.Collections.Generic;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>Every playable hero, in the order the lobby shows them; the first is open from the start and the default.</summary>
    [CreateAssetMenu(menuName = "Hordebreak/Hero Catalog", fileName = "HeroCatalog")]
    public sealed class HeroCatalog : ScriptableObject
    {
        [SerializeField] private List<HeroDefinition> heroes = new List<HeroDefinition>();

        public IReadOnlyList<HeroDefinition> Heroes => heroes;

        /// <summary>The first hero (the default), or null.</summary>
        public HeroDefinition First => heroes.Count > 0 ? heroes[0] : null;

        /// <summary>The hero with <paramref name="id"/>, or null.</summary>
        public HeroDefinition Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (HeroDefinition hero in heroes)
                if (hero != null && hero.Id == id) return hero;
            return null;
        }
    }
}
