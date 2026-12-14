using System;
using System.Collections.Generic;
using Hordebreak.Core;
using NUnit.Framework;

namespace Hordebreak.Tests.EditMode
{
    public class WeatherScheduleTests
    {
        // The GDD's starting numbers (Weather tab of the balance sheet) and the stage run length (Run_Globals).
        private const float RunLength = 600f;
        private const int Seeds = 200;

        private static WeatherSchedule Rolled(int seed) =>
            WeatherSchedule.Roll(new Random(seed), WeatherTimings.Default, RunLength);

        /// <summary>One event from 100 s to 160 s at full strength, for the phase and ramp checks.</summary>
        private static WeatherSchedule Fixed() =>
            new WeatherSchedule(WeatherKind.Rain, WeatherTimings.Default, RunLength,
                new[] { new WeatherEvent { Start = 100f, Duration = 60f, Strength = 1f } });

        [Test]
        public void Roll_SameSeed_SameWeatherAndTimes()
        {
            WeatherSchedule a = Rolled(42), b = Rolled(42);

            Assert.AreEqual(a.Kind, b.Kind);
            Assert.AreEqual(a.RegularCount, b.RegularCount);
            for (int i = 0; i < a.RegularCount + 3; i++)
            {
                Assert.AreEqual(a.EventAt(i).Start, b.EventAt(i).Start, 1e-5f);
                Assert.AreEqual(a.EventAt(i).Duration, b.EventAt(i).Duration, 1e-5f);
            }
        }

        [Test]
        public void Roll_EveryKindCanRoll()
        {
            var seen = new HashSet<WeatherKind>();
            for (int seed = 0; seed < Seeds; seed++) seen.Add(Rolled(seed).Kind);

            foreach (WeatherKind kind in WeatherSchedule.Kinds) Assert.IsTrue(seen.Contains(kind), kind.ToString());
            Assert.IsFalse(seen.Contains(WeatherKind.None));
        }

        [Test]
        public void Roll_Forced_KeepsTheChosenKind()
        {
            WeatherSchedule schedule = WeatherSchedule.Roll(new Random(7), WeatherTimings.Default, RunLength, WeatherKind.Blizzard);

            Assert.AreEqual(WeatherKind.Blizzard, schedule.Kind);
        }

        [Test]
        public void Roll_ThreeEvents_EachStartsInsideItsWindowAndLastsSixtyToSeventyFive()
        {
            WeatherTimings t = WeatherTimings.Default;
            for (int seed = 0; seed < Seeds; seed++)
            {
                WeatherSchedule schedule = Rolled(seed);
                Assert.AreEqual(3, schedule.RegularCount);
                for (int k = 0; k < 3; k++)
                {
                    WeatherEvent e = schedule.EventAt(k);
                    Assert.GreaterOrEqual(e.Start, t.WindowStarts[k]);
                    Assert.LessOrEqual(e.Start, t.WindowStarts[k] + t.WindowLength);
                    Assert.GreaterOrEqual(e.Duration, t.MinDuration - 1e-4f);
                    Assert.LessOrEqual(e.Duration, t.MaxDuration + 1e-4f);
                }
            }
        }

        [Test]
        public void Roll_EveryEventEndsBeforeTheCalmBeforeDawn()
        {
            for (int seed = 0; seed < Seeds; seed++)
            {
                WeatherSchedule schedule = Rolled(seed);
                for (int k = 0; k < schedule.RegularCount; k++)
                    Assert.LessOrEqual(schedule.EventAt(k).End, RunLength - WeatherTimings.Default.CalmBeforeDawn + 1e-4f);
            }
        }

        [Test]
        public void Roll_EventsNeverOverlap()
        {
            for (int seed = 0; seed < Seeds; seed++)
            {
                WeatherSchedule schedule = Rolled(seed);
                for (int k = 1; k < schedule.RegularCount + 4; k++)
                    Assert.GreaterOrEqual(schedule.EventAt(k).Start, schedule.EventAt(k - 1).End);
            }
        }

        [Test]
        public void Roll_StrengthsRiseThroughTheNight()
        {
            WeatherSchedule schedule = Rolled(3);

            Assert.AreEqual(0.7f, schedule.EventAt(0).Strength, 1e-5f);
            Assert.AreEqual(0.85f, schedule.EventAt(1).Strength, 1e-5f);
            Assert.AreEqual(1f, schedule.EventAt(2).Strength, 1e-5f);
            Assert.AreEqual(1f, schedule.EventAt(3).Strength, 1e-5f); // the first endless event
        }

