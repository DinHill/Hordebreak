using System;
using System.Collections.Generic;
using Hordebreak.Core;
using Hordebreak.Data;
using NUnit.Framework;

namespace Hordebreak.Tests.EditMode
{
    /// <summary>The Graveyard keepers' rules (GDD: "Graveyard keepers", Acceptance criteria).</summary>
    public class KeeperRulesTests
    {
        private const int Seeds = 200;
        // The run length (Run_Globals) and the latest a trial may end (GDD: Formulas, Latest end).
        private const float RunLength = 600f;
        private const float LatestEnd = 585f;

        private static readonly KeeperTimings Timings = KeeperTimings.Default;
        private static readonly KeeperCurseEntry[] Curses = KeeperRules.DefaultCurses;
        private static readonly KeeperRewardEntry[] Rewards = KeeperRules.DefaultRewards;

        private static readonly KeeperContext Everything = new KeeperContext
        {
            WeaponCount = 3, CanLevelWeapon = true, CanStackPassive = true, CanEvolve = true, HasBreak = true, HasChests = true
        };

        private BuildFixtures make;
        private WeaponDefinition bolt, lance, axe;
        private UpgradeDefinition power;
        private readonly List<UpgradeOffer> scratch = new List<UpgradeOffer>();
        private readonly List<UpgradeOffer> items = new List<UpgradeOffer>();

        [SetUp]
        public void SetUp()
        {
            make = new BuildFixtures();
            var twoSteps = new List<WeaponLevelStep> { new WeaponLevelStep(), new WeaponLevelStep() };
            bolt = make.Weapon("Bolt");
            lance = make.Weapon("Lance", isEvolution: true);
            axe = make.Weapon("Axe", twoSteps);
            power = make.Upgrade("Power", UpgradeKind.Damage, maxStacks: 5);
            make.Pair(bolt, lance, power);
            scratch.Clear();
            items.Clear();
        }

        /// <summary>A build that owns Bolt at its top level (its partner passive owned too: ready to evolve).</summary>
        private RunBuild ReadyBuild()
        {
            var build = new RunBuild(5, 5, 5, 1f);
            build.AddWeapon(bolt);
            while (build.LevelWeapon(bolt)) { }
            build.AddStack(power);
            return build;
        }

        [TearDown]
        public void TearDown() => make.DestroyAll();

        // ---- Schedule ----

        [Test]
        public void Schedule_SameSeed_SameTimes()
        {
            KeeperSchedule a = KeeperSchedule.Roll(new Random(42), Timings), b = KeeperSchedule.Roll(new Random(42), Timings);

            Assert.AreEqual(3, a.Count);
            for (int k = 0; k < a.Count; k++) Assert.AreEqual(a.TimeOf(k), b.TimeOf(k), 1e-5f);
        }

        [Test]
        public void Schedule_EachKeeperRisesInsideItsWindow()
        {
            for (int seed = 0; seed < Seeds; seed++)
            {
                KeeperSchedule schedule = KeeperSchedule.Roll(new Random(seed), Timings);
                for (int k = 0; k < schedule.Count; k++)
                {
                    Assert.GreaterOrEqual(schedule.TimeOf(k), Timings.WindowStarts[k]);
                    Assert.LessOrEqual(schedule.TimeOf(k), Timings.WindowEnd(k));
                }
            }
        }

        [Test]
        public void Schedule_WorstCase_NeverTwoAtOnceAndEveryTrialEndsBy945()
        {
            // The longest a keeper can stay up: it waits out its whole wait, then the heavy trial runs to the end.
            float longest = Timings.WaitTime + Timings.HeavyTrialTime;
            for (int seed = 0; seed < Seeds; seed++)
            {
                KeeperSchedule schedule = KeeperSchedule.Roll(new Random(seed), Timings);
                float gone = 0f;
                for (int k = 0; k < schedule.Count; k++)
                {
                    float rise = schedule.RiseTime(k, gone);
                    Assert.GreaterOrEqual(rise, gone, "a keeper never rises while the last is up");
                    gone = rise + longest;
                    Assert.LessOrEqual(gone, LatestEnd + 1e-3f, $"seed {seed}, keeper {k}");
                }
                Assert.Less(gone, RunLength, "the win never cuts a trial short");
            }
        }

