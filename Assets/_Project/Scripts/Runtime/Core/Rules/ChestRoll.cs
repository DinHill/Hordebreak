using System;
using System.Collections.Generic;

namespace Hordebreak.Core
{
    /// <summary>Who dropped a chest: it sets how much it holds.</summary>
    public enum ChestKind
    {
        Elite = 0,
        Boss = 1
    }

    /// <summary>
    /// What a chest holds, decided when it opens. Each item is one level of an owned weapon or one stack of an owned
    /// passive, picked by the same weights as level-up cards; a boss chest gives every ready evolution first; an item with
    /// nothing left to upgrade becomes gold and a heal (an empty item). The items are applied to the build as they are
    /// rolled, so one weapon can take two levels from one chest. Pure, so tests cover it.
    /// Design: GDD, "Chests and rewards".
    /// <code>
    /// int count = ChestRoll.ItemCount(ChestKind.Elite, random.NextDouble(), 0.2f, 0.3f);
    /// ChestRoll.Roll(build, ChestKind.Elite, count, random, scratch, items);
    /// </code>
    /// </summary>
    public static class ChestRoll
    {
        /// <summary>
        /// Items in a chest for a roll in [0, 1): an elite chest holds 3 with <paramref name="eliteThreeChance"/>, else 1; a
        /// boss chest 5 with <paramref name="bossFiveChance"/>, else 3.
        /// </summary>
        public static int ItemCount(ChestKind kind, double roll, float eliteThreeChance, float bossFiveChance) =>
            kind == ChestKind.Boss ? (roll < bossFiveChance ? 5 : 3) : (roll < eliteThreeChance ? 3 : 1);

        /// <summary>Gold in a chest for a roll in [0, 1): an elite chest between its min and max, a boss chest its fixed amount.</summary>
        public static int Gold(ChestKind kind, double roll, int eliteMin, int eliteMax, int boss)
        {
            if (kind == ChestKind.Boss) return Math.Max(0, boss);
            int lo = Math.Min(eliteMin, eliteMax), hi = Math.Max(eliteMin, eliteMax);
            return Math.Min(hi, lo + (int)Math.Floor(Math.Max(0.0, roll) * (hi - lo + 1)));
        }

        /// <summary>
        /// Clears <paramref name="items"/> and fills it with <paramref name="count"/> items, each already applied to
        /// <paramref name="build"/>. An item whose <see cref="UpgradeOffer.Kind"/> is <see cref="OfferKind.Fallback"/> with
        /// no upgrade is an empty item: the caller pays it out as gold and a heal. <paramref name="scratch"/> is working space.
        /// </summary>
        public static void Roll(RunBuild build, ChestKind kind, int count, Random random, List<UpgradeOffer> scratch, List<UpgradeOffer> items)
        {
            if (build == null) throw new ArgumentNullException(nameof(build));
            if (random == null) throw new ArgumentNullException(nameof(random));
            items.Clear();

            if (kind == ChestKind.Boss)
            {
                // Formula (GDD): an eligible evolution always takes the first item(s) of a boss chest.
                build.ReadyEvolutions(scratch);
                for (int i = 0; i < scratch.Count && items.Count < count; i++)
                {
                    if (build.Apply(scratch[i])) items.Add(scratch[i]);
                }
            }

            while (items.Count < count)
            {
                build.Upgradables(scratch);
                UpgradeOffer? pick = PickWeighted(scratch, random);
                if (pick == null)
                {
                    items.Add(new UpgradeOffer(OfferKind.Fallback, null, null, 0, 0, 0f));
                    continue;
                }
                build.Apply(pick.Value);
                items.Add(pick.Value);
            }
        }

        /// <summary>One offer by weight, or null when none has weight (keepers use it too).</summary>
        internal static UpgradeOffer? PickWeighted(List<UpgradeOffer> offers, Random random)
        {
            float total = 0f;
            for (int i = 0; i < offers.Count; i++) total += Math.Max(0f, offers[i].Weight);
            if (offers.Count == 0 || total <= 0f) return null;
            double roll = random.NextDouble() * total;
            for (int i = 0; i < offers.Count; i++)
            {
                roll -= Math.Max(0f, offers[i].Weight);
                if (roll < 0) return offers[i];
            }
            return offers[offers.Count - 1];
        }
    }
}
