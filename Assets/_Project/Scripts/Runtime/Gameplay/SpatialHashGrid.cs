using System.Collections.Generic;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// A uniform grid on the ground plane for "what is near this point?" queries.
    /// Rebuilt every frame (Clear + Insert), which is cheap and avoids tracking moves.
    /// A query only looks at the cells the circle overlaps, so the cost depends on local
    /// density, not on the total count. That is what keeps hundreds of enemies cheap.
    /// </summary>
    public sealed class SpatialHashGrid<T> where T : class
    {
        private readonly struct Entry
        {
            public readonly T Item;
            public readonly Vector2 Position;

            public Entry(T item, Vector2 position)
            {
                Item = item;
                Position = position;
            }
        }

        // long.GetHashCode is (low ^ high), which for packed (x, y) is just x ^ y: cells (0,0), (1,1)
        // and (-1,-1) would all collide. This comparer mixes the halves so nearby cells spread out.
        private sealed class CellKeyComparer : IEqualityComparer<long>
        {
            public static readonly CellKeyComparer Instance = new CellKeyComparer();

            public bool Equals(long a, long b) => a == b;

            public int GetHashCode(long key)
            {
                unchecked
                {
                    return (int)key * 73856093 ^ (int)(key >> 32) * 19349663;
                }
            }
        }

        private readonly float inverseCellSize;
        private readonly Dictionary<long, List<Entry>> cells = new Dictionary<long, List<Entry>>(CellKeyComparer.Instance);
        private readonly Stack<List<Entry>> spareLists = new Stack<List<Entry>>();

        public float CellSize { get; }
        public int Count { get; private set; }

        public SpatialHashGrid(float cellSize)
        {
            if (cellSize <= 0f) throw new System.ArgumentOutOfRangeException(nameof(cellSize), "Cell size must be positive.");
            CellSize = cellSize;
            inverseCellSize = 1f / cellSize;
        }

        /// <summary>Empties the grid, keeping its lists for reuse so rebuilding allocates nothing.</summary>
        public void Clear()
        {
            foreach (List<Entry> list in cells.Values)
            {
                list.Clear();
                spareLists.Push(list);
            }
            cells.Clear();
            Count = 0;
        }

        public void Insert(T item, Vector2 position)
        {
            long key = Key(Cell(position.x), Cell(position.y));
            if (!cells.TryGetValue(key, out List<Entry> list))
            {
                list = spareLists.Count > 0 ? spareLists.Pop() : new List<Entry>(8);
                cells.Add(key, list);
            }
            list.Add(new Entry(item, position));
            Count++;
        }

        /// <summary>Clears <paramref name="results"/>, then adds every item inserted within <paramref name="radius"/> of <paramref name="center"/>.</summary>
        public void Query(Vector2 center, float radius, List<T> results)
        {
            results.Clear();
            if (radius < 0f || Count == 0) return;

            int minX = Cell(center.x - radius);
            int maxX = Cell(center.x + radius);
            int minY = Cell(center.y - radius);
            int maxY = Cell(center.y + radius);
            float radiusSq = radius * radius;

            for (int x = minX; x <= maxX; x++)
            {
                for (int y = minY; y <= maxY; y++)
                {
                    if (!cells.TryGetValue(Key(x, y), out List<Entry> list)) continue;
                    for (int i = 0; i < list.Count; i++)
                    {
                        if ((list[i].Position - center).sqrMagnitude <= radiusSq) results.Add(list[i].Item);
                    }
                }
            }
        }

        private int Cell(float value) => Mathf.FloorToInt(value * inverseCellSize);

        private static long Key(int x, int y) => ((long)x << 32) | (uint)y;
    }
}