        [Test]
        public void RiseTime_PreviousStillUp_WaitsForIt()
        {
            var schedule = new KeeperSchedule(100f, 250f);

            Assert.AreEqual(250f, schedule.RiseTime(1, 200f));
            Assert.AreEqual(280f, schedule.RiseTime(1, 280f));
        }

        // ---- Ring and grace ----

        private static KeeperTrial Trial(float duration = 45f) =>
            new KeeperTrial(default, duration, Timings.RingRadius, Timings.GraceTime);

        [Test]
        public void Trial_InsideTheRing_PassesWhenTheTimerEnds()
        {
            KeeperTrial trial = Trial(10f);
            for (int i = 0; i < 9; i++) Assert.AreEqual(TrialState.Running, trial.Tick(1f, 2f, false));

            Assert.AreEqual(TrialState.Passed, trial.Tick(1f, 2f, false));
            Assert.AreEqual(0f, trial.Remaining);
        }

        [Test]
        public void Trial_OutsideLongerThanTheGrace_Breaks()
        {
            KeeperTrial trial = Trial();
            trial.Tick(1f, 7f, false);
            Assert.AreEqual(TrialState.Running, trial.State, "1 s outside is inside the 1.5 s grace");

            Assert.AreEqual(TrialState.Broken, trial.Tick(1f, 7f, false));
        }

        [Test]
        public void Trial_BackInsideInTime_KeepsGoingAndTheGraceResets()
        {
            KeeperTrial trial = Trial();
            trial.Tick(1.4f, 6.5f, false);
            trial.Tick(0.1f, 3f, false);
            Assert.AreEqual(0f, trial.Outside);
            trial.Tick(1.4f, 6.5f, false);

            Assert.AreEqual(TrialState.Running, trial.State);
        }

        [Test]
        public void Trial_OnTheRingEdge_CountsAsInside()
        {
            KeeperTrial trial = Trial();
            trial.Tick(5f, Timings.RingRadius, false);

            Assert.AreEqual(TrialState.Running, trial.State);
            Assert.IsFalse(trial.IsOutside);
        }

        [Test]
        public void Trial_Over_LaterTicksChangeNothing()
        {
            KeeperTrial trial = Trial(1f);
            trial.Tick(2f, 0f, false);
            trial.Tick(5f, 50f, true);

            Assert.AreEqual(TrialState.Passed, trial.State);
            Assert.IsFalse(trial.Bonus, "the bonus is only marked while the trial runs");
        }

        // ---- Pay and bonus ----

        [Test]
        public void Trial_WeatherOrBossAtAnyMoment_MarksTheBonus()
        {
            KeeperTrial trial = Trial(10f);
            trial.Tick(1f, 0f, false);
            trial.Tick(1f, 0f, true);
            for (int i = 0; i < 8; i++) trial.Tick(1f, 0f, false);

            Assert.AreEqual(TrialState.Passed, trial.State);
            Assert.IsTrue(trial.Bonus);
        }

        [Test]
        public void Trial_NoOverlap_NoBonus()
        {
            KeeperTrial trial = Trial(2f);
            trial.Tick(2f, 0f, false);

            Assert.IsFalse(trial.Bonus);
        }

        [Test]
        public void Trial_Broken_NeverPasses()
        {
            KeeperTrial trial = Trial(2f);
            trial.Tick(1.9f, 100f, true);
            trial.Tick(1f, 0f, false);
            trial.Pass();

            Assert.AreEqual(TrialState.Broken, trial.State);
        }

        [Test]
        public void Gold_TwentyPlusTenPerWholeMinute()
        {
            Assert.AreEqual(20, KeeperRules.Gold(20, 10, 59.9f));
            Assert.AreEqual(60, KeeperRules.Gold(20, 10, 240f));
            Assert.AreEqual(110, KeeperRules.Gold(20, 10, 585f));
        }

        [Test]
        public void PayItem_WeaponLevel_LevelsAnOwnedWeapon()
        {
            var build = new RunBuild(5, 5, 5, 1f);
            build.AddWeapon(axe);
            build.AddStack(power);

            Assert.IsTrue(KeeperRules.PayItem(build, KeeperReward.WeaponLevel, new Random(1), scratch, items));
            Assert.AreEqual(1, items.Count);
            Assert.AreEqual(axe, items[0].Weapon);
            Assert.AreEqual(2, build.LevelOf(axe));
        }

