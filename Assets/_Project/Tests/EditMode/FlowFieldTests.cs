using Hordebreak.Core;
using NUnit.Framework;
using UnityEngine;

namespace Hordebreak.Tests
{
    public class FlowFieldTests
    {
        private const float HalfSize = 20f;
        private const int Window = 32;

        /// <summary>A cliff wall along x = 0 from y = -6 up to y = 6: the way round is over its top or under its foot.</summary>
        private static TerrainMap Wall()
        {
            var map = new TerrainMap(HalfSize, 1f);
            for (int y = 14; y < 26; y++) map.Set(20, y, TerrainKind.Cliff);
            return map;
        }

        [Test]
        public void TryDirection_BehindAWall_PointsAlongItNotIntoIt()
        {
            TerrainMap map = Wall();
            var flow = new FlowField(Window);
            flow.Rebuild(map, new Vector2(4.5f, 0.5f));

            bool found = flow.TryDirection(map, new Vector2(-1.5f, 0.5f), out Vector2 way);

            Assert.IsTrue(found);
            Assert.Greater(way.y, 0.5f, "should head for the nearer (upper) end of the wall");
            Assert.Less(way.x, 0.9f, "should not walk straight into the wall");
        }

        [Test]
        public void StepsAt_GrowWithDistanceAroundTheWall()
        {
            TerrainMap map = Wall();
            var flow = new FlowField(Window);
            flow.Rebuild(map, new Vector2(4.5f, 0.5f));

            ushort near = flow.StepsAt(map, new Vector2(2.5f, 0.5f));
            ushort behind = flow.StepsAt(map, new Vector2(-1.5f, 0.5f));

            Assert.AreEqual(2, near);
            Assert.Greater(behind, 12, "the way round is longer than the straight six cells");
        }

        [Test]
        public void TryDirection_OutsideTheWindow_IsFalse()
        {
            TerrainMap map = Wall();
            var flow = new FlowField(8);
            flow.Rebuild(map, new Vector2(4.5f, 0.5f));

            Assert.IsFalse(flow.TryDirection(map, new Vector2(-15f, 0.5f), out _));
        }

        [Test]
        public void TryDirection_WalledOff_IsFalse()
        {
            var map = new TerrainMap(HalfSize, 1f);
            for (int i = 17; i <= 23; i++)
            {
                map.Set(i, 17, TerrainKind.Cliff);
                map.Set(i, 23, TerrainKind.Cliff);
                map.Set(17, i, TerrainKind.Cliff);
                map.Set(23, i, TerrainKind.Cliff);
            }
            var flow = new FlowField(Window);
            flow.Rebuild(map, new Vector2(10.5f, 10.5f));

            Assert.IsFalse(flow.TryDirection(map, new Vector2(0.5f, 0.5f), out _));
            Assert.AreEqual(FlowField.Unreached, flow.StepsAt(map, new Vector2(0.5f, 0.5f)));
        }

        [Test]
        public void TryDirection_BeforeAnyRebuild_IsFalse()
        {
            var flow = new FlowField(Window);

            Assert.IsFalse(flow.TryDirection(Wall(), Vector2.zero, out _));
        }
    }
}
