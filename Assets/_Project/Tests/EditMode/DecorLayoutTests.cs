using System.Collections.Generic;
using Hordebreak.Core;
using NUnit.Framework;
using UnityEngine;

namespace Hordebreak.Tests
{
    public sealed class DecorLayoutTests
    {
        private const int Seed = 7;
        private const float Half = 50f;

        private static List<DecorRule> Rules() => new List<DecorRule>
        {
            new DecorRule { Pattern = DecorPattern.Scatter, Count = 300, Variants = 3, Clearance = 1f, RandomFlip = true },
            new DecorRule { Pattern = DecorPattern.Clusters, Count = 20, Variants = 2, Radius = 3f, MinPerGroup = 2, MaxPerGroup = 5, Clearance = 1f },
            new DecorRule { Pattern = DecorPattern.Plots, Count = 6, Variants = 4, MinPerGroup = 3, MaxPerGroup = 5, Spacing = 1.5f, Clearance = 2f },
        };

        private static List<DecorKeepOut> KeepOut() => new List<DecorKeepOut> { new DecorKeepOut(Vector2.zero, 8f), new DecorKeepOut(new Vector2(20f, 20f), 4f) };

        [Test]
        public void Generate_SameSeed_GivesTheSameMap()
        {
            var a = new List<DecorPlacement>();
            var b = new List<DecorPlacement>();
            DecorLayout.Generate(Seed, Half, Rules(), KeepOut(), a);
            DecorLayout.Generate(Seed, Half, Rules(), KeepOut(), b);

            Assert.Greater(a.Count, 0);
            Assert.AreEqual(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(a[i].Position, b[i].Position);
                Assert.AreEqual(a[i].Variant, b[i].Variant);
            }
        }

        [Test]
        public void Generate_ScatterAndClusters_StayOutOfKeepOutZonesAndInsideTheArena()
        {
            var placed = new List<DecorPlacement>();
            List<DecorRule> rules = Rules();
            DecorLayout.Generate(Seed, Half, rules, KeepOut(), placed);

            foreach (DecorPlacement p in placed)
            {
                if (rules[p.Rule].Pattern == DecorPattern.Plots) continue; // plots check their centre, not every grave
                Assert.IsFalse(DecorLayout.IsBlocked(p.Position, KeepOut(), 0f), $"Piece at {p.Position} is in a keep-out zone.");
                Assert.LessOrEqual(Mathf.Abs(p.Position.x), Half);
                Assert.LessOrEqual(Mathf.Abs(p.Position.y), Half);
            }
        }

        [Test]
        public void Generate_VariantsStayInRange()
        {
            var placed = new List<DecorPlacement>();
            List<DecorRule> rules = Rules();
            DecorLayout.Generate(Seed, Half, rules, KeepOut(), placed);
            foreach (DecorPlacement p in placed)
            {
                Assert.GreaterOrEqual(p.Variant, 0);
                Assert.Less(p.Variant, rules[p.Rule].Variants);
            }
        }

        [Test]
        public void Generate_EditingOneRule_LeavesTheOthersInPlace()
        {
            List<DecorRule> rules = Rules();
            var before = new List<DecorPlacement>();
            DecorLayout.Generate(Seed, Half, rules, KeepOut(), before);

            DecorRule changed = rules[0];
            changed.Count = 50;
            rules[0] = changed;
            var after = new List<DecorPlacement>();
            DecorLayout.Generate(Seed, Half, rules, KeepOut(), after);

            List<Vector2> Of(List<DecorPlacement> list, int rule) => list.FindAll(p => p.Rule == rule).ConvertAll(p => p.Position);
            CollectionAssert.AreEqual(Of(before, 1), Of(after, 1));
            CollectionAssert.AreEqual(Of(before, 2), Of(after, 2));
        }

        [Test]
        public void Generate_Border_RingsTheArenaEdge()
        {
            var rules = new List<DecorRule> { new DecorRule { Pattern = DecorPattern.Border, Variants = 1, Radius = 4f, MinPerGroup = 2, Spacing = 2f } };
            var placed = new List<DecorPlacement>();
            DecorLayout.Generate(Seed, Half, rules, null, placed);

            Assert.Greater(placed.Count, 0);
            foreach (DecorPlacement p in placed)
            {
                float edge = Mathf.Max(Mathf.Abs(p.Position.x), Mathf.Abs(p.Position.y));
                Assert.Greater(edge, Half - 5f, $"Border piece at {p.Position} is too far inside.");
            }
        }

        [Test]
        public void Generate_NoRules_ClearsTheResults()
        {
            var placed = new List<DecorPlacement> { new DecorPlacement() };
            DecorLayout.Generate(Seed, Half, new List<DecorRule>(), null, placed);
            Assert.AreEqual(0, placed.Count);
        }

        [Test]
        public void YawFor_IsStable_AndFaceCameraStaysWithinTheJitter()
        {
            var at = new Vector2(12.3f, -45.6f);
            Assert.AreEqual(DecorLayout.YawFor(at, true, 10f), DecorLayout.YawFor(at, true, 10f));
            for (int i = 0; i < 200; i++)
            {
                var p = new Vector2(i * 1.37f, i * -0.71f);
                float facing = DecorLayout.YawFor(p, false, 10f);
                Assert.LessOrEqual(Mathf.Abs(facing), 10f);
                float any = DecorLayout.YawFor(p, true, 10f);
                Assert.That(any, Is.InRange(0f, 360f));
            }
        }
    }
}
