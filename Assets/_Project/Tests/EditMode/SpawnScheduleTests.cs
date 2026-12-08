using Hordebreak.Core;
using Hordebreak.Data;
using NUnit.Framework;

namespace Hordebreak.Tests
{
    public sealed class SpawnScheduleTests
    {
        private static int Run(SpawnSchedule schedule, float from, float to, float step)
        {
            var counts = new int[schedule.WaveCount];
            int total = 0;
            for (float t = from; t < to - 1e-4f; t += step)
            {
                schedule.Advance(t, step, counts);
                total += counts[0];
            }
            return total;
        }

        [Test]
        public void Advance_BeforeWaveOpens_SpawnsNothing()
        {
            var schedule = new SpawnSchedule(new[] { new SpawnWave(null, 10f, 20f, 5f, 5f) });

            Assert.AreEqual(0, Run(schedule, 0f, 10f, 0.1f));
        }

        [Test]
        public void Advance_FractionalRate_CarriesOverBetweenFrames()
        {
            var schedule = new SpawnSchedule(new[] { new SpawnWave(null, 0f, 0f, 0.5f, 0.5f) });

            // 0.5 per second for 10 seconds in 0.1 s frames: exactly 5 spawns, no rounding loss.
            Assert.AreEqual(5, Run(schedule, 0f, 10f, 0.1f));
        }

        [Test]
        public void RateAt_RampsLinearlyAcrossTheWindow()
        {
            var wave = new SpawnWave(null, 10f, 30f, 1f, 5f);

            Assert.AreEqual(1f, SpawnSchedule.RateAt(wave, 10f), 1e-5f);
            Assert.AreEqual(3f, SpawnSchedule.RateAt(wave, 20f), 1e-5f);
            Assert.AreEqual(0f, SpawnSchedule.RateAt(wave, 30f), 1e-5f, "The window is closed at its end time.");
        }

        [Test]
        public void Advance_Burst_SpawnsOnceWhenTheWaveOpens()
        {
            var schedule = new SpawnSchedule(new[] { new SpawnWave(null, 5f, 0f, 0f, 0f, 3) });
            var counts = new int[1];

            schedule.Advance(4.9f, 0.1f, counts);
            Assert.AreEqual(0, counts[0]);
            schedule.Advance(5f, 0.1f, counts);
            Assert.AreEqual(3, counts[0]);
            schedule.Advance(5.1f, 0.1f, counts);
            Assert.AreEqual(0, counts[0]);
        }

        [Test]
        public void Advance_AfterWaveCloses_SpawnsNothing()
        {
            var schedule = new SpawnSchedule(new[] { new SpawnWave(null, 0f, 5f, 10f, 10f) });

            Run(schedule, 0f, 5f, 0.1f);
            Assert.AreEqual(0, Run(schedule, 5f, 10f, 0.1f));
        }

        [Test]
        public void Advance_SeveralWaves_FillsOneCountEach()
        {
            var schedule = new SpawnSchedule(new[]
            {
                new SpawnWave(null, 0f, 0f, 10f, 10f),
                new SpawnWave(null, 0f, 0f, 0f, 0f, 2)
            });
            var counts = new int[2];

            schedule.Advance(0f, 1f, counts);

            CollectionAssert.AreEqual(new[] { 10, 2 }, counts);
        }
    }
}