        [Test]
        public void Roll_EndlessRun_HasNoRegularEvents()
        {
            WeatherSchedule schedule = WeatherSchedule.Roll(new Random(1), WeatherTimings.Default, 0f);

            Assert.AreEqual(0, schedule.RegularCount);
            Assert.AreEqual(120f, schedule.EventAt(0).Start, 1e-4f);
        }

        [Test]
        public void Sample_BeforeTheWarning_IsClear()
        {
            WeatherSample s = Fixed().Sample(80f);

            Assert.AreEqual(WeatherPhase.Clear, s.Phase);
            Assert.AreEqual(20f, s.SecondsToNext, 1e-4f);
            Assert.AreEqual(0f, s.Intensity);
        }

        [Test]
        public void Sample_FifteenSecondsAhead_StartsTheWarning()
        {
            WeatherSchedule schedule = Fixed();

            Assert.AreEqual(WeatherPhase.Clear, schedule.Sample(84.9f).Phase);
            WeatherSample s = schedule.Sample(85f);
            Assert.AreEqual(WeatherPhase.Warning, s.Phase);
            Assert.AreEqual(0, s.EventIndex);
            Assert.AreEqual(0f, s.WarningProgress, 1e-4f);
            Assert.AreEqual(0.5f, schedule.Sample(92.5f).WarningProgress, 1e-4f);
        }

        [Test]
        public void Sample_RampsInOverThreeSeconds()
        {
            WeatherSchedule schedule = Fixed();

            Assert.AreEqual(WeatherPhase.Active, schedule.Sample(100f).Phase);
            Assert.AreEqual(0f, schedule.Sample(100f).Intensity, 1e-4f);
            Assert.AreEqual(0.5f, schedule.Sample(101.5f).Intensity, 1e-4f);
            Assert.AreEqual(1f, schedule.Sample(103f).Intensity, 1e-4f);
            Assert.AreEqual(1f, schedule.Sample(130f).Intensity, 1e-4f);
        }

        [Test]
        public void Sample_RampsOutOverTheLastThreeSeconds()
        {
            WeatherSchedule schedule = Fixed();

            Assert.AreEqual(0.5f, schedule.Sample(158.5f).Intensity, 1e-4f);
            WeatherSample after = schedule.Sample(160f);
            Assert.AreNotEqual(WeatherPhase.Active, after.Phase);
            Assert.AreEqual(0f, after.Intensity);
        }

        [Test]
        public void Sample_IntensityIsStrengthTimesRamp()
        {
            var schedule = new WeatherSchedule(WeatherKind.Fog, WeatherTimings.Default, RunLength,
                new[] { new WeatherEvent { Start = 100f, Duration = 60f, Strength = 0.7f } });

            Assert.AreEqual(0.35f, schedule.Sample(101.5f).Intensity, 1e-4f);
            Assert.AreEqual(0.7f, schedule.Sample(120f).Intensity, 1e-4f);
        }

        [Test]
        public void Sample_NoWeather_IsAlwaysClear()
        {
            var schedule = new WeatherSchedule(WeatherKind.None, WeatherTimings.Default, RunLength, null);

            WeatherSample s = schedule.Sample(300f);
            Assert.AreEqual(WeatherPhase.Clear, s.Phase);
            Assert.AreEqual(-1, s.EventIndex);
        }

        [Test]
        public void EndlessGap_ShrinksByFifteenDownToFortyFive()
        {
            float[] expected = { 120f, 105f, 90f, 75f, 60f, 45f, 45f, 45f };
            for (int n = 0; n < expected.Length; n++)
                Assert.AreEqual(expected[n], WeatherSchedule.EndlessGap(120f, 15f, 45f, n), 1e-4f);
        }

        [Test]
        public void EndlessEvents_FollowTheRunLengthWithShrinkingGaps()
        {
            WeatherSchedule schedule = Fixed(); // one regular event, over at 160 s

            Assert.AreEqual(RunLength + 120f, schedule.EventAt(1).Start, 1e-3f);
            Assert.AreEqual(schedule.EventAt(1).End + 105f, schedule.EventAt(2).Start, 1e-3f);
            Assert.AreEqual(schedule.EventAt(2).End + 90f, schedule.EventAt(3).Start, 1e-3f);
            Assert.AreEqual(WeatherPhase.Active, schedule.Sample(schedule.EventAt(3).Start + 10f).Phase);
        }

        [Test]
        public void StartNextAt_BringsTheNextEventForward()
        {
            WeatherSchedule schedule = Fixed();

            schedule.StartNextAt(50f);

            Assert.AreEqual(50f, schedule.EventAt(0).Start, 1e-4f);
            Assert.AreEqual(60f, schedule.EventAt(0).Duration, 1e-4f);
            Assert.AreEqual(WeatherPhase.Active, schedule.Sample(55f).Phase);
        }

