using Hordebreak.Core;
using NUnit.Framework;

namespace Hordebreak.Tests.EditMode
{
    public class MetaShopTests
    {
        // GDD Meta_Upgrades: Might, +5% damage, 5 levels, first price 100.
        private const string Might = "Might";
        private const int MightPrice = 100;
        private const int MightLevels = 5;

        [Test]
        public void PriceOf_LevelThree_IsThreeTimesTheFirstPrice()
        {
            Assert.AreEqual(300, MetaShop.PriceOf(MightPrice, 3));
        }

        [Test]
        public void FullCost_MatchesTheGddTable()
        {
            Assert.AreEqual(1500, MetaShop.FullCost(100, 5), "Might");
            Assert.AreEqual(900, MetaShop.FullCost(150, 3), "Armour");
            Assert.AreEqual(1000, MetaShop.FullCost(1000, 1), "Second wind");
        }

        [Test]
        public void TryBuy_EnoughGold_RaisesTheLevelAndSpendsTheGold()
        {
            var save = new SaveData { gold = 350 };
            Assert.IsTrue(MetaShop.TryBuy(save, Might, MightPrice, MightLevels));
            Assert.IsTrue(MetaShop.TryBuy(save, Might, MightPrice, MightLevels));
            Assert.AreEqual(2, save.ShopLevelOf(Might));
            Assert.AreEqual(50, save.gold, "100 + 200 spent");
            Assert.AreEqual(300, save.FindShop(Might).spent);
        }

        [Test]
        public void TryBuy_TooLittleGold_ChangesNothing()
        {
            var save = new SaveData { gold = 99 };
            Assert.IsFalse(MetaShop.TryBuy(save, Might, MightPrice, MightLevels));
            Assert.AreEqual(0, save.ShopLevelOf(Might));
            Assert.AreEqual(99, save.gold);
        }

        [Test]
        public void TryBuy_TopLevel_IsRefusedAndNextPriceIsMinusOne()
        {
            var save = new SaveData { gold = 10000 };
            for (int i = 0; i < MightLevels; i++) Assert.IsTrue(MetaShop.TryBuy(save, Might, MightPrice, MightLevels));
            Assert.IsFalse(MetaShop.TryBuy(save, Might, MightPrice, MightLevels));
            Assert.AreEqual(-1, MetaShop.NextPrice(save, Might, MightPrice, MightLevels));
            Assert.AreEqual(10000 - 1500, save.gold);
        }

        [Test]
        public void RefundAll_ReturnsEverythingSpentAndClearsTheLevels()
        {
            var save = new SaveData { gold = 1000 };
            MetaShop.TryBuy(save, Might, MightPrice, MightLevels);
            MetaShop.TryBuy(save, "Magnet", 60, 3);
            int refunded = MetaShop.RefundAll(save);
            Assert.AreEqual(160, refunded);
            Assert.AreEqual(1000, save.gold);
            Assert.AreEqual(0, save.ShopLevelOf(Might));
        }

        [Test]
        public void EndOfRunGold_WinningRun_MatchesTheGddExample()
        {
            // GDD: about 3,000 kills / 20 + 5 x 10 minutes + 50 for a win = 250.
            Assert.AreEqual(250, MetaShop.EndOfRunGold(3000, 600f, true, 20, 5, 50));
        }

        [Test]
        public void EndOfRunGold_LossAtSixMinutes_CountsWholeMinutesOnly()
        {
            Assert.AreEqual(1200 / 20 + 5 * 6, MetaShop.EndOfRunGold(1200, 389f, false, 20, 5, 50));
        }

        [Test]
        public void WithGreed_TenPercent_RoundsToTheNearestCoin()
        {
            Assert.AreEqual(110, MetaShop.WithGreed(100, 10f));
            Assert.AreEqual(17, MetaShop.WithGreed(15, 10f), "16.5 rounds up");
            Assert.AreEqual(0, MetaShop.WithGreed(0, 50f));
        }

        [Test]
        public void MetaBonuses_Add_SumsEachStat()
        {
            var bonuses = new MetaBonuses();
            bonuses.Add(MetaStat.Might, 10f);
            bonuses.Add(MetaStat.Armour, 2f);
            bonuses.Add(MetaStat.Reroll, 2f);
            bonuses.Add(MetaStat.SecondWind, 1f);
            Assert.AreEqual(10f, bonuses.DamagePercent);
            Assert.AreEqual(2f, bonuses.Armour);
            Assert.AreEqual(2, bonuses.Rerolls);
            Assert.AreEqual(1, bonuses.Revives);
        }
    }
}
