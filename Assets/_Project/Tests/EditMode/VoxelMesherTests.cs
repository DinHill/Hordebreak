using System.Linq;
using Hordebreak.Core;
using NUnit.Framework;
using UnityEngine;

namespace Hordebreak.Tests
{
    public sealed class VoxelMesherTests
    {
        private static readonly Color32 Stone = new Color32(140, 146, 167, 255);
        private static readonly Color32 Moss = new Color32(77, 126, 74, 255);

        private static VoxelGrid Filled(int w, int h, int d, Color32 colour)
        {
            var grid = new VoxelGrid(w, h, d);
            for (int y = 0; y < h; y++)
                for (int z = 0; z < d; z++)
                    for (int x = 0; x < w; x++) grid.Set(x, y, z, colour);
            return grid;
        }

        [Test]
        public void OneVoxel_MakesSixFaces_OnePerSide()
        {
            VoxelMeshData data = VoxelMesher.Build(Filled(1, 1, 1, Stone), 1f);
            Assert.AreEqual(6, data.QuadCount);
            Assert.AreEqual(36, data.Triangles.Count);
            CollectionAssert.AreEquivalent(
                new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back },
                data.Normals.Distinct().ToArray());
        }

        [Test]
        public void SolidBox_GreedyMerges_IntoSixFaces()
        {
            VoxelMeshData data = VoxelMesher.Build(Filled(4, 3, 5, Stone), 1f);
            Assert.AreEqual(6, data.QuadCount, "Every side of a one-colour box is one rectangle.");
        }

        [Test]
        public void HiddenFaces_AreNotMeshed_AndColoursDoNotMerge()
        {
            var grid = Filled(2, 1, 1, Stone);
            grid.Set(1, 0, 0, Moss);
            VoxelMeshData data = VoxelMesher.Build(grid, 1f);
            // 12 faces of two cubes, minus the 2 they share; the end caps keep their colours, the long sides split by colour.
            Assert.AreEqual(10, data.QuadCount);
        }

        [Test]
        public void Mesh_StandsOnTheGround_CentredAndScaled()
        {
            VoxelMeshData data = VoxelMesher.Build(Filled(4, 2, 6, Stone), 0.5f);
            Assert.AreEqual(0f, data.Vertices.Min(v => v.y), 1e-5f);
            Assert.AreEqual(1f, data.Vertices.Max(v => v.y), 1e-5f);
            Assert.AreEqual(-1f, data.Vertices.Min(v => v.x), 1e-5f);
            Assert.AreEqual(1f, data.Vertices.Max(v => v.x), 1e-5f);
            Assert.AreEqual(-1.5f, data.Vertices.Min(v => v.z), 1e-5f);
        }

        [Test]
        public void Triangles_FaceOutward_ClockwiseSeenFromTheirNormal()
        {
            VoxelMeshData data = VoxelMesher.Build(Filled(1, 1, 1, Stone), 1f);
            for (int t = 0; t < data.Triangles.Count; t += 3)
            {
                Vector3 a = data.Vertices[data.Triangles[t]], b = data.Vertices[data.Triangles[t + 1]], c = data.Vertices[data.Triangles[t + 2]];
                Vector3 normal = data.Normals[data.Triangles[t]];
                // Unity's front faces wind clockwise seen from the front; in its left-handed axes that makes the edges' cross
                // product point along the normal (as on Unity's built-in Quad, which faces -z).
                Assert.Greater(Vector3.Dot(Vector3.Cross(b - a, c - a), normal), 0f);
            }
        }

        [Test]
        public void InsideCorner_IsDarkerThanAnOpenOne()
        {
            // An L: the floor voxel's top face meets the wall, so its corners next to the wall are occluded.
            var grid = new VoxelGrid(2, 2, 1);
            grid.Set(0, 0, 0, Stone);
            grid.Set(1, 0, 0, Stone);
            grid.Set(0, 1, 0, Stone);
            VoxelMeshData data = VoxelMesher.Build(grid, 1f);
            byte darkest = Enumerable.Range(0, data.Vertices.Count).Where(i => data.Normals[i] == Vector3.up).Min(i => data.Colors[i].a);
            Assert.Less(darkest, (byte)255);
        }

