using System;
using System.Collections.Generic;

namespace Hordebreak.Core
{
    /// <summary>Weighted random picks without repeats: the level-up offer roll.</summary>
    public static class WeightedPicker
    {
        [ThreadStatic] private static List<int> pool;

        /// <summary>
        /// Clears <paramref name="results"/>, then adds up to <paramref name="count"/> distinct candidates,
        /// each pick weighted by <paramref name="weight"/>. Candidates with a weight of 0 or less are never picked.
        /// </summary>
        public static void PickDistinct<T>(IReadOnlyList<T> candidates, Func<T, float> weight, int count,
            Random random, List<T> results)
        {
            if (candidates == null) throw new ArgumentNullException(nameof(candidates));
            if (weight == null) throw new ArgumentNullException(nameof(weight));
            if (random == null) throw new ArgumentNullException(nameof(random));
            if (results == null) throw new ArgumentNullException(nameof(results));

            results.Clear();
            if (pool == null) pool = new List<int>(32);
            pool.Clear();
            float total = 0f;
            for (int i = 0; i < candidates.Count; i++)
            {
                float w = weight(candidates[i]);
                if (w <= 0f) continue;
                pool.Add(i);
                total += w;
            }

            while (results.Count < count && pool.Count > 0)
            {
                double roll = random.NextDouble() * total;
                int chosen = pool.Count - 1; // Guards against float rounding at the top of the range.
                for (int p = 0; p < pool.Count; p++)
                {
                    roll -= weight(candidates[pool[p]]);
                    if (roll < 0) { chosen = p; break; }
                }

                int index = pool[chosen];
                results.Add(candidates[index]);
                total -= weight(candidates[index]);
                pool.RemoveAt(chosen);
            }
        }
    }
}
