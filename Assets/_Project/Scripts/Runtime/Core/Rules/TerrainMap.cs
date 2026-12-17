using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>What a patch of a stage's ground does to whoever stands on it (GDD, "Stages": hazards).</summary>
    public enum TerrainKind
    {
        /// <summary>Plain ground.</summary>
        None = 0,
        /// <summary>Shallow water: everyone on it moves slower (Drowned Chapel).</summary>
        Water = 1,
        /// <summary>A cliff: nobody walks into it; the horde paths round it (Ossuary Hills).</summary>
        Cliff = 2,
        /// <summary>Burning ash: hurts the player and the horde standing on it (Ashen Abbey).</summary>
        Ash = 3,
        /// <summary>Ice: everyone on it slides, slow to start, turn and stop (Frostfell Barrows).</summary>
        Ice = 4,
    }

    /// <summary>
    /// A stage's ground as a grid of <see cref="TerrainKind"/> cells over the square arena centred on the origin.
    /// Answers what lies under a point, moves a body without letting it walk into a cliff (sliding along the wall
    /// instead), and tells whether a straight line between two points is clear of cliffs. Points outside the arena are
    /// plain ground. Pure: no scene, no allocation after construction.
    /// <code>
    /// var map = new TerrainMap(halfSize: 150f, cellSize: 1f);
    /// map.Paint(new Vector2(4f, 2f), radius: 3f, TerrainKind.Water);
    /// if (map.KindAt(player.Position) == TerrainKind.Water) speed *= 0.7f;
    /// position = map.Move(position, velocity * deltaTime, radius);
    /// </code>
    /// </summary>
    public sealed class TerrainMap
    {
        private readonly byte[] cells; // one byte per cell: TerrainKind

        /// <summary>Half the side of the covered square, in world units.</summary>
        public float HalfSize { get; }

        /// <summary>Side of one cell, in world units.</summary>
        public float CellSize { get; }

        /// <summary>Cells along one side.</summary>
        public int Side { get; }

        /// <summary>Cells that are not plain ground.</summary>
        public int HazardCells { get; private set; }

        /// <summary>Cells that block movement: only maps with cliffs need the horde to path round them.</summary>
        public int BlockedCells { get; private set; }

        public TerrainMap(float halfSize, float cellSize)
        {
            CellSize = Mathf.Max(0.1f, cellSize);
            Side = Mathf.Max(1, Mathf.CeilToInt(halfSize * 2f / CellSize));
            HalfSize = Side * CellSize * 0.5f;
            cells = new byte[Side * Side];
        }

        /// <summary>The cell column and row under <paramref name="point"/>; false outside the map.</summary>
        public bool CellOf(Vector2 point, out int x, out int y)
        {
            x = Mathf.FloorToInt((point.x + HalfSize) / CellSize);
            y = Mathf.FloorToInt((point.y + HalfSize) / CellSize);
            return x >= 0 && y >= 0 && x < Side && y < Side;
        }

        /// <summary>The centre of cell (<paramref name="x"/>, <paramref name="y"/>) on the ground plane.</summary>
        public Vector2 CenterOf(int x, int y) => new Vector2((x + 0.5f) * CellSize - HalfSize, (y + 0.5f) * CellSize - HalfSize);

        /// <summary>The kind of cell (<paramref name="x"/>, <paramref name="y"/>); plain ground outside the map.</summary>
        public TerrainKind KindOf(int x, int y) =>
            x >= 0 && y >= 0 && x < Side && y < Side ? (TerrainKind)cells[y * Side + x] : TerrainKind.None;

        /// <summary>
        /// The sides of cell (<paramref name="x"/>, <paramref name="y"/>) that border another kind of ground, one bit each
        /// (<see cref="SideSouth"/>, <see cref="SideWest"/>, <see cref="SideNorth"/>, <see cref="SideEast"/>): where a
        /// patch's edge rim is laid. Going round the bits, each side is a quarter turn on from the one before.
        /// </summary>
        public int OpenSides(int x, int y)
        {
            TerrainKind kind = KindOf(x, y);
            int sides = 0;
            if (KindOf(x, y - 1) != kind) sides |= SideSouth;
            if (KindOf(x - 1, y) != kind) sides |= SideWest;
            if (KindOf(x, y + 1) != kind) sides |= SideNorth;
            if (KindOf(x + 1, y) != kind) sides |= SideEast;
            return sides;
        }

        /// <summary>The -y side (bit 0 of <see cref="OpenSides"/>).</summary>
        public const int SideSouth = 1;
        /// <summary>The -x side (bit 1).</summary>
        public const int SideWest = 2;
        /// <summary>The +y side (bit 2).</summary>
        public const int SideNorth = 4;
        /// <summary>The +x side (bit 3).</summary>
        public const int SideEast = 8;

        /// <summary>What lies under <paramref name="point"/>.</summary>
        public TerrainKind KindAt(Vector2 point) => CellOf(point, out int x, out int y) ? (TerrainKind)cells[y * Side + x] : TerrainKind.None;

        /// <summary>True if the cell (<paramref name="x"/>, <paramref name="y"/>) is a cliff.</summary>
        public bool IsBlocked(int x, int y) => KindOf(x, y) == TerrainKind.Cliff;

        /// <summary>True if <paramref name="point"/> is inside a cliff.</summary>
        public bool IsBlocked(Vector2 point) => KindAt(point) == TerrainKind.Cliff;

        /// <summary>Sets one cell. Used by <see cref="TerrainLayout"/> and tests.</summary>
        public void Set(int x, int y, TerrainKind kind)
        {
            if (x < 0 || y < 0 || x >= Side || y >= Side) return;
            int i = y * Side + x;
            var old = (TerrainKind)cells[i];
            if (old == kind) return;
            if (old != TerrainKind.None) HazardCells--;
            if (old == TerrainKind.Cliff) BlockedCells--;
            if (kind != TerrainKind.None) HazardCells++;
            if (kind == TerrainKind.Cliff) BlockedCells++;
            cells[i] = (byte)kind;
        }

        /// <summary>Sets every cell whose centre lies within <paramref name="radius"/> of <paramref name="center"/>.</summary>
        public void Paint(Vector2 center, float radius, TerrainKind kind)
        {
            CellOf(center - new Vector2(radius, radius), out int x0, out int y0);
            CellOf(center + new Vector2(radius, radius), out int x1, out int y1);
            float rSq = radius * radius;
            for (int y = Mathf.Max(0, y0); y <= Mathf.Min(Side - 1, y1); y++)
            for (int x = Mathf.Max(0, x0); x <= Mathf.Min(Side - 1, x1); x++)
            {
                if ((CenterOf(x, y) - center).sqrMagnitude <= rSq) Set(x, y, kind);
            }
        }

        /// <summary>
        /// Where a round body of <paramref name="radius"/> at <paramref name="from"/> ends up after moving by
        /// <paramref name="delta"/>: the whole step if it stays clear of cliffs, else each axis on its own, so the body
        /// slides along a wall instead of sticking to it. A body already inside a cliff (pushed by the crowd, or put there)
        /// may move freely, so it can always get out.
        /// </summary>
        public Vector2 Move(Vector2 from, Vector2 delta, float radius)
        {
            Vector2 to = from + delta;
            if (BlockedCells == 0 || Overlaps(from, radius)) return to;
            if (!Overlaps(to, radius)) return to;
            Vector2 alongX = new Vector2(to.x, from.y);
            Vector2 alongY = new Vector2(from.x, to.y);
            bool xFree = !Overlaps(alongX, radius), yFree = !Overlaps(alongY, radius);
            if (xFree && (!yFree || Mathf.Abs(delta.x) >= Mathf.Abs(delta.y))) return alongX;
            return yFree ? alongY : from;
        }

        /// <summary>True if a body of <paramref name="radius"/> at <paramref name="point"/> touches a cliff (its centre and four edge points).</summary>
        public bool Overlaps(Vector2 point, float radius)
        {
            if (BlockedCells == 0) return false;
            return IsBlocked(point)
                   || IsBlocked(point + new Vector2(radius, 0f)) || IsBlocked(point - new Vector2(radius, 0f))
                   || IsBlocked(point + new Vector2(0f, radius)) || IsBlocked(point - new Vector2(0f, radius));
        }

        /// <summary>True if the straight line from <paramref name="a"/> to <paramref name="b"/> crosses no cliff cell.</summary>
        public bool LineClear(Vector2 a, Vector2 b)
        {
            if (BlockedCells == 0) return true;
            Vector2 d = b - a;
            float length = d.magnitude;
            int steps = Mathf.CeilToInt(length / (CellSize * 0.5f));
            for (int i = 0; i <= steps; i++)
            {
                if (IsBlocked(steps == 0 ? a : a + d * (i / (float)steps))) return false;
            }
            return true;
        }
    }
}