        [Test]
        public void GlowVoxel_FlagsItsFacesInUv_AndSkipsOcclusion()
        {
            var grid = new VoxelGrid(2, 1, 1);
            grid.Set(0, 0, 0, Stone);
            grid.Set(1, 0, 0, new Color32(Stone.r, Stone.g, Stone.b, VoxelGrid.GlowAlpha));

            VoxelMeshData data = VoxelMesher.Build(grid, 1f);

            Assert.AreEqual(data.Vertices.Count, data.Uvs.Count, "One UV per vertex.");
            int glowing = 0;
            for (int i = 0; i < data.Vertices.Count; i++)
            {
                bool onGlowVoxel = data.Vertices[i].x > 0.01f || (data.Vertices[i].x > -0.01f && data.Normals[i] == Vector3.right);
                if (data.Uvs[i].x > 0.5f)
                {
                    glowing++;
                    Assert.AreEqual(255, data.Colors[i].a, "A light shows no corner shading.");
                }
                else Assert.IsFalse(data.Vertices[i].x > 0.01f, "Only the glowing voxel's faces glow.");
            }
            Assert.AreEqual(5 * 4, glowing, "The glowing voxel shows five faces, four corners each.");
        }

        [Test]
        public void GlowAndPlainVoxels_OfOneColour_DoNotMerge()
        {
            var grid = new VoxelGrid(2, 1, 1);
            grid.Set(0, 0, 0, Stone);
            grid.Set(1, 0, 0, new Color32(Stone.r, Stone.g, Stone.b, VoxelGrid.GlowAlpha));

            VoxelMeshData data = VoxelMesher.Build(grid, 1f);

            // Plain 2x1x1 bar: 6 quads. With one half glowing, the four long sides split in two: 10.
            Assert.AreEqual(10, data.QuadCount);
        }

        [Test]
        public void GlowVoxels_CarryTheirFlickerWeightInUvY()
        {
            var grid = new VoxelGrid(1, 2, 1);
            grid.Set(0, 0, 0, new Color32(Stone.r, Stone.g, Stone.b, 1));   // a flame's base: still
            grid.Set(0, 1, 0, new Color32(Stone.r, Stone.g, Stone.b, 254)); // its tip: licks the furthest

            VoxelMeshData data = VoxelMesher.Build(grid, 1f);

            for (int i = 0; i < data.Vertices.Count; i++)
            {
                if (data.Normals[i] == Vector3.down) Assert.AreEqual(0f, data.Uvs[i].y, 1e-4f, "The base does not move.");
                if (data.Normals[i] == Vector3.up) Assert.AreEqual(1f, data.Uvs[i].y, 1e-4f, "The tip moves the most.");
            }
        }

        [Test]
        public void GlowVoxels_WithDifferentFlickerWeights_DoNotMerge()
        {
            var grid = new VoxelGrid(1, 2, 1);
            grid.Set(0, 0, 0, new Color32(Stone.r, Stone.g, Stone.b, 60));
            grid.Set(0, 1, 0, new Color32(Stone.r, Stone.g, Stone.b, 200));

            VoxelMeshData data = VoxelMesher.Build(grid, 1f);

            // One weight would make a 1x2x1 bar of 6 quads; two weights split the four sides: 10.
            Assert.AreEqual(10, data.QuadCount);
        }

        [Test]
        public void FlickerWeight_RunsFromZeroAtOneToOneAt254()
        {
            Assert.AreEqual(0f, VoxelMesher.FlickerWeight(1));
            Assert.AreEqual(1f, VoxelMesher.FlickerWeight(254));
            Assert.AreEqual(0.5f, VoxelMesher.FlickerWeight(VoxelGrid.GlowAlpha), 0.01f, "A plain glow sits in the middle.");
        }

        [Test]
        public void PlainVoxels_HaveNoGlow()
        {
            VoxelMeshData data = VoxelMesher.Build(Filled(2, 2, 2, Moss), 1f);
            Assert.IsTrue(data.Uvs.All(uv => uv.x == 0f));
        }

        [Test]
        public void IsGlow_IsTrueOnlyBetweenOneAnd254()
        {
            Assert.IsFalse(VoxelGrid.IsGlow(new Color32(1, 2, 3, 0)), "Empty");
            Assert.IsTrue(VoxelGrid.IsGlow(new Color32(1, 2, 3, 1)));
            Assert.IsTrue(VoxelGrid.IsGlow(new Color32(1, 2, 3, 254)));
            Assert.IsFalse(VoxelGrid.IsGlow(new Color32(1, 2, 3, 255)), "Plain");
        }
    }
}
