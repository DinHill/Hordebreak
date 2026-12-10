using System.Collections.Generic;
using Hordebreak.Core;
using NUnit.Framework;
using UnityEngine;

namespace Hordebreak.Tests
{
    public class TerrainLayoutTests
    {
        private const float HalfSize = 60f;
        private const int Seed = 12;

        private static TerrainRule Pools() => new TerrainRule
        {
            Kind = TerrainKind.Water, Shape = TerrainShape.Blob, Count = 30, RadiusMin = 2f, RadiusMax = 4f, Spacing = 6f,
        };

        private static TerrainRule Ridges() => new TerrainRule
        {
            Kind = TerrainKind.Cliff, Shape = TerrainShape.Ridge, Count = 12, RadiusMin = 1f, RadiusMax = 1.5f,
            LengthMin = 8f, LengthMax = 14f, Spacing = 10f,
        };

        private static TerrainMap Lay(int seed, TerrainRule rule, params DecorKeepOut[] keepOut)
        {
            var map = new TerrainMap(HalfSize, 1f);
            TerrainLayout.Generate(seed, map, new List<TerrainRule> { rule }, keepOut);
            return map;
        }

        [Test]
        public void Generate_SameSeed_SameGround()
        {
            TerrainMap a = Lay(Seed, Pools());
            TerrainMap b = Lay(Seed, Pools());

            Assert.Greater(a.HazardCells, 0);
            for (int y = 0; y < a.Side; y++)
            for (int x = 0; x < a.Side; x++)
                Assert.AreEqual(a.KindOf(x, y), b.KindOf(x, y));
        }

        [Test]
        public void Generate_KeepOut_StaysPlainGround()
        {
            var spawn = new DecorKeepOut(Vector2.zero, 8f);

            TerrainMap map = Lay(Seed, Pools(), spawn);

            for (int y = 0; y < map.Side; y++)
            for (int x = 0; x < map.Side; x++)
            {
                if (map.CenterOf(x, y).magnitude < spawn.Radius) Assert.AreEqual(TerrainKind.None, map.KindOf(x, y));
            }
        }

        [Test]
        public void Generate_Ridges_AreCliffsAndBlock()
        {
            TerrainMap map = Lay(Seed, Ridges());

            Assert.Greater(map.BlockedCells, 0);
            Assert.AreEqual(map.HazardCells, map.BlockedCells);
        }

        [Test]
        public void Generate_NoneKindOrZeroCount_PaintsNothing()
        {
            TerrainRule none = Pools();
            none.Kind = TerrainKind.None;
            TerrainRule zero = Pools();
            zero.Count = 0;

            Assert.AreEqual(0, Lay(Seed, none).HazardCells);
            Assert.AreEqual(0, Lay(Seed, zero).HazardCells);
        }
    }
}
