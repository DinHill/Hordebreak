using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>How a decor rule spreads its pieces over the arena.</summary>
    public enum DecorPattern
    {
        /// <summary>Evenly at random over the whole arena.</summary>
        Scatter,
        /// <summary>In loose clumps (groves, rock piles, flower beds).</summary>
        Clusters,
        /// <summary>In rough rows and columns with gaps: graveyard plots.</summary>
        Plots,
        /// <summary>In bands just inside and outside the arena edge: the forest wall.</summary>
        Border
    }

    /// <summary>One decor rule: what pattern, how many, how spread. The sprites it uses live with the caller.</summary>
    [Serializable]
    public struct DecorRule
    {
        public DecorPattern Pattern;
        /// <summary>Pieces (Scatter), clumps (Clusters) or plots (Plots). Unused by Border.</summary>
        public int Count;
        /// <summary>How many sprite variants to pick between.</summary>
        public int Variants;
        /// <summary>Clump radius (Clusters) or band depth (Border).</summary>
        public float Radius;
        /// <summary>Pieces per clump, or columns per plot, or rows of the border.</summary>
        public int MinPerGroup;
        public int MaxPerGroup;
        /// <summary>Grid spacing (Plots, Border).</summary>
        public float Spacing;
        /// <summary>Extra room kept round every keep-out zone for this rule.</summary>
        public float Clearance;
        public bool RandomFlip;
    }

    /// <summary>One placed piece: which rule and variant, where, and mirrored or not.</summary>
    public struct DecorPlacement
    {
        public int Rule;
        public int Variant;
        public Vector2 Position;
        public bool Flip;
    }

    /// <summary>A circle on the ground no decor may enter (the spawn clearing, a landmark).</summary>
    public readonly struct DecorKeepOut
    {
        public readonly Vector2 Center;
        public readonly float Radius;

        public DecorKeepOut(Vector2 center, float radius)
        {
            Center = center;
            Radius = radius;
        }
    }

    /// <summary>
    /// Lays out the arena's decor from rules and a seed: the same seed always gives the same map. Pure; called once
    /// when a run starts. Each rule draws from its own random stream, so editing one rule leaves the others in place.
    /// <code>
    /// var placed = new List&lt;DecorPlacement&gt;();
    /// DecorLayout.Generate(seed: 7, halfSize: 150f, rules, keepOut, placed);
    /// </code>
    /// </summary>
    public static class DecorLayout
    {
        private const int MaxTriesPerPiece = 8;

        public static void Generate(int seed, float halfSize, IReadOnlyList<DecorRule> rules,
            IReadOnlyList<DecorKeepOut> keepOut, List<DecorPlacement> results)
        {
            results.Clear();
            if (rules == null || halfSize <= 0f) return;
            for (int r = 0; r < rules.Count; r++)
            {
                var random = new System.Random(unchecked(seed * 486187739 + r * 7919));
                DecorRule rule = rules[r];
                if (rule.Variants <= 0) continue;
                switch (rule.Pattern)
                {
                    case DecorPattern.Scatter: Scatter(random, r, rule, halfSize, keepOut, results); break;
                    case DecorPattern.Clusters: Clusters(random, r, rule, halfSize, keepOut, results); break;
                    case DecorPattern.Plots: Plots(random, r, rule, halfSize, keepOut, results); break;
                    case DecorPattern.Border: Border(random, r, rule, halfSize, results); break;
                }
            }
        }

        /// <summary>True if <paramref name="point"/> is inside any keep-out zone grown by <paramref name="clearance"/>.</summary>
        public static bool IsBlocked(Vector2 point, IReadOnlyList<DecorKeepOut> keepOut, float clearance)
        {
            if (keepOut == null) return false;
            for (int i = 0; i < keepOut.Count; i++)
            {
                float reach = keepOut[i].Radius + clearance;
                if ((point - keepOut[i].Center).sqrMagnitude < reach * reach) return true;
            }
            return false;
        }

        private static void Scatter(System.Random random, int index, DecorRule rule, float half,
            IReadOnlyList<DecorKeepOut> keepOut, List<DecorPlacement> results)
        {
            for (int i = 0; i < rule.Count; i++)
            {
                for (int t = 0; t < MaxTriesPerPiece; t++)
                {
                    Vector2 p = new Vector2(Range(random, -half, half), Range(random, -half, half));
                    if (IsBlocked(p, keepOut, rule.Clearance)) continue;
                    Add(random, index, rule, p, results);
                    break;
                }
            }
        }

        private static void Clusters(System.Random random, int index, DecorRule rule, float half,
            IReadOnlyList<DecorKeepOut> keepOut, List<DecorPlacement> results)
        {
            for (int c = 0; c < rule.Count; c++)
            {
                Vector2 center = new Vector2(Range(random, -half, half), Range(random, -half, half));
                if (IsBlocked(center, keepOut, rule.Clearance + rule.Radius)) continue;
                int members = random.Next(Mathf.Max(1, rule.MinPerGroup), Mathf.Max(1, rule.MaxPerGroup) + 1);
                for (int m = 0; m < members; m++)
                {
                    float angle = Range(random, 0f, Mathf.PI * 2f);
                    float distance = Mathf.Sqrt((float)random.NextDouble()) * rule.Radius;
                    Vector2 p = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
                    if (Mathf.Abs(p.x) > half || Mathf.Abs(p.y) > half || IsBlocked(p, keepOut, rule.Clearance)) continue;
                    Add(random, index, rule, p, results);
                }
            }
        }

        private static void Plots(System.Random random, int index, DecorRule rule, float half,
            IReadOnlyList<DecorKeepOut> keepOut, List<DecorPlacement> results)
        {
            float spacing = Mathf.Max(0.5f, rule.Spacing);
            for (int c = 0; c < rule.Count; c++)
            {
                int columns = random.Next(Mathf.Max(1, rule.MinPerGroup), Mathf.Max(1, rule.MaxPerGroup) + 1);
                int rows = random.Next(2, 5);
                Vector2 size = new Vector2(columns * spacing, rows * spacing * 1.3f);
                Vector2 corner = new Vector2(Range(random, -half, half - size.x), Range(random, -half, half - size.y));
                if (IsBlocked(corner + size * 0.5f, keepOut, rule.Clearance + size.magnitude * 0.5f)) continue;
                for (int y = 0; y < rows; y++)
                {
                    for (int x = 0; x < columns; x++)
                    {
                        if (random.NextDouble() < 0.18) continue; // a missing grave
                        Vector2 jitter = new Vector2(Range(random, -0.15f, 0.15f), Range(random, -0.1f, 0.1f)) * spacing;
                        Add(random, index, rule, corner + new Vector2(x * spacing, y * spacing * 1.3f) + jitter, results);
                    }
                }
            }
        }

        private static void Border(System.Random random, int index, DecorRule rule, float half, List<DecorPlacement> results)
        {
            float spacing = Mathf.Max(0.5f, rule.Spacing);
            int bands = Mathf.Max(1, rule.MinPerGroup);
            float reach = half + rule.Radius;
            for (int band = 0; band < bands; band++)
            {
                float offset = half - rule.Radius * 0.25f + band * spacing * 0.8f;
                for (float t = -reach; t <= reach; t += spacing)
                {
                    for (int side = 0; side < 4; side++)
                    {
                        float along = t + Range(random, -0.3f, 0.3f) * spacing;
                        float across = offset + Range(random, -0.3f, 0.3f) * spacing;
                        Vector2 p = side switch
                        {
                            0 => new Vector2(along, across),
                            1 => new Vector2(along, -across),
                            2 => new Vector2(across, along),
                            _ => new Vector2(-across, along)
                        };
                        Add(random, index, rule, p, results);
                    }
                }
            }
        }

        private static void Add(System.Random random, int index, DecorRule rule, Vector2 position, List<DecorPlacement> results)
        {
            results.Add(new DecorPlacement
            {
                Rule = index,
                Variant = random.Next(0, rule.Variants),
                Position = position,
                Flip = rule.RandomFlip && random.NextDouble() < 0.5
            });
        }

        private static float Range(System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);

        /// <summary>
        /// The yaw (degrees about the vertical axis) a 3D piece at <paramref name="position"/> turns to: anywhere in a full
        /// turn when <paramref name="random"/>, else within <paramref name="jitterDegrees"/> of facing the camera (0).
        /// Hashed from the position, so the same map always turns the same way.
        /// <code>float yaw = DecorLayout.YawFor(piece.Position, random: true, jitterDegrees: 10f);</code>
        /// </summary>
        public static float YawFor(Vector2 position, bool random, float jitterDegrees)
        {
            unchecked
            {
                int hx = Mathf.RoundToInt(position.x * 64f);
                int hz = Mathf.RoundToInt(position.y * 64f);
                uint h = (uint)(hx * 73856093 ^ hz * 19349663);
                h ^= h >> 15;
                h *= 0x2C1B3C6Du;
                h ^= h >> 12;
                float t = (h & 0xFFFF) / 65535f;
                return random ? t * 360f : (t * 2f - 1f) * jitterDegrees;
            }
        }
    }
}
