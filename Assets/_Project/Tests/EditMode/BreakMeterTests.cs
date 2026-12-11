using Hordebreak.Core;
using NUnit.Framework;

namespace Hordebreak.Tests.EditMode
{
    public class BreakMeterTests
    {
        // The GDD's starting numbers (Break tab of the balance sheet).
        private const float BasePoints = 30f, PerMinute = 35f, DrainDelay = 3f, DrainRate = 0.06f, SlowSeconds = 1.5f;

        private static BreakMeter NewMeter() => new BreakMeter(BasePoints, PerMinute, DrainDelay, DrainRate, SlowSeconds);

        private static BreakMeter FullMeter()
        {
            BreakMeter meter = NewMeter();
            meter.FillUp();
            return meter;
        }

        [Test]
        public void PointsNeeded_GrowsWithTheRunClock()
        {
            Assert.AreEqual(30f, BreakMeter.PointsNeeded(BasePoints, PerMinute, 0f), 1e-4f);
            Assert.AreEqual(100f, BreakMeter.PointsNeeded(BasePoints, PerMinute, 2f), 1e-4f);
            Assert.AreEqual(345f, BreakMeter.PointsNeeded(BasePoints, PerMinute, 9f), 1e-4f);
        }

        [Test]
        public void AddPoints_FillsByTheShareOfPointsNeeded()
        {
            BreakMeter meter = NewMeter();

            meter.AddPoints(10f, 2f); // 10 of the 100 needed at 2:00

            Assert.AreEqual(0.1f, meter.Fill, 1e-4f);
        }

        [Test]
        public void AddPoints_StopsAtFull()
        {
            BreakMeter meter = NewMeter();

            meter.AddPoints(500f, 0f);

            Assert.AreEqual(1f, meter.Fill, 1e-4f);
            Assert.IsTrue(meter.IsFull);
        }

        [Test]
        public void Tick_WithinDrainDelay_KeepsTheFill()
        {
            BreakMeter meter = NewMeter();
            meter.AddPoints(15f, 0f);

            meter.Tick(DrainDelay - 0.1f);

            Assert.AreEqual(0.5f, meter.Fill, 1e-4f);
        }

        [Test]
        public void Tick_AfterDrainDelay_DrainsAtTheDrainRate()
        {
            BreakMeter meter = NewMeter();
            meter.AddPoints(15f, 0f);
            meter.Tick(DrainDelay);

            meter.Tick(1f);

            Assert.AreEqual(0.5f - DrainRate, meter.Fill, 1e-4f);
        }

        [Test]
        public void Tick_AKillRestartsTheDrainDelay()
        {
            BreakMeter meter = NewMeter();
            meter.AddPoints(15f, 0f);
            meter.Tick(DrainDelay - 0.5f);

            meter.AddPoints(3f, 0f);
            meter.Tick(DrainDelay - 0.5f);

            Assert.AreEqual(0.6f, meter.Fill, 1e-4f);
        }

        [Test]
        public void Tick_FullMeter_NeverDrains()
        {
            BreakMeter meter = FullMeter();

            meter.Tick(60f);

            Assert.IsTrue(meter.IsFull);
        }

        [Test]
        public void Tick_NeverDrainsBelowEmpty()
        {
            BreakMeter meter = NewMeter();
            meter.AddPoints(3f, 0f);

            meter.Tick(100f);

            Assert.AreEqual(0f, meter.Fill, 1e-4f);
        }

        [Test]
        public void TryFire_NotFull_IsRefused()
        {
            BreakMeter meter = NewMeter();
            meter.AddPoints(29f, 0f);

            Assert.IsFalse(meter.TryFire());
            Assert.IsFalse(meter.IsSlowing);
        }

        [Test]
        public void TryFire_Full_EmptiesAndStartsSlowTime()
        {
            BreakMeter meter = FullMeter();

            Assert.IsTrue(meter.TryFire());

            Assert.AreEqual(0f, meter.Fill, 1e-4f);
            Assert.AreEqual(SlowSeconds, meter.SlowLeft, 1e-4f);
        }

        [Test]
        public void AddPoints_DuringSlowTime_AddsNothing()
        {
            BreakMeter meter = FullMeter();
            meter.TryFire();

            meter.AddPoints(30f, 0f); // the burst's own kills
            meter.FillUp();          // a boss the burst finished

            Assert.AreEqual(0f, meter.Fill, 1e-4f);
        }

        [Test]
        public void TickSlow_ReportsTheEndOnce()
        {
            BreakMeter meter = FullMeter();
            meter.TryFire();

            Assert.IsFalse(meter.TickSlow(1f));
            Assert.IsTrue(meter.TickSlow(0.5f));
            Assert.IsFalse(meter.TickSlow(0.5f));
            Assert.IsFalse(meter.IsSlowing);
        }

        [Test]
        public void AddPoints_AfterSlowTime_FillsAgain()
        {
            BreakMeter meter = FullMeter();
            meter.TryFire();
            meter.TickSlow(SlowSeconds);

            meter.AddPoints(3f, 0f);

            Assert.AreEqual(0.1f, meter.Fill, 1e-4f);
        }

        [Test]
        public void TryFire_DuringSlowTime_IsRefused()
        {
            BreakMeter meter = FullMeter();
            meter.TryFire();

            Assert.IsFalse(meter.TryFire());
        }
    }
}
