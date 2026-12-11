using System.Collections.Generic;
using Hordebreak.Core;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>
    /// The shop between runs and the gold a run earns at its end. Balance sheet: Meta_Upgrades and Run_Globals tabs.
    /// Design: GDD, "Meta-progression".
    /// </summary>
    [CreateAssetMenu(menuName = "Hordebreak/Meta Shop Config", fileName = "MetaShopConfig")]
    public sealed class MetaShopConfig : ScriptableObject
    {
        [Tooltip("The shop's cards, in the order they show.")]
        [SerializeField] private List<MetaUpgradeDefinition> upgrades = new List<MetaUpgradeDefinition>();

        [Header("End-of-run gold")]
        [Tooltip("One gold per this many kills.")]
        [SerializeField, Min(1)] private int killsPerGold = 20;
        [Tooltip("Gold per whole minute survived.")]
        [SerializeField, Min(0)] private int goldPerMinute = 5;
        [Tooltip("Gold for a win.")]
        [SerializeField, Min(0)] private int winGold = 50;

        public IReadOnlyList<MetaUpgradeDefinition> Upgrades => upgrades;
        public int KillsPerGold => killsPerGold;
        public int GoldPerMinute => goldPerMinute;
        public int WinGold => winGold;

        /// <summary>What every upgrade bought in <paramref name="save"/> adds to a run.</summary>
        public MetaBonuses BonusesFor(SaveData save)
        {
            var bonuses = new MetaBonuses();
            if (save == null) return bonuses;
            foreach (MetaUpgradeDefinition upgrade in upgrades)
            {
                if (upgrade == null) continue;
                int level = Mathf.Min(save.ShopLevelOf(upgrade.Id), upgrade.Levels);
                if (level > 0) bonuses.Add(upgrade.Stat, upgrade.AmountPerLevel * level);
            }
            return bonuses;
        }

        /// <summary>The gold a finished run earns on top of what it picked up (before Greed).</summary>
        public int EndOfRunGold(int kills, float seconds, bool won) =>
            MetaShop.EndOfRunGold(kills, seconds, won, killsPerGold, goldPerMinute, winGold);
    }
}
