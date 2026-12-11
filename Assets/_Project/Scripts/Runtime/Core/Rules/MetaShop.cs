using System;

namespace Hordebreak.Core
{
    /// <summary>What a shop upgrade raises. Each level adds the upgrade's amount (percent stats take whole percents).</summary>
    public enum MetaStat
    {
        /// <summary>+amount% damage for every weapon.</summary>
        Might,
        /// <summary>-amount damage from every hit taken (never below 1).</summary>
        Armour,
        /// <summary>+amount max health.</summary>
        MaxHealth,
        /// <summary>+amount health regenerated per second.</summary>
        Recovery,
        /// <summary>+amount% move speed.</summary>
        Speed,
        /// <summary>+amount% pickup radius.</summary>
        Magnet,
        /// <summary>+amount% XP from gems.</summary>
        Growth,
        /// <summary>+amount% gold banked at the end of a run.</summary>
        Greed,
        /// <summary>+amount reroll charges each run.</summary>
        Reroll,
        /// <summary>+amount skip charges each run.</summary>
        Skip,
        /// <summary>+amount banish charges each run.</summary>
        Banish,
        /// <summary>+amount revives each run, at half health.</summary>
        SecondWind
    }

    /// <summary>One shop upgrade's level in the save file, and the gold spent on it (what a refund returns).</summary>
    [Serializable]
    public sealed class ShopLevel
    {
        /// <summary>The upgrade's id: its asset name.</summary>
        public string id = "";
        public int level;
        public int spent;
    }

    /// <summary>
    /// Everything the shop adds to a run, summed over the upgrades bought. Read at run start by the player (stats), the
    /// build (charges) and the save (gold).
    /// </summary>
    public sealed class MetaBonuses
    {
        public float DamagePercent { get; private set; }
        public float Armour { get; private set; }
        public float MaxHealth { get; private set; }
        public float Regeneration { get; private set; }
        public float SpeedPercent { get; private set; }
        public float MagnetPercent { get; private set; }
        public float XpPercent { get; private set; }
        public float GoldPercent { get; private set; }
        public int Rerolls { get; private set; }
        public int Skips { get; private set; }
        public int Banishes { get; private set; }
        public int Revives { get; private set; }

        /// <summary>Adds <paramref name="amount"/> to <paramref name="stat"/> (an upgrade's amount times its level).</summary>
        public void Add(MetaStat stat, float amount)
        {
            int whole = (int)Math.Round(amount, MidpointRounding.AwayFromZero);
            switch (stat)
            {
                case MetaStat.Might: DamagePercent += amount; break;
                case MetaStat.Armour: Armour += amount; break;
                case MetaStat.MaxHealth: MaxHealth += amount; break;
                case MetaStat.Recovery: Regeneration += amount; break;
                case MetaStat.Speed: SpeedPercent += amount; break;
                case MetaStat.Magnet: MagnetPercent += amount; break;
                case MetaStat.Growth: XpPercent += amount; break;
                case MetaStat.Greed: GoldPercent += amount; break;
                case MetaStat.Reroll: Rerolls += whole; break;
                case MetaStat.Skip: Skips += whole; break;
                case MetaStat.Banish: Banishes += whole; break;
                case MetaStat.SecondWind: Revives += whole; break;
            }
        }
    }

    /// <summary>
    /// The shop between runs and the gold a run earns. Pure, so tests cover it; the upgrades' data is
    /// <c>MetaUpgradeDefinition</c>'s and the save file is <c>SaveService</c>'s. Design: GDD, "Meta-progression".
    /// <code>
    /// int price = MetaShop.NextPrice(save, "Might", firstPrice: 100, levels: 5);   // 100, then 200, 300...
    /// if (MetaShop.TryBuy(save, "Might", 100, 5)) bonuses = ...;
    /// int refunded = MetaShop.RefundAll(save);
    /// </code>
    /// </summary>
    public static class MetaShop
    {
        /// <summary>Formula (GDD): the price of level L = first price × L.</summary>
        public static int PriceOf(int firstPrice, int level) => Math.Max(0, firstPrice) * Math.Max(1, level);

        /// <summary>Formula (GDD): full cost = first price × levels × (levels + 1) / 2.</summary>
        public static int FullCost(int firstPrice, int levels) => levels <= 0 ? 0 : Math.Max(0, firstPrice) * levels * (levels + 1) / 2;

        /// <summary>The price of the upgrade's next level, or -1 when it is at its top level.</summary>
        public static int NextPrice(SaveData save, string id, int firstPrice, int levels)
        {
            int level = save != null ? save.ShopLevelOf(id) : 0;
            return level >= levels ? -1 : PriceOf(firstPrice, level + 1);
        }

        /// <summary>Buys the upgrade's next level if there is one and the banked gold covers it. True when bought.</summary>
        public static bool TryBuy(SaveData save, string id, int firstPrice, int levels)
        {
            if (save == null || string.IsNullOrEmpty(id)) return false;
            int price = NextPrice(save, id, firstPrice, levels);
            if (price < 0 || save.gold < price) return false;
            ShopLevel record = save.FindShop(id);
            if (record == null)
            {
                record = new ShopLevel { id = id };
                save.shop.Add(record);
            }
            save.gold -= price;
            record.level++;
            record.spent += price;
            return true;
        }

        /// <summary>Returns every coin spent in the shop to the bank and clears all levels. Returns the gold refunded.</summary>
        public static int RefundAll(SaveData save)
        {
            if (save == null || save.shop == null) return 0;
            int refunded = 0;
            foreach (ShopLevel record in save.shop) refunded += Math.Max(0, record.spent);
            save.shop.Clear();
            save.gold += refunded;
            return refunded;
        }

        /// <summary>
        /// Formula (GDD): end-of-run gold = kills / killsPerGold + goldPerMinute × whole minutes survived + winGold on a
        /// win. Added to the gold picked up in the run.
        /// </summary>
        public static int EndOfRunGold(int kills, float seconds, bool won, int killsPerGold, int goldPerMinute, int winGold)
        {
            int fromKills = killsPerGold > 0 ? Math.Max(0, kills) / killsPerGold : 0;
            int minutes = (int)Math.Floor(Math.Max(0f, seconds) / 60f);
            return fromKills + Math.Max(0, goldPerMinute) * minutes + (won ? Math.Max(0, winGold) : 0);
        }

        /// <summary>Greed: <paramref name="gold"/> raised by <paramref name="percent"/>%, rounded to the nearest coin.</summary>
        public static int WithGreed(int gold, float percent) =>
            gold <= 0 ? 0 : (int)Math.Round(gold * (1.0 + Math.Max(0f, percent) / 100.0), MidpointRounding.AwayFromZero);
    }
}
