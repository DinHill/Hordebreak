using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>The weights the Editor autopilot steers by. Testing only: none of this reaches a player.</summary>
    [Serializable]
    public struct AutopilotSettings
    {
        /// <summary>Directions tried each frame, evenly round the circle (standing still is tried too).</summary>
        public int Directions;
        /// <summary>How far ahead each direction is judged, in units.</summary>
        public float Lookahead;
        /// <summary>Threats farther than this from the judged point are ignored.</summary>
        public float SenseRadius;
        /// <summary>Gap kept between the hero and a threat's edge, in units.</summary>
        public float Buffer;
        /// <summary>How much a crowd near the judged point counts against it.</summary>
        public float DangerWeight;
        /// <summary>How much each unit closer to the goal counts for it.</summary>
        public float GoalWeight;
        /// <summary>How much each unit past the anchor's radius counts against it.</summary>
        public float AnchorWeight;
        /// <summary>How much a point on bad ground (ash, cliff) counts against it.</summary>
        public float GroundWeight;
        /// <summary>How much a point inside a hazard circle (a warning mark, a shot, a boss) counts against it.</summary>
        public float HazardWeight;
        /// <summary>Gap kept outside a hazard circle, in units.</summary>
        public float HazardMargin;

        /// <summary>Weights that kite a ten-minute horde in the open.</summary>
        public static AutopilotSettings Default => new AutopilotSettings
        {
            Directions = 16,
            Lookahead = 2.5f,
            SenseRadius = 9f,
            Buffer = 0.6f,
            DangerWeight = 1f,
            GoalWeight = 0.35f,
            AnchorWeight = 2f,
            GroundWeight = 50f,
            HazardWeight = 40f,
            HazardMargin = 0.7f
        };
    }

    /// <summary>
    /// The Editor autopilot's steering (Tools > Hordebreak > Autopilot), kept pure so tests cover it: tries a ring of
    /// directions and stands-still, judges the point each one reaches by the crowd near it, the distance to a goal (a gem,
    /// food), the distance past an anchor (the map's middle, a keeper's ring), the ground there and the hazard circles
    /// (warning marks, shots, a boss: x, y and radius) it falls in, and takes the best.
    /// Example: <c>Vector2 move = AutopilotSteer.Choose(hero, threats, threats.Count, null, 0, gem, true, Vector2.zero, 20f, null, settings);</c>
    /// </summary>
    public static class AutopilotSteer
    {
        /// <summary>
        /// The move to make: a unit direction, or zero to stand still. <paramref name="groundCost"/> may be null; it gives
        /// 0 for good ground and 1 for ground to avoid.
        /// </summary>
        public static Vector2 Choose(Vector2 hero, IReadOnlyList<Vector2> threats, int threatCount, IReadOnlyList<Vector3> hazards,
            int hazardCount, Vector2 goal, bool hasGoal, Vector2 anchor, float anchorRadius, Func<Vector2, float> groundCost,
            in AutopilotSettings settings)
        {
            Vector2 best = Vector2.zero;
            float bestScore = Score(hero, hero, threats, threatCount, hazards, hazardCount, goal, hasGoal, anchor, anchorRadius,
                groundCost, settings);
            int n = Mathf.Max(4, settings.Directions);
            for (int i = 0; i < n; i++)
            {
                float angle = i * Mathf.PI * 2f / n;
                var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float score = Score(hero, hero + dir * settings.Lookahead, threats, threatCount, hazards, hazardCount, goal, hasGoal,
                    anchor, anchorRadius, groundCost, settings);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = dir;
                }
            }
            return best;
        }

        /// <summary>How good a point is to move toward: higher is better.</summary>
        public static float Score(Vector2 hero, Vector2 point, IReadOnlyList<Vector2> threats, int threatCount,
            IReadOnlyList<Vector3> hazards, int hazardCount, Vector2 goal, bool hasGoal, Vector2 anchor, float anchorRadius,
            Func<Vector2, float> groundCost, in AutopilotSettings settings)
        {
            float danger = 0f;
            float sense = settings.SenseRadius * settings.SenseRadius;
            for (int i = 0; i < threatCount; i++)
            {
                Vector2 away = point - threats[i];
                float d2 = away.sqrMagnitude;
                if (d2 > sense) continue;
                float gap = Mathf.Max(0.1f, Mathf.Sqrt(d2) - settings.Buffer);
                danger += 1f / (gap * gap);
            }

            float score = -danger * settings.DangerWeight;
            if (hasGoal) score -= Vector2.Distance(point, goal) * settings.GoalWeight;
            float past = Vector2.Distance(point, anchor) - anchorRadius;
            if (past > 0f) score -= past * settings.AnchorWeight;
            if (groundCost != null && point != hero) score -= groundCost(point) * settings.GroundWeight;
            for (int i = 0; i < hazardCount; i++)
            {
                Vector3 h = hazards[i];
                float reach = h.z + settings.HazardMargin;
                if ((point - new Vector2(h.x, h.y)).sqrMagnitude < reach * reach) score -= settings.HazardWeight;
            }
            return score;
        }
    }
}
