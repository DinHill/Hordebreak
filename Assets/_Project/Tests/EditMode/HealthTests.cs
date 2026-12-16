using Hordebreak.Core;
using NUnit.Framework;

namespace Hordebreak.Tests
{
    public sealed class HealthTests
    {
        private const float Max = 100f;

        [Test]
        public void TakeDamage_ReturnsTrueOnlyOnTheKillingHit()
        {
            var health = new Health(Max);

            Assert.IsFalse(health.TakeDamage(60f));
            Assert.IsTrue(health.TakeDamage(60f));
            Assert.IsFalse(health.TakeDamage(10f), "Hits after death are ignored.");
            Assert.AreEqual(0f, health.Current);
            Assert.IsTrue(health.IsDead);
        }

        [Test]
        public void Heal_StopsAtMax()
        {
            var health = new Health(Max);
            health.TakeDamage(30f);

            health.Heal(50f);

            Assert.AreEqual(Max, health.Current);
        }

        [Test]
        public void Heal_WhenDead_DoesNothing()
        {
            var health = new Health(Max);
            health.TakeDamage(Max);

            health.Heal(50f);

            Assert.IsTrue(health.IsDead);
        }

        [Test]
        public void IncreaseMax_RaisesMaxAndHealsTheSameAmount()
        {
            var health = new Health(Max);
            health.TakeDamage(50f);

            health.IncreaseMax(20f);

            Assert.AreEqual(120f, health.Max);
            Assert.AreEqual(70f, health.Current);
        }

        [Test]
        public void IncreaseMax_WithNoHealShare_RaisesMaxOnly()
        {
            var health = new Health(Max);
            health.TakeDamage(50f);

            health.IncreaseMax(20f, 0f);

            Assert.AreEqual(120f, health.Max);
            Assert.AreEqual(50f, health.Current);
        }

        [Test]
        public void Constructor_NonPositiveMax_Throws()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new Health(0f));
        }

        [Test]
        public void Revive_Dead_ComesBackWithTheShare()
        {
            var health = new Health(100f);
            health.TakeDamage(150f);
            health.Revive(0.5f);
            Assert.IsFalse(health.IsDead);
            Assert.AreEqual(50f, health.Current);
        }

        [Test]
        public void Revive_Alive_DoesNothing()
        {
            var health = new Health(100f);
            health.TakeDamage(30f);
            health.Revive(0.5f);
            Assert.AreEqual(70f, health.Current);
        }

        [Test]
        public void DecreaseMax_TrimsCurrentAndNeverGoesBelowOne()
        {
            var health = new Health(Max);
            health.IncreaseMax(20f);
            health.DecreaseMax(20f);
            Assert.AreEqual(Max, health.Max);
            Assert.AreEqual(Max, health.Current, "trimmed to the new max");

            health.TakeDamage(60f);
            health.DecreaseMax(20f);
            Assert.AreEqual(40f, health.Current, "below the new max: unchanged");

            health.DecreaseMax(1000f);
            Assert.AreEqual(1f, health.Max);
            Assert.AreEqual(1f, health.Current);
        }
    }
}