        [Test]
        public void StartNextAt_WhileActive_ChangesNothing()
        {
            WeatherSchedule schedule = Fixed();

            schedule.StartNextAt(120f);

            Assert.AreEqual(100f, schedule.EventAt(0).Start, 1e-4f);
        }

        /// <summary>Two events: 100 s to 160 s, then 300 s to 360 s, both at full strength.</summary>
        private static WeatherSchedule TwoEvents() =>
            new WeatherSchedule(WeatherKind.Rain, WeatherTimings.Default, RunLength, new[]
            {
                new WeatherEvent { Start = 100f, Duration = 60f, Strength = 1f },
                new WeatherEvent { Start = 300f, Duration = 60f, Strength = 0.7f }
            });

        [Test]
        public void HoldAt_BeforeAnEvent_StartsItNowAndKeepsItBlowing()
        {
            WeatherSchedule schedule = TwoEvents();

            schedule.HoldAt(40f);

            Assert.AreEqual(40f, schedule.EventAt(0).Start, 1e-4f);
            Assert.AreEqual(WeatherPhase.Active, schedule.Sample(40.5f).Phase);
            Assert.AreEqual(1f, schedule.Sample(1000f).Intensity, 1e-4f);
            Assert.AreEqual(0, schedule.Sample(1000f).EventIndex);
        }

        [Test]
        public void HoldAt_WhileBlowing_KeepsTheStartAndRaisesTheStrength()
        {
            WeatherSchedule schedule = TwoEvents();

            schedule.HoldAt(310f, 1f);

            Assert.AreEqual(300f, schedule.EventAt(1).Start, 1e-4f);
            Assert.AreEqual(1f, schedule.Sample(310f).Intensity, 1e-4f);
            Assert.AreEqual(WeatherPhase.Active, schedule.Sample(5000f).Phase);
        }

        [Test]
        public void EndAt_WhileBlowing_FadesOverTheRampFromWhereItStands()
        {
            WeatherSchedule schedule = TwoEvents(); // the default ramp is 3 s

            schedule.EndAt(120f, 60f);

            Assert.AreEqual(1f, schedule.Sample(120f).Intensity, 1e-4f);
            Assert.AreEqual(0.5f, schedule.Sample(121.5f).Intensity, 1e-4f);
            Assert.AreNotEqual(WeatherPhase.Active, schedule.Sample(123.1f).Phase);
        }

        [Test]
        public void EndAt_HalfwayUpTheRamp_FadesWithoutAJump()
        {
            WeatherSchedule schedule = TwoEvents();

            schedule.EndAt(101.5f, 60f); // 1.5 s into a 3 s ramp: intensity 0.5

            Assert.AreEqual(0.5f, schedule.Sample(101.5f).Intensity, 1e-4f);
            Assert.AreEqual(0f, schedule.Sample(103.01f).Intensity, 1e-4f);
        }

        [Test]
        public void EndAt_MovesTheNextEventPastTheCalm()
        {
            WeatherSchedule schedule = TwoEvents();
            schedule.HoldAt(120f);

            schedule.EndAt(280f, 60f); // the held event clears at 283 s

            Assert.AreEqual(343f, schedule.EventAt(1).Start, 1e-3f);
            Assert.AreEqual(60f, schedule.EventAt(1).Duration, 1e-4f);
            Assert.AreEqual(WeatherPhase.Clear, schedule.Sample(300f).Phase);
        }

        [Test]
        public void EndAt_DuringAWarning_CallsItOff()
        {
            WeatherSchedule schedule = TwoEvents();
            Assert.AreEqual(WeatherPhase.Warning, schedule.Sample(90f).Phase);

            schedule.EndAt(90f, 60f);

            Assert.AreEqual(150f, schedule.EventAt(0).Start, 1e-4f);
            Assert.AreEqual(WeatherPhase.Clear, schedule.Sample(90.1f).Phase);
        }

        [Test]
        public void EndAt_WithTheNextEventAlreadyFarOff_MovesNothing()
        {
            WeatherSchedule schedule = TwoEvents();

            schedule.EndAt(120f, 60f);

            Assert.AreEqual(300f, schedule.EventAt(1).Start, 1e-4f);
        }

        [Test]
        public void Ramp_ZeroLengthRamp_IsFullAtOnce()
        {
            Assert.AreEqual(1f, WeatherSchedule.Ramp(0f, 60f, 0f), 1e-5f);
            Assert.AreEqual(0f, WeatherSchedule.Ramp(60f, 60f, 3f), 1e-5f);
            Assert.AreEqual(0f, WeatherSchedule.Ramp(-1f, 60f, 3f), 1e-5f);
        }
    }
}
