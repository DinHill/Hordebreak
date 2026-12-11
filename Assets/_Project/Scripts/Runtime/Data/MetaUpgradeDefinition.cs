using Hordebreak.Core;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>
    /// One upgrade in the shop between runs: what it raises, by how much per level, how many levels and the first
    /// level's price (each level costs the first price × its number). Its id in the save file is the asset name.
    /// Balance sheet: Meta_Upgrades tab. Design: GDD, "Meta-progression".
    /// </summary>
    [CreateAssetMenu(menuName = "Hordebreak/Meta Upgrade", fileName = "MetaUpgrade")]
    public sealed class MetaUpgradeDefinition : ScriptableObject
    {
        [SerializeField] private string title = "Upgrade";
        [Tooltip("The card's effect line, per level (\"+5% damage\").")]
        [SerializeField] private string effect = "";
        [SerializeField] private MetaStat stat = MetaStat.Might;
        [Tooltip("Added per level. Percent stats take whole percents (5 = +5%).")]
        [SerializeField] private float amountPerLevel = 5f;
        [SerializeField, Min(1)] private int levels = 5;
        [Tooltip("Gold for level 1; level L costs this × L.")]
        [SerializeField, Min(0)] private int firstPrice = 100;
        [Tooltip("The card's icon (16 x 16 pixel art).")]
        [SerializeField] private Texture2D icon;

        /// <summary>The id the save file keeps its level under.</summary>
        public string Id => name;
        public string Title => title;
        public string Effect => effect;
        public MetaStat Stat => stat;
        public float AmountPerLevel => amountPerLevel;
        public int Levels => levels;
        public int FirstPrice => firstPrice;
        public Texture2D Icon => icon;
    }
}
