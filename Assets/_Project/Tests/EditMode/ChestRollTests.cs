using System.Collections.Generic;
using Hordebreak.Core;
using Hordebreak.Data;
using NUnit.Framework;

namespace Hordebreak.Tests.EditMode
{
    public class ChestRollTests
    {
        private BuildFixtures make;
        private WeaponDefinition bolt, lance;
        private UpgradeDefinition power;
        private readonly List<UpgradeOffer> scratch = new List<UpgradeOffer>();
        private readonly List<UpgradeOffer> items = new List<UpgradeOffer>();

        [SetUp]
        public void SetUp()
        {
            make = new BuildFixtures();
            bolt = make.Weapon("Bolt");
            lance = make.Weapon("Lance", isEvolution: true);
            power = make.Upgrade("Power", UpgradeKind.Damage, maxStacks: 5);
            make.Pair(bolt, lance, power);
        }

        [TearDown]
        public void TearDown() => make.DestroyAll();

        [Test]
        public void ItemCount_EliteChest_IsOneOrThree()
        {
            Assert.AreEqual(3, ChestRoll.ItemCount(ChestKind.Elite, 0.1, 0.2f, 0.3f));
            Assert.AreEqual(1, ChestRoll.ItemCount(ChestKind.Elite, 0.5, 0.2f, 0.3f));
        }

        [Test]
        public void ItemCount_BossChest_IsThreeOrFive()
        {
            Assert.AreEqual(5, ChestRoll.ItemCount(ChestKind.Boss, 0.1, 0.2f, 0.3f));
            Assert.AreEqual(3, ChestRoll.ItemCount(ChestKind.Boss, 0.9, 0.2f, 0.3f));
        }

        [Test]
        public void Gold_EliteChest_SpansItsRangeInclusive()
        {
            Assert.AreEqual(10, ChestRoll.Gold(ChestKind.Elite, 0.0, 10, 25, 50));
            Assert.AreEqual(25, ChestRoll.Gold(ChestKind.Elite, 0.99999, 10, 25, 50));
            Assert.AreEqual(25, ChestRoll.Gold(ChestKind.Elite, 1.0, 10, 25, 50), "a roll of 1 stays in range");
        }

        [Test]
        public void Gold_BossChest_IsFixed()
        {
            Assert.AreEqual(50, ChestRoll.Gold(ChestKind.Boss, 0.3, 10, 25, 50));
        }

        [Test]
        public void Roll_BossChestWithAReadyWeapon_GivesTheEvolutionFirst()
        {
            var build = new RunBuild(5, 5, 5, 1f);
            build.AddWeapon(bolt);
            while (build.LevelWeapon(bolt)) { }
            build.AddStack(power);
            ChestRoll.Roll(build, ChestKind.Boss, 3, new System.Random(7), scratch, items);
            Assert.AreEqual(3, items.Count);
            Assert.AreEqual(OfferKind.Evolution, items[0].Kind);
            Assert.IsTrue(build.HasWeapon(lance), "items are applied to the build as they are rolled");
        }

        [Test]
        public void Roll_EliteChest_NeverEvolves()
        {
            var build = new RunBuild(5, 5, 5, 1f);
            build.AddWeapon(bolt);
            while (build.LevelWeapon(bolt)) { }
            build.AddStack(power);
            ChestRoll.Roll(build, ChestKind.Elite, 3, new System.Random(7), scratch, items);
            foreach (UpgradeOffer item in items) Assert.AreNotEqual(OfferKind.Evolution, item.Kind);
            Assert.IsTrue(build.HasWeapon(bolt));
        }

        [Test]
        public void Roll_NothingLeftToUpgrade_GivesEmptyItems()
        {
            var build = new RunBuild(5, 5, 5, 1f);
            build.AddWeapon(lance); // an evolution has no levels
            ChestRoll.Roll(build, ChestKind.Elite, 3, new System.Random(1), scratch, items);
            Assert.AreEqual(3, items.Count);
            foreach (UpgradeOffer item in items)
            {
                Assert.AreEqual(OfferKind.Fallback, item.Kind);
                Assert.IsNull(item.Upgrade);
            }
        }

        [Test]
        public void Roll_LevelsAWeaponOnlyUpToItsTop()
        {
            var build = new RunBuild(5, 5, 5, 1f);
            build.AddWeapon(bolt);
            ChestRoll.Roll(build, ChestKind.Boss, 5, new System.Random(3), scratch, items);
            Assert.AreEqual(RunBuild.MaxLevelOf(bolt), build.LevelOf(bolt));
            Assert.AreEqual(OfferKind.Fallback, items[4].Kind, "four levels, then nothing left");
        }

        [Test]
        public void Roll_SameSeed_SameItems()
        {
            var a = new RunBuild(5, 5, 5, 1f);
            var b = new RunBuild(5, 5, 5, 1f);
            a.AddWeapon(bolt); a.AddStack(power);
            b.AddWeapon(bolt); b.AddStack(power);
            var other = new List<UpgradeOffer>();
            ChestRoll.Roll(a, ChestKind.Elite, 3, new System.Random(42), scratch, items);
            ChestRoll.Roll(b, ChestKind.Elite, 3, new System.Random(42), scratch, other);
            for (int i = 0; i < items.Count; i++) Assert.AreEqual(items[i].Kind, other[i].Kind);
        }
    }
}
