using System.Collections.Generic;
using Hordebreak.Core;
using NUnit.Framework;

namespace Hordebreak.Tests.EditMode
{
    public class SaveCheatsTests
    {
        private static readonly List<string> Order = new List<string> { "Graveyard", "Drowned", "Ossuary" };

        [Test]
        public void AddGold_AddsAndNeverGoesBelowZeroOrOverflows()
        {
            var save = new SaveData { gold = 50 };
            SaveCheats.AddGold(save, 1000);
            Assert.AreEqual(1050, save.gold);
            SaveCheats.AddGold(save, -5000);
            Assert.AreEqual(0, save.gold);
            save.gold = int.MaxValue - 1;
            SaveCheats.AddGold(save, 10000);
            Assert.AreEqual(int.MaxValue, save.gold);
        }

        [Test]
        public void UnlockStages_OpensEveryStage_AndClearsAllButTheLast()
        {
            var save = new SaveData();
            SaveCheats.UnlockStages(save, Order);
            for (int i = 0; i < Order.Count; i++) Assert.IsTrue(save.IsUnlocked(Order, i), Order[i]);
            Assert.IsTrue(save.IsCleared("Drowned"));
            Assert.IsFalse(save.IsCleared("Ossuary"), "the last stage is left to win");
        }

        [Test]
        public void UnlockStages_KeepsBestTimes()
        {
            var save = new SaveData();
            save.RecordRun("Graveyard", 321f, won: false, gold: 0, kills: 0);
            SaveCheats.UnlockStages(save, Order);
            Assert.AreEqual(321f, save.BestSeconds("Graveyard"));
            Assert.AreEqual(1, save.Find("Graveyard").runs);
        }

        [Test]
        public void MeetGoal_MeetsEachKindOfHeroGoal()
        {
            var save = new SaveData();
            SaveCheats.MeetGoal(save, HeroGoal.DefeatBosses, 1, "Graveyard");
            SaveCheats.MeetGoal(save, HeroGoal.TotalKills, 1000, "Graveyard");
            SaveCheats.MeetGoal(save, HeroGoal.SurviveSeconds, 300, "Graveyard");
            Assert.IsTrue(HeroUnlocks.IsMet(HeroGoal.DefeatBosses, 1, save));
            Assert.IsTrue(HeroUnlocks.IsMet(HeroGoal.TotalKills, 1000, save));
            Assert.IsTrue(HeroUnlocks.IsMet(HeroGoal.SurviveSeconds, 300, save));
        }

        [Test]
        public void MeetGoal_NeverLowersProgress()
        {
            var save = new SaveData { bossKills = 7 };
            SaveCheats.MeetGoal(save, HeroGoal.DefeatBosses, 1, "Graveyard");
            Assert.AreEqual(7, save.bossKills);
        }

        [Test]
        public void MaxUpgrade_TopLevelForFree_AndRefundPaysTheFullCost()
        {
            var save = new SaveData { gold = 10 };
            SaveCheats.MaxUpgrade(save, "Might", 100, 5);
            Assert.AreEqual(5, save.ShopLevelOf("Might"));
            Assert.AreEqual(10, save.gold, "no gold taken");
            Assert.AreEqual(-1, MetaShop.NextPrice(save, "Might", 100, 5));
            Assert.AreEqual(1500, MetaShop.RefundAll(save));
        }

        [Test]
        public void ResetProgress_ClearsProgress_KeepsOptions()
        {
            var save = new SaveData { gold = 500, totalKills = 40, totalRuns = 3, bossKills = 2, hero = "Gravedigger" };
            save.RecordRun("Graveyard", 600f, won: true, gold: 0, kills: 0);
            SaveCheats.MaxUpgrade(save, "Might", 100, 5);
            save.settings.masterVolume = 0.3f;
            save.settings.keyBindings = "{}";

            SaveCheats.ResetProgress(save);

            Assert.AreEqual(0, save.gold);
            Assert.AreEqual(0, save.totalKills + save.totalRuns + save.bossKills);
            Assert.AreEqual("", save.hero);
            Assert.IsEmpty(save.stages);
            Assert.IsEmpty(save.shop);
            Assert.AreEqual(0.3f, save.settings.masterVolume);
            Assert.AreEqual("{}", save.settings.keyBindings);
        }
    }
}