        [Test]
        public void PayItem_PassiveStack_StacksAnOwnedPassive()
        {
            var build = new RunBuild(5, 5, 5, 1f);
            build.AddWeapon(axe);
            build.AddStack(power);

            Assert.IsTrue(KeeperRules.PayItem(build, KeeperReward.PassiveStack, new Random(1), scratch, items));
            Assert.AreEqual(power, items[0].Upgrade);
            Assert.AreEqual(2, build.StacksOf(power));
        }

        [Test]
        public void PayItem_NothingLeftToLevel_IsUnpayable()
        {
            var build = new RunBuild(5, 5, 5, 1f);
            build.AddWeapon(bolt);
            while (build.LevelWeapon(bolt)) { }

            Assert.IsFalse(KeeperRules.PayItem(build, KeeperReward.WeaponLevel, new Random(1), scratch, items));
            Assert.AreEqual(0, items.Count);
        }

        [Test]
        public void PayItem_EarlyEvolution_EvolvesTheReadyWeapon()
        {
            RunBuild build = ReadyBuild();

            Assert.IsTrue(KeeperRules.PayItem(build, KeeperReward.EarlyEvolution, new Random(1), scratch, items));
            Assert.AreEqual(OfferKind.Evolution, items[0].Kind);
            Assert.IsTrue(build.HasWeapon(lance));
        }

        [Test]
        public void PayBonus_NothingToUpgrade_IsFalse()
        {
            var build = new RunBuild(5, 5, 5, 1f);
            build.AddWeapon(bolt);
            while (build.LevelWeapon(bolt)) { }

            Assert.IsFalse(KeeperRules.PayBonus(build, new Random(3), scratch, items));
        }

        // ---- Draw ----

        [Test]
        public void Draw_EachTierDrawsItsOwnCurseAndReward()
        {
            for (int seed = 0; seed < Seeds; seed++)
            {
                var random = new Random(seed);
                KeeperDeal light = KeeperRules.Draw(DealTier.Light, Curses, Rewards, Everything, 0, random);
                KeeperDeal heavy = KeeperRules.Draw(DealTier.Heavy, Curses, Rewards, Everything, 0, random);

                Assert.IsTrue(light.IsValid && heavy.IsValid);
                Assert.AreEqual(DealTier.Light, light.Curse.Tier);
                Assert.AreEqual(DealTier.Light, light.Reward.Tier);
                Assert.AreEqual(DealTier.Heavy, heavy.Curse.Tier);
                Assert.AreEqual(DealTier.Heavy, heavy.Reward.Tier);
            }
        }

        [Test]
        public void Draw_SameSeed_SameDeal()
        {
            KeeperDeal a = KeeperRules.Draw(DealTier.Heavy, Curses, Rewards, Everything, 0, new Random(9));
            KeeperDeal b = KeeperRules.Draw(DealTier.Heavy, Curses, Rewards, Everything, 0, new Random(9));

            Assert.AreEqual(a.Curse.Curse, b.Curse.Curse);
            Assert.AreEqual(a.Reward.Reward, b.Reward.Reward);
        }

        [Test]
        public void Draw_NoWeaponReady_NeverOffersEarlyEvolution()
        {
            KeeperContext context = Everything;
            context.CanEvolve = false;
            for (int seed = 0; seed < Seeds; seed++)
            {
                KeeperDeal heavy = KeeperRules.Draw(DealTier.Heavy, Curses, Rewards, context, 0, new Random(seed));
                Assert.AreNotEqual(KeeperReward.EarlyEvolution, heavy.Reward.Reward);
            }
        }

        [Test]
        public void Draw_OneWeapon_NeverSilences()
        {
            KeeperContext context = Everything;
            context.WeaponCount = 1;
            for (int seed = 0; seed < Seeds; seed++)
            {
                KeeperDeal heavy = KeeperRules.Draw(DealTier.Heavy, Curses, Rewards, context, 0, new Random(seed));
                Assert.AreNotEqual(KeeperCurse.Silenced, heavy.Curse.Curse);
            }
        }

        [Test]
        public void Draw_NoBreakNoChests_NeverSealsOrPaysThem()
        {
            KeeperContext context = Everything;
            context.HasBreak = false;
            context.HasChests = false;
            for (int seed = 0; seed < Seeds; seed++)
            {
                KeeperDeal heavy = KeeperRules.Draw(DealTier.Heavy, Curses, Rewards, context, 0, new Random(seed));
                Assert.AreNotEqual(KeeperCurse.SealedBreak, heavy.Curse.Curse);
                Assert.AreNotEqual(KeeperReward.FullBreak, heavy.Reward.Reward);
                Assert.AreNotEqual(KeeperReward.BossChest, heavy.Reward.Reward);
            }
        }

