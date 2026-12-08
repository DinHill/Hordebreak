using System.Collections.Generic;
using System.Linq;
using Hordebreak.Core;
using NUnit.Framework;

namespace Hordebreak.Tests
{
    public sealed class WeightedPickerTests
    {
        private const int Seed = 1234;
        private readonly List<string> results = new List<string>();

        [Test]
        public void PickDistinct_NeverRepeatsACandidate()
        {
            var candidates = new[] { "a", "b", "c", "d", "e" };
            var random = new System.Random(Seed);

            for (int round = 0; round < 200; round++)
            {
                WeightedPicker.PickDistinct(candidates, _ => 1f, 3, random, results);
                Assert.AreEqual(3, results.Count);
                Assert.AreEqual(3, results.Distinct().Count());
            }
        }

        [Test]
        public void PickDistinct_ZeroWeight_IsNeverPicked()
        {
            var candidates = new[] { "never", "always" };
            var random = new System.Random(Seed);

            for (int round = 0; round < 100; round++)
            {
                WeightedPicker.PickDistinct(candidates, c => c == "never" ? 0f : 1f, 2, random, results);
                CollectionAssert.AreEqual(new[] { "always" }, results);
            }
        }

        [Test]
        public void PickDistinct_FewerCandidatesThanCount_ReturnsAllOfThem()
        {
            var candidates = new[] { "a", "b" };

            WeightedPicker.PickDistinct(candidates, _ => 1f, 4, new System.Random(Seed), results);

            CollectionAssert.AreEquivalent(candidates, results);
        }

        [Test]
        public void PickDistinct_HeavierWeight_IsPickedFirstMoreOften()
        {
            var candidates = new[] { "light", "heavy" };
            var random = new System.Random(Seed);
            int heavyFirst = 0;
            const int rounds = 2000;

            for (int round = 0; round < rounds; round++)
            {
                WeightedPicker.PickDistinct(candidates, c => c == "heavy" ? 9f : 1f, 1, random, results);
                if (results[0] == "heavy") heavyFirst++;
            }

            // Expected 90%; a fixed seed keeps this deterministic.
            Assert.That(heavyFirst, Is.InRange(rounds * 85 / 100, rounds * 95 / 100));
        }

        [Test]
        public void PickDistinct_SameSeed_GivesSameOffer()
        {
            var candidates = new[] { "a", "b", "c", "d", "e", "f" };
            var first = new List<string>();

            WeightedPicker.PickDistinct(candidates, _ => 1f, 3, new System.Random(Seed), first);
            WeightedPicker.PickDistinct(candidates, _ => 1f, 3, new System.Random(Seed), results);

            CollectionAssert.AreEqual(first, results);
        }
    }
}
