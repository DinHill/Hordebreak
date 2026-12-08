using System.Collections.Generic;
using UnityEngine.Pool;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// Fills an <see cref="ObjectPool{T}"/> ahead of time. The pool's defaultCapacity only reserves
    /// room and creates nothing, so without this every new peak in a run Instantiates mid-frame.
    /// Called from the services' Initialize, while the title screen has the game frozen.
    /// </summary>
    public static class PoolPrewarm
    {
        private static readonly List<object> Taken = new List<object>(512);

        /// <summary>Creates objects until the pool holds at least <paramref name="count"/> inactive ones.</summary>
        public static void Fill<T>(ObjectPool<T> pool, int count) where T : class
        {
            if (pool == null) return;
            int missing = count - pool.CountInactive;
            if (missing <= 0) return;

            Taken.Clear();
            for (int i = 0; i < missing; i++) Taken.Add(pool.Get());
            foreach (object item in Taken) pool.Release((T)item);
            Taken.Clear();
        }
    }
}
