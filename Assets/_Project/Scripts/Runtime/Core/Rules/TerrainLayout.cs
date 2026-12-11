using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>The outline a terrain rule paints.</summary>
    public enum TerrainShape
    {
        /// <summary>A rounded, wobbly patch: pools, ash fields, ice sheets.</summary>
        Blob,
        /// <summary>A long winding wall: cliff ridges, with open ground between them for passes.</summary>
        Ridge,
    }

    /// <summary>One kind of patch a stage scatters over its arena, and how many, how big.</summary>
    [Serializable]
    public struct TerrainRule
    {
        public TerrainKind Kind;
        public TerrainShape Shape;
        [Min(0)] public int Count;
        [Tooltip("Blob radius, or ridge half-thickness, in world units.")]
        [Min(0.5f)] public float RadiusMin, RadiusMax;
        [Tooltip("Ridge length in world units (blobs ignore it).")]
        [Min(0f)] public float LengthMin, LengthMax;
        [Tooltip("Open ground kept round every patch's centre from any other patch's centre.")]
        [Min(0f)] public float Spacing;
    }

    /// <summary>
    /// Lays a stage's hazard patches over a <see cref="TerrainMap"/> from a seed: the same seed and rules always give the
    /// same ground. Blobs are circles with a wobbly edge; ridges are random walks of overlapping circles, so cliffs
    /// meander and leave passes between them. Keep-outs (the spawn point, hand-placed landmarks) stay plain ground, and a
    /// patch never overwrites another. Pure.
    /// <code>
    /// var map = new TerrainMap(150f, 1f);
    /// TerrainLayout.Generate(seed: 12, map, rules, keepOut);
    /// </code>
    /// </summary>
    public static class TerrainLayout
    {
        /// <summary>Tries per patch to find a centre that respects spacing and the keep-outs.</summary>
        private const int Attempts = 12;
        /// <summary>How far a blob's edge wobbles, as a share of its radius.</summary>
        private const float Wobble = 0.22f;
        /// <summary>World units between the circles a ridge is drawn with.</summary>
        private const float RidgeStep = 0.75f;
        /// <summary>Most a ridge turns per step, in radians.</summary>
        private const float RidgeTurn = 0.35f;

        public static void Generate(int seed, TerrainMap map, IReadOnlyList<TerrainRule> rules, IReadOnlyList<DecorKeepOut> keepOut)
        {
            var random = new System.Random(seed);
            var centres = new List<Vector2>();
            float edge = map.HalfSize - 2f;
            for (int r = 0; r < rules.Count; r++)
            {
                TerrainRule rule = rules[r];
                if (rule.Kind == TerrainKind.None) continue;
                for (int n = 0; n < rule.Count; n++)
                {
                    float radius = Mathf.Lerp(rule.RadiusMin, Mathf.Max(rule.RadiusMin, rule.RadiusMax), (float)random.NextDouble());
                    if (!TryCentre(random, edge, radius, rule.Spacing, centres, keepOut, out Vector2 centre)) continue;
                    centres.Add(centre);
                    if (rule.Shape == TerrainShape.Ridge) PaintRidge(map, random, rule, centre, radius, keepOut);
                    else PaintBlob(map, random, rule.Kind, centre, radius, keepOut);
                }
            }
        }

        private static bool TryCentre(System.Random random, float edge, float radius, float spacing, List<Vector2> centres,
            IReadOnlyList<DecorKeepOut> keepOut, out Vector2 centre)
        {
            for (int attempt = 0; attempt < Attempts; attempt++)
            {
                centre = new Vector2(Range(random, -edge, edge), Range(random, -edge, edge));
                if (Near(centre, radius, keepOut)) continue;
                bool crowded = false;
                for (int i = 0; i < centres.Count && !crowded; i++)
                    crowded = (centres[i] - centre).sqrMagnitude < spacing * spacing;
                if (!crowded) return true;
            }
            centre = default;
            return false;
        }

        private static void PaintBlob(TerrainMap map, System.Random random, TerrainKind kind, Vector2 centre, float radius,
            IReadOnlyList<DecorKeepOut> keepOut)
        {
            // Two sine waves round the rim: lumpy but never pinched.
            float p1 = Range(random, 0f, Mathf.PI * 2f), p2 = Range(random, 0f, Mathf.PI * 2f);
            float reach = radius * (1f + Wobble);
            map.CellOf(centre - new Vector2(reach, reach), out int x0, out int y0);
            map.CellOf(centre + new Vector2(reach, reach), out int x1, out int y1);
            for (int y = Mathf.Max(0, y0); y <= Mathf.Min(map.Side - 1, y1); y++)
            for (int x = Mathf.Max(0, x0); x <= Mathf.Min(map.Side - 1, x1); x++)
            {
                Vector2 at = map.CenterOf(x, y);
                Vector2 d = at - centre;
                float angle = Mathf.Atan2(d.y, d.x);
                float rim = radius * (1f + Wobble * 0.6f * Mathf.Sin(3f * angle + p1) + Wobble * 0.4f * Mathf.Sin(5f * angle + p2));
                if (d.sqrMagnitude <= rim * rim) Claim(map, x, y, at, kind, keepOut);
            }
        }

        private static void PaintRidge(TerrainMap map, System.Random random, TerrainRule rule, Vector2 start, float thickness,
            IReadOnlyList<DecorKeepOut> keepOut)
        {
            float length = Mathf.Lerp(rule.LengthMin, Mathf.Max(rule.LengthMin, rule.LengthMax), (float)random.NextDouble());
            float heading = Range(random, 0f, Mathf.PI * 2f);
            Vector2 at = start;
            for (float walked = 0f; walked <= length; walked += RidgeStep)
            {
                float t = length > 0f ? walked / length : 0f;
                float r = thickness * (0.6f + 0.4f * Mathf.Sin(t * Mathf.PI)); // thin ends, thick middle
                map.CellOf(at - new Vector2(r, r), out int x0, out int y0);
                map.CellOf(at + new Vector2(r, r), out int x1, out int y1);
                for (int y = Mathf.Max(0, y0); y <= Mathf.Min(map.Side - 1, y1); y++)
                for (int x = Mathf.Max(0, x0); x <= Mathf.Min(map.Side - 1, x1); x++)
                {
                    Vector2 c = map.CenterOf(x, y);
                    if ((c - at).sqrMagnitude <= r * r) Claim(map, x, y, c, rule.Kind, keepOut);
                }
                heading += Range(random, -RidgeTurn, RidgeTurn);
                at += new Vector2(Mathf.Cos(heading), Mathf.Sin(heading)) * RidgeStep;
            }
        }

        private static void Claim(TerrainMap map, int x, int y, Vector2 at, TerrainKind kind, IReadOnlyList<DecorKeepOut> keepOut)
        {
            if (map.KindOf(x, y) != TerrainKind.None || Near(at, 0f, keepOut)) return;
            map.Set(x, y, kind);
        }

        private static bool Near(Vector2 point, float pad, IReadOnlyList<DecorKeepOut> keepOut)
        {
            for (int i = 0; i < keepOut.Count; i++)
            {
                float reach = keepOut[i].Radius + pad;
                if ((keepOut[i].Center - point).sqrMagnitude < reach * reach) return true;
            }
            return false;
        }

        private static float Range(System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);
    }
}
