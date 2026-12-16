using System;
using System.Collections.Generic;
using Hordebreak.Core;
using NUnit.Framework;

namespace Hordebreak.Tests.EditMode
{
    public class RunLogTests
    {
        private static RunLog NewLog() => new RunLog("Hunter", "Graveyard", "Fog", "2026-12-15T10:00:00", "0.1");

        private static void FinishLost(RunLog log, float seconds) =>
            log.Finish("Lost", seconds, 12, 800, 40, 0, null, null, true);

        [Test]
        public void Damage_AddsUpBySource()
        {
            RunLog log = NewLog();

            log.Damage(10f, 6f, "Shambler");
            log.Damage(20f, 6f, "Shambler");
            log.Damage(30f, 15f, "Brute");

            Assert.AreEqual(2, log.Data.DamageBySource.Count);
            Assert.AreEqual(12f, log.Data.DamageBySource[0].Total, 1e-4f);
            Assert.AreEqual(2, log.Data.DamageBySource[0].Hits);
            Assert.AreEqual("Brute", log.Data.DamageBySource[1].Source);
        }

        [Test]
        public void Damage_AddsUpByMinuteOfTheRunClock()
        {
            RunLog log = NewLog();

            log.Damage(30f, 5f, "Shambler");
            log.Damage(150f, 7f, "Runner"); // 2:30 is the third minute

            CollectionAssert.AreEqual(new[] { 5f, 0f, 7f }, log.Data.DamageByMinute);
        }

        [Test]
        public void Damage_IgnoresHitsOfNothing()
        {
            RunLog log = NewLog();

            log.Damage(10f, 0f, "Shambler");

            Assert.AreEqual(0, log.Data.DamageBySource.Count);
            Assert.AreEqual("", log.LastSource);
        }

        [Test]
        public void Finish_ALostRunNamesTheLastHitAsTheCauseOfDeath()
        {
            RunLog log = NewLog();
            log.Damage(100f, 6f, "Shambler");
            log.Damage(101f, 30f, "Warden");

            FinishLost(log, 101f);

            Assert.AreEqual("Warden", log.Data.CauseOfDeath);
        }

        [Test]
        public void Finish_AWonRunHasNoCauseOfDeath()
        {
            RunLog log = NewLog();
            log.Damage(100f, 6f, "Shambler");

            log.Finish("Won", 600f, 30, 4000, 200, 0, null, null, false);

            Assert.AreEqual("", log.Data.CauseOfDeath);
        }

        [Test]
        public void Finish_IgnoresNotesAfterTheEnd()
        {
            RunLog log = NewLog();
            FinishLost(log, 200f);

            log.LevelUp(201f, "Power", 2);
            log.Damage(201f, 6f, "Shambler");

            Assert.AreEqual(0, log.Data.LevelUps.Count);
            Assert.AreEqual(0, log.Data.DamageBySource.Count);
        }

        [Test]
        public void BreakGaps_CountFromTheBurstThatEmptiedTheMeter()
        {
            RunLog log = NewLog();
            log.BreakReady(40f);
            log.Burst(45f, 120);
            log.BreakReady(95f);
            log.Burst(100f, 200);
            log.BreakReady(130f);

            List<float> gaps = RunLog.BreakGaps(log.Data);

            CollectionAssert.AreEqual(new[] { 40f, 50f, 30f }, gaps);
            Assert.AreEqual(40f, RunLog.Mean(gaps), 1e-4f);
        }

        [Test]
        public void BossKillTimes_OnlyCountBossesThatFell()
        {
            RunLog log = NewLog();
            log.BossArrived(300f, "Warden");
            log.BossArrived(540f, "Warden");
            log.BossArrived(541f, "Warden");
            log.BossDefeated(360f, "Warden"); // the first still alive
            log.BossDefeated(600f, "Warden");

            List<float> times = RunLog.BossKillTimes(log.Data);

            CollectionAssert.AreEqual(new[] { 60f, 60f }, times);
            Assert.AreEqual(-1f, log.Data.Bosses[2].Defeated);
        }

        [Test]
        public void Keepers_RecordTheDealAndTheTrial()
        {
            RunLog log = NewLog();
            log.KeeperOffered(120f);
            log.KeeperTaken("Frail for Power");
            log.KeeperEnded(true);
            log.KeeperOffered(300f); // refused

            Assert.AreEqual(2, log.Data.Keepers.Count);
            Assert.AreEqual("Frail for Power", log.Data.Keepers[0].Deal);
            Assert.IsTrue(log.Data.Keepers[0].Passed);
            Assert.AreEqual("", log.Data.Keepers[1].Deal);
        }

        [Test]
        public void Json_RoundTripsTheRecord()
        {
            RunLog log = NewLog();
            log.LevelUp(20f, "Nova Ring", 1);
            log.BreakReady(40f);
            log.Damage(50f, 6f, "Shambler");
            log.Finish("Lost", 300f, 14, 900, 30, 0,
                new[] { new RunLogItem { Name = "Arc Bolt", Level = 4 } },
                new[] { new RunLogItem { Name = "Power", Level = 2 } }, true);

            RunLogData back = RunLog.FromJson(RunLog.ToJson(log.Data));

            Assert.AreEqual("Hunter", back.Hero);
            Assert.AreEqual("Nova Ring", back.LevelUps[0].Card);
            Assert.AreEqual(40f, back.BreakReady[0]);
            Assert.AreEqual("Shambler", back.CauseOfDeath);
            Assert.AreEqual(4, back.Weapons[0].Level);
            Assert.AreEqual("Power", back.Passives[0].Name);
        }

        [Test]
        public void FileName_SortsByTimeAndKeepsOnlySafeCharacters()
        {
            string name = RunLog.FileName(new DateTime(2026, 12, 15, 10, 4, 31), "Ashen Abbey", "The Hunter");

            Assert.AreEqual("2026-12-15_10-04-31_Ashen-Abbey_The-Hunter.json", name);
        }

        [Test]
        public void Summary_SaysTheResultBreakPaceAndWorstSource()
        {
            RunLog log = NewLog();
            log.BreakReady(40f);
            log.Burst(45f, 100);
            log.BreakReady(95f);
            log.Damage(100f, 30f, "Brute");
            log.Damage(101f, 6f, "Shambler");
            FinishLost(log, 372f);

            string summary = RunLog.Summary(log.Data);

            StringAssert.Contains("Lost at 6:12", summary);
            StringAssert.Contains("killed by Shambler", summary);
            StringAssert.Contains("Break ready 2x, every 45 s", summary);
            StringAssert.Contains("most damage from Brute (30)", summary);
        }
    }
}
