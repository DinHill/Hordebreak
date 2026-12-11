using Hordebreak.Core;
using NUnit.Framework;
using UnityEngine;

namespace Hordebreak.Tests
{
    public sealed class ChunkGridTests
    {
        [Test]
        public void IndexOf_PointsInTheSameSquare_ShareAChunk_AndNeighboursDoNot()
        {
            var grid = new ChunkGrid(32f, 16f);
            Assert.AreEqual(4, grid.Side);
            Assert.AreEqual(grid.IndexOf(new Vector2(1f, 1f)), grid.IndexOf(new Vector2(15f, 15f)));
            Assert.AreNotEqual(grid.IndexOf(new Vector2(1f, 1f)), grid.IndexOf(new Vector2(-1f, 1f)));
        }

        [Test]
        public void IndexOf_PointsOutsideTheGrid_ClampToTheEdge()
        {
            var grid = new ChunkGrid(32f, 16f);
            Assert.AreEqual(grid.IndexOf(new Vector2(31f, 31f)), grid.IndexOf(new Vector2(500f, 500f)));
            Assert.AreEqual(0, grid.IndexOf(new Vector2(-500f, -500f)));
        }

        [Test]
        public void BoundsOf_ContainsEveryPointFiledInIt_GrownByTheMargin()
        {
            var grid = new ChunkGrid(32f, 16f);
            var point = new Vector2(-20f, 7f);
            Bounds box = grid.BoundsOf(grid.IndexOf(point), 0f, 6f, 2f);
            Assert.IsTrue(box.Contains(new Vector3(point.x, 3f, point.y)));
            Assert.AreEqual(20f, box.size.x, 1e-4f);
            Assert.AreEqual(10f, box.size.y, 1e-4f);
        }
    }
}
