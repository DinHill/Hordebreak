using System;

namespace Hordebreak.Core
{
    /// <summary>The three ways to steer a level-up's cards (GDD, "Reroll, skip and banish").</summary>
    public enum ChargeKind
    {
        /// <summary>Draws three new cards.</summary>
        Reroll = 0,
        /// <summary>Takes no card, for a little gold.</summary>
        Skip = 1,
        /// <summary>Removes one card from the rest of the run and redraws it.</summary>
        Banish = 2
    }

    /// <summary>
    /// The reroll, skip and banish charges a run has left. Start from the shop (and later a hero); a boss chest adds a
    /// reroll. Pure, so tests cover it.
    /// <code>
    /// var charges = new RunCharges(rerolls: 1, skips: 0, banishes: 2);
    /// if (charges.TryUse(ChargeKind.Reroll)) RedrawCards();
    /// </code>
    /// </summary>
    public sealed class RunCharges
    {
        private readonly int[] counts = new int[3];

        public RunCharges(int rerolls = 0, int skips = 0, int banishes = 0)
        {
            counts[(int)ChargeKind.Reroll] = Math.Max(0, rerolls);
            counts[(int)ChargeKind.Skip] = Math.Max(0, skips);
            counts[(int)ChargeKind.Banish] = Math.Max(0, banishes);
        }

        /// <summary>Charges of <paramref name="kind"/> left.</summary>
        public int Count(ChargeKind kind) => counts[(int)kind];

        /// <summary>Raised with the kind whenever a count changes.</summary>
        public event Action<ChargeKind> OnChanged;

        /// <summary>Adds <paramref name="amount"/> charges (negative amounts are ignored).</summary>
        public void Add(ChargeKind kind, int amount)
        {
            if (amount <= 0) return;
            counts[(int)kind] += amount;
            OnChanged?.Invoke(kind);
        }

        /// <summary>Spends one charge. False when none is left.</summary>
        public bool TryUse(ChargeKind kind)
        {
            if (counts[(int)kind] <= 0) return false;
            counts[(int)kind]--;
            OnChanged?.Invoke(kind);
            return true;
        }
    }
}