        [Test]
        public void Draw_CurseTaken_NotDrawnAgainWhileAnotherCanBe()
        {
            int taken = KeeperRules.Mark(0, KeeperCurse.QuickenedDead);
            taken = KeeperRules.Mark(taken, KeeperCurse.FrailFlesh);
            for (int seed = 0; seed < Seeds; seed++)
            {
                KeeperDeal light = KeeperRules.Draw(DealTier.Light, Curses, Rewards, Everything, taken, new Random(seed));
                Assert.AreNotEqual(KeeperCurse.QuickenedDead, light.Curse.Curse);
                Assert.AreNotEqual(KeeperCurse.FrailFlesh, light.Curse.Curse);
            }
        }

        [Test]
        public void Draw_EveryLightCurseTaken_DrawsATakenOne()
        {
            int taken = 0;
            foreach (KeeperCurseEntry c in Curses) taken = KeeperRules.Mark(taken, c.Curse);

            KeeperDeal light = KeeperRules.Draw(DealTier.Light, Curses, Rewards, Everything, taken, new Random(1));

            Assert.IsTrue(light.IsValid);
            Assert.AreEqual(DealTier.Light, light.Curse.Tier);
        }

        [Test]
        public void ContextOf_ReadsTheBuild()
        {
            RunBuild build = ReadyBuild();

            KeeperContext context = KeeperRules.ContextOf(build, true, false, scratch);

            Assert.AreEqual(1, context.WeaponCount);
            Assert.IsFalse(context.CanLevelWeapon, "Bolt is at its top level");
            Assert.IsTrue(context.CanStackPassive);
            Assert.IsTrue(context.CanEvolve);
            Assert.IsTrue(context.HasBreak);
            Assert.IsFalse(context.HasChests);
        }

        // ---- Curses ----

        [Test]
        public void Effects_NoCurse_IsNeutral()
        {
            KeeperCurseEffects e = KeeperRules.Effects(default);

            AssertNeutral(e);
        }

        [Test]
        public void Effects_EachCurse_ChangesOnlyItsOwnNumber()
        {
            Assert.AreEqual(1.15f, Effect(KeeperCurse.QuickenedDead).EnemySpeed, 1e-5f);
            Assert.AreEqual(1.3f, Effect(KeeperCurse.HardenedDead).EnemyToughness, 1e-5f);
            Assert.AreEqual(1.25f, Effect(KeeperCurse.FrailFlesh).DamageTaken, 1e-5f);
            Assert.AreEqual(0f, Effect(KeeperCurse.Bloodless).Healing, 1e-5f);
            Assert.AreEqual(0.7f, Effect(KeeperCurse.DimLantern).PickupRadius, 1e-5f);
            Assert.AreEqual(1.3f, Effect(KeeperCurse.Hunted).EnemySpeed, 1e-5f);
            Assert.AreEqual(1.6f, Effect(KeeperCurse.IronDead).EnemyToughness, 1e-5f);
            Assert.AreEqual(2f, Effect(KeeperCurse.Swarm).SpawnRate, 1e-5f);
            Assert.IsTrue(Effect(KeeperCurse.SealedBreak).BreakSealed);
            Assert.IsTrue(Effect(KeeperCurse.Silenced).Silence);
            AssertNeutral(Effect(KeeperCurse.Hounds));
            Assert.AreEqual(8, KeeperRules.Followers(Entry(KeeperCurse.Hounds)));

            KeeperCurseEffects quick = Effect(KeeperCurse.QuickenedDead);
            quick.EnemySpeed = 1f;
            AssertNeutral(quick);
        }

        [Test]
        public void CursedHit_FrailFlesh_AppliesBeforeArmourWithAFloorOfOne()
        {
            Assert.AreEqual(12.5f, KeeperRules.CursedHit(10f, 1.25f, 0f), 1e-5f);
            Assert.AreEqual(10.5f, KeeperRules.CursedHit(10f, 1.25f, 2f), 1e-5f);
            Assert.AreEqual(1f, KeeperRules.CursedHit(2f, 1.25f, 5f), 1e-5f);
        }

