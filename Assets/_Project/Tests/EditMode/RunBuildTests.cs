using System.Collections.Generic;
using Hordebreak.Core;
using Hordebreak.Data;
using NUnit.Framework;

namespace Hordebreak.Tests.EditMode
{
    public class RunBuildTests
    {
        private BuildFixtures make;
        private WeaponDefinition bolt, nova, lance;
        private UpgradeDefinition boltCard, novaCard, power, haste, mend;
        private List<UpgradeDefinition> pool;
        private readonly List<UpgradeOffer> offers = new List<UpgradeOffer>();

        [SetUp]
        public void SetUp()
        {
            make = new BuildFixtures();
            bolt = make.Weapon("Bolt");
            nova = make.Weapon("Nova");
            lance = make.Weapon("Lance", isEvolution: true);
            boltCard = make.Card(bolt);
            novaCard = make.Card(nova);
            power = make.Upgrade("Power", UpgradeKind.Damage, maxStacks: 5);
            haste = make.Upgrade("Haste", UpgradeKind.Cooldown, maxStacks: 3);
            mend = make.Upgrade("Mend", UpgradeKind.Heal);
            make.Pair(bolt, lance, power);
            pool = new List<UpgradeDefinition> { boltCard, novaCard, power, haste, mend };
        }

        [TearDown]
        public void TearDown() => make.DestroyAll();

        private static int CountOf(List<UpgradeOffer> list, OfferKind kind)
        {
            int n = 0;
            foreach (UpgradeOffer o in list) if (o.Kind == kind) n++;
            return n;
        }

        [Test]
        public void AddWeapon_SlotsFull_IsRefused()
        {
            var build = new RunBuild(1, 5, 5, 1f);
            Assert.IsTrue(build.AddWeapon(bolt));
            Assert.IsFalse(build.AddWeapon(nova));
            Assert.IsFalse(build.AddWeapon(bolt), "owned twice");
        }

        [Test]
        public void Candidates_FreshBuild_OffersNewWeaponsAndPassivesButNoFallbacks()
        {
            var build = new RunBuild(5, 5, 5, 1f);
            build.AddWeapon(bolt);
            build.Candidates(pool, offers);
            Assert.AreEqual(1, CountOf(offers, OfferKind.NewWeapon), "only Nova: Bolt is owned");
            Assert.AreEqual(1, CountOf(offers, OfferKind.WeaponLevel), "Bolt's next level");
            Assert.AreEqual(2, CountOf(offers, OfferKind.NewPassive));
            Assert.AreEqual(0, CountOf(offers, OfferKind.Fallback));
        }

        [Test]
        public void Candidates_WeaponSlotsFull_OffersNoNewWeapons()
        {
            var build = new RunBuild(1, 5, 5, 1f);
            build.AddWeapon(bolt);
            build.Candidates(pool, offers);
            Assert.AreEqual(0, CountOf(offers, OfferKind.NewWeapon));
        }

        [Test]
        public void Candidates_PassiveSlotsFull_OffersOnlyStacksOfOwnedPassives()
        {
            var build = new RunBuild(5, 1, 5, 1f);
            build.AddStack(power);
            build.Candidates(pool, offers);
            Assert.AreEqual(0, CountOf(offers, OfferKind.NewPassive));
            Assert.AreEqual(1, CountOf(offers, OfferKind.PassiveLevel));
        }

        [Test]
        public void PassiveCap_IsTheLowerOfItsOwnMaxAndTheBuildsCap()
        {
            var build = new RunBuild(5, 5, 4, 1f);
            Assert.AreEqual(4, build.PassiveCap(power));
            Assert.AreEqual(3, build.PassiveCap(haste));
        }

        [Test]
        public void AddStack_Fallback_IsNotAPassive()
        {
            var build = new RunBuild(5, 5, 5, 1f);
            Assert.IsFalse(build.AddStack(mend));
        }

        [Test]
        public void Fallbacks_ListsOnlyHealAndGold()
        {
            var build = new RunBuild(5, 5, 5, 1f);
            build.Fallbacks(pool, offers);
            Assert.AreEqual(1, offers.Count);
            Assert.AreSame(mend, offers[0].Upgrade);
        }

        [Test]
        public void IsReadyToEvolve_NeedsTopLevelAndThePartner()
        {
            var build = new RunBuild(5, 5, 5, 1f);
            build.AddWeapon(bolt);
            while (build.LevelWeapon(bolt)) { }
            Assert.IsFalse(build.IsReadyToEvolve(bolt), "no partner yet");
            build.AddStack(power);
            Assert.IsTrue(build.IsReadyToEvolve(bolt));
        }

