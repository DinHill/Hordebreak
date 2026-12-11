using System.Collections.Generic;
using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>
    /// Which lobby gate the hero is standing at: the nearest gate whose doorstep is within reach, or none.
    /// Pure, so EditMode tests cover it. Design: GDD, "Lobby".
    /// <code>
    /// int gate = GatePicker.Nearest(player.Position, doorsteps, 1.6f); // -1 when at no gate
    /// </code>
    /// </summary>
    public static class GatePicker
    {
        /// <summary>
        /// The index of the doorstep nearest <paramref name="position"/> within <paramref name="reach"/> units, or -1.
        /// On a tie the earlier gate wins.
        /// </summary>
        public static int Nearest(Vector2 position, IReadOnlyList<Vector2> doorsteps, float reach)
        {
            if (doorsteps == null || reach <= 0f) return -1;
            int best = -1;
            float bestSq = reach * reach;
            for (int i = 0; i < doorsteps.Count; i++)
            {
                float sq = (doorsteps[i] - position).sqrMagnitude;
                if (sq <= bestSq && (best < 0 || sq < bestSq))
                {
                    best = i;
                    bestSq = sq;
                }
            }
            return best;
        }
    }
}
