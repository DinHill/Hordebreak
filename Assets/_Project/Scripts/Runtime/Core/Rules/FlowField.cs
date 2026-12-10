using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>
    /// How the horde finds its way round cliffs to the player: a breadth-first flood of steps-to-target over a square
    /// window of <see cref="TerrainMap"/> cells centred on the target, rebuilt as the target moves. A body anywhere in
    /// the window asks for the way to go and gets the direction to its neighbouring cell nearest the target, cutting
    /// corners only where both sides are open. Outside the window, or walled off from the target, there is no answer
    /// and the caller walks straight. Allocates only in the constructor. Single-thread only.
    /// <code>
    /// var flow = new FlowField(windowCells: 96);
    /// flow.Rebuild(map, player.Position);                       // when the player changes cell
    /// if (!flow.TryDirection(map, enemy.Position, out Vector2 way)) way = (player.Position - enemy.Position).normalized;
    /// </code>
    /// </summary>
    public sealed class FlowField
    {
        /// <summary>Steps from a cell the flood never reached.</summary>
        public const ushort Unreached = ushort.MaxValue;

        private static readonly int[] StepX = { 1, -1, 0, 0, 1, 1, -1, -1 };
        private static readonly int[] StepY = { 0, 0, 1, -1, 1, -1, 1, -1 };

        private readonly ushort[] steps;
        private readonly int[] queue;
        private int originX, originY;
        private bool built;

        /// <summary>Cells along one side of the window.</summary>
        public int WindowCells { get; }

        /// <summary>The target's cell when the field was last built.</summary>
        public Vector2Int TargetCell { get; private set; }

        public FlowField(int windowCells)
        {
            WindowCells = Mathf.Max(3, windowCells);
            steps = new ushort[WindowCells * WindowCells];
            queue = new int[WindowCells * WindowCells];
        }

        /// <summary>Floods the window round <paramref name="target"/> with steps-to-target over every open cell.</summary>
        public void Rebuild(TerrainMap map, Vector2 target)
        {
            map.CellOf(target, out int tx, out int ty);
            TargetCell = new Vector2Int(tx, ty);
            originX = tx - WindowCells / 2;
            originY = ty - WindowCells / 2;
            for (int i = 0; i < steps.Length; i++) steps[i] = Unreached;

            int head = 0, tail = 0;
            int start = Local(tx, ty);
            steps[start] = 0;
            queue[tail++] = start;
            while (head < tail)
            {
                int cell = queue[head++];
                int lx = cell % WindowCells, ly = cell / WindowCells;
                ushort next = (ushort)(steps[cell] + 1);
                for (int k = 0; k < 4; k++) // four-way flood: diagonals come from picking the best of eight neighbours
                {
                    int nx = lx + StepX[k], ny = ly + StepY[k];
                    if (nx < 0 || ny < 0 || nx >= WindowCells || ny >= WindowCells) continue;
                    int n = ny * WindowCells + nx;
                    if (steps[n] != Unreached || map.IsBlocked(originX + nx, originY + ny)) continue;
                    steps[n] = next;
                    queue[tail++] = n;
                }
            }
            built = true;
        }

        /// <summary>Steps from the cell under <paramref name="point"/> to the target, or <see cref="Unreached"/>.</summary>
        public ushort StepsAt(TerrainMap map, Vector2 point)
        {
            if (!built) return Unreached;
            map.CellOf(point, out int x, out int y);
            int lx = x - originX, ly = y - originY;
            return InWindow(lx, ly) ? steps[ly * WindowCells + lx] : Unreached;
        }

        /// <summary>
        /// The unit direction from <paramref name="point"/> toward the neighbouring cell nearest the target. False outside
        /// the window, on an unreached cell, or on the target's own cell (go straight there).
        /// </summary>
        public bool TryDirection(TerrainMap map, Vector2 point, out Vector2 direction)
        {
            direction = Vector2.zero;
            if (!built) return false;
            map.CellOf(point, out int x, out int y);
            int lx = x - originX, ly = y - originY;
            if (!InWindow(lx, ly)) return false;
            ushort here = steps[ly * WindowCells + lx];
            if (here == 0 || here == Unreached) return false;

            int best = -1;
            ushort bestSteps = here;
            for (int k = 0; k < 8; k++)
            {
                int nx = lx + StepX[k], ny = ly + StepY[k];
                if (!InWindow(nx, ny)) continue;
                ushort s = steps[ny * WindowCells + nx];
                if (s >= bestSteps) continue;
                // A diagonal only where both cells beside it are open: no squeezing past a cliff's corner.
                if (k >= 4 && (Blocked(lx + StepX[k], ly) || Blocked(lx, ly + StepY[k]))) continue;
                best = k;
                bestSteps = s;
            }
            if (best < 0) return false;
            Vector2 toward = map.CenterOf(originX + lx + StepX[best], originY + ly + StepY[best]) - point;
            if (toward.sqrMagnitude < 1e-8f) return false;
            direction = toward.normalized;
            return true;
        }

        private bool Blocked(int lx, int ly) => !InWindow(lx, ly) || steps[ly * WindowCells + lx] == Unreached;

        private bool InWindow(int lx, int ly) => lx >= 0 && ly >= 0 && lx < WindowCells && ly < WindowCells;

        private int Local(int x, int y) => (y - originY) * WindowCells + (x - originX);
    }
}
