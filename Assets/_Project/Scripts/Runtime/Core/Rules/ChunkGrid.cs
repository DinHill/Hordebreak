using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>
    /// Square chunks over a square of ground centred on the origin, for culling static scenery a chunk at a time instead
    /// of a piece at a time. Points outside the square fall into the nearest edge chunk. Pure.
    /// <code>
    /// var grid = new ChunkGrid(halfSize: 180f, chunkSize: 16f);
    /// int chunk = grid.IndexOf(new Vector2(3f, -40f));
    /// Bounds box = grid.BoundsOf(chunk, minY: 0f, maxY: 6f, margin: 3f);
    /// </code>
    /// </summary>
    public sealed class ChunkGrid
    {
        public float HalfSize { get; }
        public float ChunkSize { get; }
        /// <summary>Chunks along one side.</summary>
        public int Side { get; }
        public int Count => Side * Side;

        public ChunkGrid(float halfSize, float chunkSize)
        {
            if (halfSize <= 0f) throw new System.ArgumentOutOfRangeException(nameof(halfSize), "Half size must be positive.");
            if (chunkSize <= 0f) throw new System.ArgumentOutOfRangeException(nameof(chunkSize), "Chunk size must be positive.");
            HalfSize = halfSize;
            ChunkSize = chunkSize;
            Side = Mathf.Max(1, Mathf.CeilToInt(halfSize * 2f / chunkSize));
        }

        /// <summary>The chunk holding <paramref name="point"/> (ground x, z), clamped to the grid.</summary>
        public int IndexOf(Vector2 point)
        {
            int cx = Mathf.Clamp(Mathf.FloorToInt((point.x + HalfSize) / ChunkSize), 0, Side - 1);
            int cz = Mathf.Clamp(Mathf.FloorToInt((point.y + HalfSize) / ChunkSize), 0, Side - 1);
            return cz * Side + cx;
        }

        /// <summary>
        /// The box a chunk's contents fill: its square from <paramref name="minY"/> to <paramref name="maxY"/>, grown by
        /// <paramref name="margin"/> on every side (for pieces that overhang their chunk, or shadows cast into view).
        /// </summary>
        public Bounds BoundsOf(int index, float minY, float maxY, float margin)
        {
            int cx = index % Side;
            int cz = index / Side;
            float x = -HalfSize + (cx + 0.5f) * ChunkSize;
            float z = -HalfSize + (cz + 0.5f) * ChunkSize;
            var size = new Vector3(ChunkSize + margin * 2f, maxY - minY + margin * 2f, ChunkSize + margin * 2f);
            return new Bounds(new Vector3(x, (minY + maxY) * 0.5f, z), size);
        }
    }
}