        [Test]
        public void Evolve_ReplacesTheWeaponInItsSlotAndHidesItsCard()
        {
            var build = new RunBuild(5, 5, 5, 1f);
            build.AddWeapon(bolt);
            while (build.LevelWeapon(bolt)) { }
            build.AddStack(power);
            build.ReadyEvolutions(offers);
            Assert.AreEqual(1, offers.Count);
            Assert.IsTrue(build.Apply(offers[0]));
            Assert.IsFalse(build.HasWeapon(bolt));
            Assert.IsTrue(build.HasWeapon(lance));
            Assert.AreEqual(1, build.Weapons.Count);

            build.Candidates(pool, offers);
            foreach (UpgradeOffer o in offers) Assert.AreNotSame(bolt, o.Weapon, "the evolved weapon's card never returns");
        }

        [Test]
        public void Upgradables_EvolvedWeapon_HasNoLevels()
        {
            var build = new RunBuild(5, 5, 5, 1f);
            build.AddWeapon(lance);
            build.Upgradables(offers);
            Assert.AreEqual(0, CountOf(offers, OfferKind.WeaponLevel));
        }

        [Test]
        public void EvolveNow_SkipsTheLevelAndPartnerButNeedsAnEvolution()
        {
            var build = new RunBuild(5, 5, 5, 1f);
            build.AddWeapon(bolt);
            build.AddWeapon(nova);
            Assert.IsFalse(build.IsReadyToEvolve(bolt), "level 1, no partner");
            Assert.IsTrue(build.EvolveNow(bolt));
            Assert.AreSame(lance, build.Weapons[0], "same slot");
            Assert.AreEqual(1, build.LevelOf(lance));
            Assert.IsFalse(build.EvolveNow(nova), "Nova has no evolution");
            Assert.IsFalse(build.EvolveNow(lance), "an evolution never evolves again");
        }

        [Test]
        public void RemoveWeapon_FreesItsSlotAndItCanComeBack()
        {
            var build = new RunBuild(1, 5, 5, 1f);
            build.AddWeapon(bolt);
            Assert.IsTrue(build.RemoveWeapon(bolt));
            Assert.IsFalse(build.HasWeapon(bolt));
            Assert.IsFalse(build.RemoveWeapon(bolt), "not owned");
            Assert.IsTrue(build.AddWeapon(nova), "the slot is free");
            Assert.AreEqual(1, build.LevelOf(nova));
        }

        [Test]
        public void RemoveStack_TakesOneStackAndTheLastFreesTheSlot()
        {
            var build = new RunBuild(5, 1, 5, 1f);
            build.AddStack(power);
            build.AddStack(power);
            Assert.IsTrue(build.RemoveStack(power));
            Assert.AreEqual(1, build.StacksOf(power));
            Assert.IsTrue(build.RemoveStack(power));
            Assert.AreEqual(0, build.StacksOf(power));
            Assert.IsFalse(build.PassiveSlotsFull);
            Assert.IsFalse(build.RemoveStack(power), "not owned");
            Assert.IsTrue(build.AddStack(haste), "the slot is free");
        }

        [Test]
        public void WeaponLevel_UsesTheBuildsWeaponLevelWeight()
        {
            var build = new RunBuild(5, 5, 5, 1.3f);
            build.AddWeapon(bolt);
            build.Upgradables(offers);
            Assert.AreEqual(1.3f, offers[0].Weight, 1e-6f);
        }

        [Test]
        public void Banish_NewWeaponCard_NeverOffersThatWeaponAgain()
        {
            var build = new RunBuild(5, 5, 5, 1f);
            build.AddWeapon(bolt);
            Assert.IsTrue(build.Banish(new UpgradeOffer(OfferKind.NewWeapon, novaCard, nova, 1, 5, 1f)));
            build.Candidates(pool, offers);
            Assert.AreEqual(0, CountOf(offers, OfferKind.NewWeapon), "Nova is banished, Bolt is owned");
        }

        [Test]
        public void Banish_OwnedPassive_LeavesItsLevelsOutOfCardsAndChests()
        {
            var build = new RunBuild(5, 5, 5, 1f);
            build.AddWeapon(bolt);
            build.AddStack(power);
            build.Banish(new UpgradeOffer(OfferKind.PassiveLevel, power, null, 2, 5, 1f));
            build.Upgradables(offers);
            Assert.AreEqual(0, CountOf(offers, OfferKind.PassiveLevel));
            Assert.AreEqual(1, build.StacksOf(power), "it keeps its slot and level");
        }

        [Test]
        public void Banish_FallbackOrEvolution_IsRefused()
        {
            var build = new RunBuild(5, 5, 5, 1f);
            Assert.IsFalse(build.Banish(new UpgradeOffer(OfferKind.Fallback, mend, null, 1, 1, 1f)));
            Assert.IsFalse(build.Banish(new UpgradeOffer(OfferKind.Evolution, null, lance, 1, 1, 1f, bolt)));
            Assert.AreEqual(0, build.BanishedCount);
        }
    }
}
