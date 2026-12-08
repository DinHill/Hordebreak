using System.Collections.Generic;
using NUnit.Framework;
using Hordebreak.Gameplay;
using UnityEngine;

namespace Hordebreak.Tests
{
    public sealed class SpatialHashGridTests
    {
        private sealed class Item
        {
            public readonly string Name;
            public Item(string name) => Name = name;
            public override string ToString() => Name;
        }

        private readonly List<Item> results = new List<Item>();

        [Test]
        public void Query_ReturnsOnlyItemsInsideTheRadius()
        {
            var grid = new SpatialHashGrid<Item>(2f);
            var near = new Item("near");
            var edge = new Item("edge");
            var far = new Item("far");
            grid.Insert(near, new Vector2(0.5f, 0.5f));
            grid.Insert(edge, new Vector2(3f, 0f));
            grid.Insert(far, new Vector2(3.01f, 0.5f));

            grid.Query(Vector2.zero, 3f, results);

            CollectionAssert.AreEquivalent(new[] { near, edge }, results);
        }

        [Test]
        public void Query_WorksAcrossNegativeCoordinatesAndCellBorders()
        {
            var grid = new SpatialHashGrid<Item>(2f);
            var a = new Item("a");
            var b = new Item("b");
            grid.Insert(a, new Vector2(-0.1f, -0.1f));
            grid.Insert(b, new Vector2(0.1f, 0.1f));

            grid.Query(Vector2.zero, 0.5f, results);

            CollectionAssert.AreEquivalent(new[] { a, b }, results);
        }

        [Test]
        public void Query_FindsItemsInTheSameCellOnlyWhenInRange()
        {
            var grid = new SpatialHashGrid<Item>(10f);
            var item = new Item("item");
            grid.Insert(item, new Vector2(9f, 9f));

            grid.Query(new Vector2(1f, 1f), 1f, results);
            Assert.IsEmpty(results);
        }

        [Test]
        public void Clear_EmptiesTheGrid_AndItCanBeRefilled()
        {
            var grid = new SpatialHashGrid<Item>(1f);
            var item = new Item("item");
            grid.Insert(item, Vector2.zero);
            grid.Clear();

            grid.Query(Vector2.zero, 5f, results);
            Assert.IsEmpty(results);
            Assert.AreEqual(0, grid.Count);

            grid.Insert(item, Vector2.one);
            grid.Query(Vector2.zero, 5f, results);
            CollectionAssert.AreEqual(new[] { item }, results);
        }

        [Test]
        public void Query_MatchesABruteForceCheck()
        {
            var grid = new SpatialHashGrid<Item>(1.5f);
            var all = new List<(Item item, Vector2 position)>();
            var random = new System.Random(7);
            for (int i = 0; i < 400; i++)
            {
                var position = new Vector2((float)(random.NextDouble() * 60 - 30), (float)(random.NextDouble() * 60 - 30));
                var item = new Item(i.ToString());
                all.Add((item, position));
                grid.Insert(item, position);
            }

            for (int q = 0; q < 30; q++)
            {
                var center = new Vector2((float)(random.NextDouble() * 60 - 30), (float)(random.NextDouble() * 60 - 30));
                float radius = (float)(random.NextDouble() * 8);

                grid.Query(center, radius, results);
                var expected = new List<Item>();
                foreach ((Item item, Vector2 position) in all)
                {
                    if ((position - center).sqrMagnitude <= radius * radius) expected.Add(item);
                }

                CollectionAssert.AreEquivalent(expected, results);
            }
        }

        [Test]
        public void NonPositiveCellSize_IsRejected()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new SpatialHashGrid<Item>(0f));
        }
    }
}