        [Test]
        public void SilenceTarget_HighestLevel_FirstSlotOnATie()
        {
            Assert.AreEqual(1, KeeperRules.SilenceTarget(new[] { 2, 4, 3 }));
            Assert.AreEqual(0, KeeperRules.SilenceTarget(new[] { 3, 3, 1 }));
            Assert.AreEqual(-1, KeeperRules.SilenceTarget(new[] { 5 }));
        }

        [Test]
        public void Describe_EveryCurseAndReward_HasText()
        {
            foreach (KeeperCurseEntry c in Curses)
            {
                Assert.IsNotEmpty(KeeperRules.Describe(c), c.Curse.ToString());
                Assert.IsNotEmpty(KeeperRules.NameOf(c.Curse), c.Curse.ToString());
            }
            foreach (KeeperRewardEntry r in Rewards) Assert.IsNotEmpty(KeeperRules.Describe(r, 60), r.Reward.ToString());
            Assert.AreEqual("Enemies move 15% faster", KeeperRules.Describe(Entry(KeeperCurse.QuickenedDead)));
        }

        private static KeeperCurseEntry Entry(KeeperCurse curse) => Array.Find(Curses, c => c.Curse == curse);

        private static KeeperCurseEffects Effect(KeeperCurse curse) => KeeperRules.Effects(Entry(curse));

        private static void AssertNeutral(KeeperCurseEffects e)
        {
            Assert.AreEqual(1f, e.EnemySpeed);
            Assert.AreEqual(1f, e.EnemyToughness);
            Assert.AreEqual(1f, e.DamageTaken);
            Assert.AreEqual(1f, e.Healing);
            Assert.AreEqual(1f, e.PickupRadius);
            Assert.AreEqual(1f, e.SpawnRate);
            Assert.IsFalse(e.BreakSealed);
            Assert.IsFalse(e.Silence);
        }

        // ---- Endless mode (GDD 1.19) ----

        [Test]
        public void ScheduleEndless_MainRunTimesMatchTheMainRoll()
        {
            KeeperSchedule main = KeeperSchedule.Roll(new Random(42), Timings);
            KeeperSchedule endless = KeeperSchedule.Roll(new Random(42), Timings, EndlessTimings.Default);

            Assert.AreEqual(main.Count + 2, endless.Count, "one keeper for each of the two loops before the Sexton");
            for (int k = 0; k < main.Count; k++) Assert.AreEqual(main.TimeOf(k), endless.TimeOf(k), 1e-5f);
        }

        [Test]
        public void ScheduleEndless_OneKeeperPerLoop_FromOneToThreeMinutesIn()
        {
            EndlessTimings endless = EndlessTimings.Default;
            for (int seed = 0; seed < Seeds; seed++)
            {
                KeeperSchedule schedule = KeeperSchedule.Roll(new Random(seed), Timings, endless);
                for (int n = 1; n <= 2; n++)
                {
                    float rise = schedule.TimeOf(Timings.WindowStarts.Length + n - 1);
                    float loopStart = EndlessLoop.StartOf(n, endless);
                    Assert.GreaterOrEqual(rise, loopStart + Timings.EndlessWindowStart);
                    Assert.LessOrEqual(rise, loopStart + Timings.EndlessWindowStart + Timings.EndlessWindowLength);
                    Assert.AreEqual(n, EndlessLoop.LoopOf(rise, endless), "the keeper rises inside its own loop");
                }
            }
        }

        [Test]
        public void ScheduleEndless_WorstCase_EveryTrialEndsBeforeTheSexton()
        {
            EndlessTimings endless = EndlessTimings.Default;
            float longest = Timings.WaitTime + Timings.HeavyTrialTime;
            for (int seed = 0; seed < Seeds; seed++)
            {
                KeeperSchedule schedule = KeeperSchedule.Roll(new Random(seed), Timings, endless);
                float gone = 0f;
                for (int k = 0; k < schedule.Count; k++) gone = schedule.RiseTime(k, gone) + longest;
                Assert.Less(gone, endless.SextonTime, $"seed {seed}");
            }
        }

        [Test]
        public void ScheduleEndless_SameSeed_SameKeepers()
        {
            KeeperSchedule a = KeeperSchedule.Roll(new Random(9), Timings, EndlessTimings.Default);
            KeeperSchedule b = KeeperSchedule.Roll(new Random(9), Timings, EndlessTimings.Default);

            for (int k = 0; k < a.Count; k++) Assert.AreEqual(a.TimeOf(k), b.TimeOf(k), 1e-5f);
        }
    }
}
