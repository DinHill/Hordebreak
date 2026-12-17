using Hordebreak.Core;
using NUnit.Framework;
using UnityEngine;

namespace Hordebreak.Tests
{
    public class TerrainMapTests
    {
        private const float HalfSize = 10f;
        private const float Cell = 1f;
        private const float Body = 0.4f;

        /// <summary>A map with a cliff wall along x = 2 (cells 12, every row from y = -5 to 5).</summary>
        private static TerrainMap WallAtTwo()
        {
            var map = new TerrainMap(HalfSize, Cell);
            for (int y = 5; y <= 15; y++) map.Set(12, y, TerrainKind.Cliff);
            return map;
        }

        [Test]
        public void KindAt_PaintedPoint_ReturnsItsKind()
        {
            var map = new TerrainMap(HalfSize, Cell);

            map.Paint(new Vector2(3f, -2f), 1.5f, TerrainKind.Water);

            Assert.AreEqual(TerrainKind.Water, map.KindAt(new Vector2(3f, -2f)));
            Assert.AreEqual(TerrainKind.None, map.KindAt(new Vector2(-3f, 2f)));
        }

        [Test]
        public void KindAt_OutsideTheMap_IsPlainGround()
        {
            var map = new TerrainMap(HalfSize, Cell);
            map.Paint(Vector2.zero, 30f, TerrainKind.Ash);

            Assert.AreEqual(TerrainKind.None, map.KindAt(new Vector2(50f, 0f)));
        }

        [Test]
        public void Set_CountsHazardAndBlockedCells()
        {
            var map = new TerrainMap(HalfSize, Cell);

            map.Set(1, 1, TerrainKind.Ice);
            map.Set(2, 1, TerrainKind.Cliff);
            map.Set(2, 1, TerrainKind.Cliff);
            map.Set(1, 1, TerrainKind.None);

            Assert.AreEqual(1, map.HazardCells);
            Assert.AreEqual(1, map.BlockedCells);
        }

        [Test]
        public void OpenSides_PatchEdges_AreTheSidesThatBorderOtherGround()
        {
            var map = new TerrainMap(HalfSize, Cell);
            map.Set(5, 5, TerrainKind.Ice);
            map.Set(6, 5, TerrainKind.Ice);
            map.Set(5, 6, TerrainKind.Water);

            int left = map.OpenSides(5, 5);

            Assert.AreEqual(TerrainMap.SideSouth | TerrainMap.SideWest | TerrainMap.SideNorth, left);
            Assert.AreEqual(TerrainMap.SideSouth | TerrainMap.SideNorth | TerrainMap.SideEast, map.OpenSides(6, 5));
        }

        [Test]
        public void OpenSides_AtTheMapEdge_CountsOutsideAsPlainGround()
        {
            var map = new TerrainMap(HalfSize, Cell);
            map.Set(0, 0, TerrainKind.Ash);

            Assert.AreEqual(TerrainMap.SideSouth | TerrainMap.SideWest | TerrainMap.SideNorth | TerrainMap.SideEast, map.OpenSides(0, 0));
            Assert.AreEqual(TerrainMap.SideWest, map.OpenSides(1, 0), "plain ground next to the patch borders it on that side only");
        }

        [Test]
        public void Move_IntoAWall_StopsShortOfIt()
        {
            TerrainMap map = WallAtTwo();

            Vector2 end = map.Move(new Vector2(1f, 0f), new Vector2(1f, 0f), Body);

            Assert.AreEqual(1f, end.x, 1e-4f);
        }

        [Test]
        public void Move_AlongAWallDiagonally_SlidesAlongIt()
        {
            TerrainMap map = WallAtTwo();

            Vector2 end = map.Move(new Vector2(1.4f, 0f), new Vector2(0.5f, 0.5f), Body);

            Assert.AreEqual(1.4f, end.x, 1e-4f);
            Assert.AreEqual(0.5f, end.y, 1e-4f);
        }

        [Test]
        public void Move_InsideACliff_IsFreeSoTheBodyCanGetOut()
        {
            TerrainMap map = WallAtTwo();

            Vector2 end = map.Move(new Vector2(2.5f, 0f), new Vector2(-1f, 0f), Body);

            Assert.AreEqual(1.5f, end.x, 1e-4f);
        }

        [Test]
        public void Move_OnAMapWithoutCliffs_TakesTheWholeStep()
        {
            var map = new TerrainMap(HalfSize, Cell);
            map.Paint(Vector2.zero, 3f, TerrainKind.Water);

            Vector2 end = map.Move(Vector2.zero, new Vector2(0.3f, -0.2f), Body);

            Assert.AreEqual(new Vector2(0.3f, -0.2f), end);
        }

        [Test]
        public void LineClear_AcrossTheWall_IsFalse_BesideItTrue()
        {
            TerrainMap map = WallAtTwo();

            Assert.IsFalse(map.LineClear(new Vector2(0f, 0f), new Vector2(5f, 0f)));
            Assert.IsTrue(map.LineClear(new Vector2(0f, 0f), new Vector2(0f, 4f)));
        }
    }
}
