using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>
    /// A box of coloured voxels in Unity's axes: x right, y up, z forward (away from the camera). A voxel is solid when its
    /// colour's alpha is above zero, and glows (a lantern, an ember, a spell) when its alpha is below 255: see
    /// <see cref="GlowAlpha"/>. Made from a sprite-stacking slice strip by the editor importer; pure data.
    /// <code>
    /// var grid = new VoxelGrid(2, 1, 1);
    /// grid.Set(0, 0, 0, new Color32(200, 200, 200, 255));
    /// </code>
    /// </summary>
    public sealed class VoxelGrid
    {
        private readonly Color32[] cells;

        public int Width { get; }
        public int Height { get; }
        public int Depth { get; }

        public VoxelGrid(int width, int height, int depth)
        {
            if (width <= 0 || height <= 0 || depth <= 0) throw new ArgumentOutOfRangeException(nameof(width), "Every side must be positive.");
            Width = width;
            Height = height;
            Depth = depth;
            cells = new Color32[width * height * depth];
        }

        /// <summary>The alpha tools/voxelart/build.py writes for a glowing voxel. Any alpha from 1 to 254 glows.</summary>
        public const byte GlowAlpha = 128;

        /// <summary>True for a solid voxel that glows: lit by itself, not the moon.</summary>
        public static bool IsGlow(Color32 colour) => colour.a > 0 && colour.a < 255;

        public Color32 Get(int x, int y, int z) => cells[Index(x, y, z)];

        public void Set(int x, int y, int z, Color32 colour) => cells[Index(x, y, z)] = colour;

        /// <summary>True for a solid voxel; anything outside the box is empty.</summary>
        public bool IsSolid(int x, int y, int z) =>
            x >= 0 && y >= 0 && z >= 0 && x < Width && y < Height && z < Depth && cells[Index(x, y, z)].a > 0;

        public int SolidCount
        {
            get
            {
                int n = 0;
                foreach (Color32 c in cells) if (c.a > 0) n++;
                return n;
            }
        }

        private int Index(int x, int y, int z) => (y * Depth + z) * Width + x;
    }

    /// <summary>
    /// The geometry <see cref="VoxelMesher"/> builds: plain lists, ready for a Mesh. Colour alpha carries ambient occlusion;
    /// the first UV's x is 1 on glowing faces and 0 elsewhere.
    /// </summary>
    public sealed class VoxelMeshData
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<Vector3> Normals = new List<Vector3>();
        public readonly List<Color32> Colors = new List<Color32>();
        public readonly List<Vector2> Uvs = new List<Vector2>();
        public readonly List<int> Triangles = new List<int>();

        public int QuadCount => Vertices.Count / 4;
    }

    /// <summary>
    /// Turns a <see cref="VoxelGrid"/> into a small mesh: only faces between a solid voxel and air, merged into the largest
    /// rectangles that share a colour and corner shading (greedy meshing), with per-corner ambient occlusion in the
    /// vertex colour's alpha. Glowing voxels (<see cref="VoxelGrid.IsGlow"/>) get no occlusion, a glow flag in UV x and
    /// their flicker weight in UV y (<see cref="FlickerWeight"/>), and never merge with plain ones. The model stands on y = 0, centred on x and z. Pure, so EditMode tests cover it.
    /// <code>
    /// VoxelMeshData data = VoxelMesher.Build(grid, voxelSize: 1f / 12f);
    /// mesh.SetVertices(data.Vertices); mesh.SetNormals(data.Normals); mesh.SetColors(data.Colors); mesh.SetUVs(0, data.Uvs);
    /// mesh.SetTriangles(data.Triangles, 0);
    /// </code>
    /// </summary>
    public static class VoxelMesher
    {
        /// <summary>Corner brightness by how many of its three neighbours are solid (index 3 = none, 0 = boxed in).</summary>
        private static readonly byte[] OcclusionLevels = { 140, 180, 220, 255 };

        /// <summary>The face key's glow flag: a glowing face never merges with a plain one of the same colour.</summary>
        private const long GlowBit = 1L << 41;

        /// <summary>Where a glowing face's alpha sits in the face key: faces that flicker by different amounts never merge.</summary>
        private const int GlowAlphaShift = 42;

        /// <summary>
        /// How far a glowing voxel flickers (the shader's uv0.y), from its alpha: 1 gives 0, 254 gives 1. A flame's base is
        /// written near 1 and its tip near 254 (tools/voxelart/build.py), so the tip licks and the base stays put.
        /// </summary>
        public static float FlickerWeight(byte alpha) => alpha <= 1 ? 0f : Mathf.Clamp01((alpha - 1) / 253f);

        public static VoxelMeshData Build(VoxelGrid grid, float voxelSize)
        {
            if (grid == null) throw new ArgumentNullException(nameof(grid));
            if (voxelSize <= 0f) throw new ArgumentOutOfRangeException(nameof(voxelSize), "Voxel size must be positive.");

            var data = new VoxelMeshData();
            int[] dims = { grid.Width, grid.Height, grid.Depth };
            var origin = new Vector3(grid.Width * 0.5f, 0f, grid.Depth * 0.5f);

            for (int d = 0; d < 3; d++)
            {
                int u = (d + 1) % 3, v = (d + 2) % 3;
                long[] mask = new long[dims[u] * dims[v]];
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    for (int slice = 0; slice <= dims[d]; slice++)
                    {
                        FillMask(grid, dims, d, u, v, sign, slice, mask);
                        EmitGreedy(data, dims, d, u, v, sign, slice, mask, origin, voxelSize);
                    }
                }
            }
            return data;
        }

        // The faces on the plane at `slice` along axis d that face `sign`: one key per (u, v) cell, 0 for none.
        private static void FillMask(VoxelGrid grid, int[] dims, int d, int u, int v, int sign, int slice, long[] mask)
        {
            var p = new int[3];
            for (int j = 0; j < dims[v]; j++)
            {
                for (int i = 0; i < dims[u]; i++)
                {
                    p[u] = i;
                    p[v] = j;
                    // A +d face belongs to the voxel just below the plane, a -d face to the voxel just above it.
                    p[d] = sign > 0 ? slice - 1 : slice;
                    int nd = sign > 0 ? slice : slice - 1;
                    long key = 0;
                    if (p[d] >= 0 && p[d] < dims[d] && grid.IsSolid(p[0], p[1], p[2]) && !SolidAt(grid, p, d, nd))
                    {
                        Color32 c = grid.Get(p[0], p[1], p[2]);
                        bool glow = VoxelGrid.IsGlow(c);
                        int ao = glow ? 0xFF : 0; // a light shows no corner shading
                        for (int corner = 0; corner < 4 && !glow; corner++)
                            ao |= CornerOcclusion(grid, p, d, u, v, nd, corner) << (corner * 2);
                        long glowBits = glow ? GlowBit | ((long)c.a << GlowAlphaShift) : 0L;
                        key = (1L << 40) | glowBits | ((long)c.r << 24) | ((long)c.g << 16) | ((long)c.b << 8) | (long)ao;
                    }
                    mask[j * dims[u] + i] = key;
                }
            }
        }

        private static bool SolidAt(VoxelGrid grid, int[] p, int d, int value)
        {
            int keep = p[d];
            p[d] = value;
            bool solid = grid.IsSolid(p[0], p[1], p[2]);
            p[d] = keep;
            return solid;
        }

        // Corner order (u, v): 0 = (0,0), 1 = (1,0), 2 = (1,1), 3 = (0,1). 3 = open, 0 = boxed in.
        private static int CornerOcclusion(VoxelGrid grid, int[] p, int d, int u, int v, int layer, int corner)
        {
            int du = corner == 1 || corner == 2 ? 1 : -1;
            int dv = corner == 2 || corner == 3 ? 1 : -1;
            var q = new int[3];
            q[d] = layer;
            q[u] = p[u] + du;
            q[v] = p[v];
            bool side1 = grid.IsSolid(q[0], q[1], q[2]);
            q[u] = p[u];
            q[v] = p[v] + dv;
            bool side2 = grid.IsSolid(q[0], q[1], q[2]);
            q[u] = p[u] + du;
            bool diagonal = grid.IsSolid(q[0], q[1], q[2]);
            if (side1 && side2) return 0;
            return 3 - ((side1 ? 1 : 0) + (side2 ? 1 : 0) + (diagonal ? 1 : 0));
        }

        private static void EmitGreedy(VoxelMeshData data, int[] dims, int d, int u, int v, int sign, int slice,
            long[] mask, Vector3 origin, float size)
        {
            int nu = dims[u], nv = dims[v];
            for (int j = 0; j < nv; j++)
            {
                for (int i = 0; i < nu;)
                {
                    long key = mask[j * nu + i];
                    if (key == 0)
                    {
                        i++;
                        continue;
                    }
                    int w = 1;
                    while (i + w < nu && mask[j * nu + i + w] == key) w++;
                    int h = 1;
                    while (j + h < nv)
                    {
                        bool rowMatches = true;
                        for (int k = 0; k < w; k++)
                        {
                            if (mask[(j + h) * nu + i + k] != key)
                            {
                                rowMatches = false;
                                break;
                            }
                        }
                        if (!rowMatches) break;
                        h++;
                    }
                    EmitQuad(data, d, u, v, sign, slice, i, j, w, h, key, origin, size);
                    for (int y = 0; y < h; y++)
                    {
                        for (int x = 0; x < w; x++) mask[(j + y) * nu + i + x] = 0;
                    }
                    i += w;
                }
            }
        }

        private static void EmitQuad(VoxelMeshData data, int d, int u, int v, int sign, int slice, int i, int j, int w, int h,
            long key, Vector3 origin, float size)
        {
            var colour = new Color32((byte)(key >> 24), (byte)(key >> 16), (byte)(key >> 8), 255);
            bool glowing = (key & GlowBit) != 0;
            var glow = glowing ? new Vector2(1f, FlickerWeight((byte)(key >> GlowAlphaShift))) : Vector2.zero;
            var normal = Vector3.zero;
            normal[d] = sign;

            // Corners c(u, v) in the plane; the winding is clockwise seen from the side the face points to (Unity's front).
            Vector3 Corner(int cu, int cv)
            {
                var p = Vector3.zero;
                p[d] = slice;
                p[u] = i + cu * w;
                p[v] = j + cv * h;
                return (p - origin) * size;
            }

            int ao0 = (int)(key & 3), ao1 = (int)((key >> 2) & 3), ao2 = (int)((key >> 4) & 3), ao3 = (int)((key >> 6) & 3);
            int start = data.Vertices.Count;
            // Vertex order for +d: (0,0) (1,0) (1,1) (0,1); for -d: (0,0) (0,1) (1,1) (1,0).
            int[] order = sign > 0 ? new[] { 0, 1, 2, 3 } : new[] { 0, 3, 2, 1 };
            int[] aos = { ao0, ao1, ao2, ao3 };
            foreach (int corner in order)
            {
                int cu = corner == 1 || corner == 2 ? 1 : 0;
                int cv = corner == 2 || corner == 3 ? 1 : 0;
                data.Vertices.Add(Corner(cu, cv));
                data.Normals.Add(normal);
                data.Uvs.Add(glow);
                colour.a = OcclusionLevels[aos[corner]];
                data.Colors.Add(colour);
            }

            // Split along the brighter diagonal so occlusion shades smoothly instead of in a crease.
            int a0 = aos[order[0]], a1 = aos[order[1]], a2 = aos[order[2]], a3 = aos[order[3]];
            if (a0 + a2 >= a1 + a3)
            {
                data.Triangles.Add(start); data.Triangles.Add(start + 1); data.Triangles.Add(start + 2);
                data.Triangles.Add(start); data.Triangles.Add(start + 2); data.Triangles.Add(start + 3);
            }
            else
            {
                data.Triangles.Add(start + 1); data.Triangles.Add(start + 2); data.Triangles.Add(start + 3);
                data.Triangles.Add(start + 1); data.Triangles.Add(start + 3); data.Triangles.Add(start);
            }
        }
    }
}
