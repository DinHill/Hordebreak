using Hordebreak.Core;
using NUnit.Framework;

namespace Hordebreak.Tests.EditMode
{
    public class HeroUnlocksTests
    {
        [Test]
        public void IsMet_NoGoal_AlwaysOpen()
        {
            Assert.IsTrue(HeroUnlocks.IsMet(HeroGoal.None, 1, new SaveData()));
        }

        [Test]
        public void IsMet_DefeatABoss_OpensAfterTheFirstBossKill()
        {
            var save = new SaveData();
            Assert.IsFalse(HeroUnlocks.IsMet(HeroGoal.DefeatBosses, 1, save));
            save.bossKills = 1;
            Assert.IsTrue(HeroUnlocks.IsMet(HeroGoal.DefeatBosses, 1, save));
        }

        [Test]
        public void IsMet_SurviveFiveMinutes_ReadsTheLongestRunOnAnyStage()
        {
            var save = new SaveData();
            save.RecordRun("Graveyard", 250f, false, 0, 0);
            save.RecordRun("Drowned", 301f, false, 0, 0);
            Assert.AreEqual(301, HeroUnlocks.Progress(HeroGoal.SurviveSeconds, save));
            Assert.IsTrue(HeroUnlocks.IsMet(HeroGoal.SurviveSeconds, 300, save));
        }

        [Test]
        public void IsMet_TotalKills_CountsEveryRun()
        {
            var save = new SaveData();
            save.RecordRun("Graveyard", 100f, false, 0, 600);
            save.RecordRun("Graveyard", 100f, false, 0, 500);
            Assert.IsTrue(HeroUnlocks.IsMet(HeroGoal.TotalKills, 1000, save));
        }
    }
}
