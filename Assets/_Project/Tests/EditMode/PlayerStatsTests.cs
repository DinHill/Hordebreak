using Hordebreak.Core;
using NUnit.Framework;

namespace Hordebreak.Tests
{
    public sealed class PlayerStatsTests
    {
        private const float MoveSpeed = 5f;
        private const float PickupRadius = 2f;

        [Test]
        public void Apply_PercentKinds_ScaleTheirStat()
        {
            var stats = new PlayerStats(MoveSpeed, PickupRadius);

            stats.Apply(UpgradeKind.MoveSpeed, 10f);
            stats.Apply(UpgradeKind.PickupRadius, 50f);
            stats.Apply(UpgradeKind.Damage, 15f);
            stats.Apply(UpgradeKind.Damage, 15f);

            Assert.AreEqual(5.5f, stats.MoveSpeed, 1e-5f);
            Assert.AreEqual(3f, stats.PickupRadius, 1e-5f);
            Assert.AreEqual(1.3f, stats.DamageMultiplier, 1e-5f, "Damage stacks additively.");
        }

        [Test]
        public void Apply_Cooldown_StacksMultiplicativelyAndStopsAtTheFloor()
        {
            var stats = new PlayerStats(MoveSpeed, PickupRadius);

            stats.Apply(UpgradeKind.Cooldown, 10f);
            Assert.AreEqual(0.9f, stats.CooldownMultiplier, 1e-5f);
            stats.Apply(UpgradeKind.Cooldown, 10f);
            Assert.AreEqual(0.81f, stats.CooldownMultiplier, 1e-5f);

            for (int i = 0; i < 50; i++) stats.Apply(UpgradeKind.Cooldown, 50f);
            Assert.AreEqual(PlayerStats.MinCooldownMultiplier, stats.CooldownMultiplier, 1e-5f);
        }

        [Test]
        public void Apply_CountKinds_AddWholeNumbers()
        {
            var stats = new PlayerStats(MoveSpeed, PickupRadius);

            stats.Apply(UpgradeKind.ExtraProjectile, 1f);
            stats.Apply(UpgradeKind.ExtraProjectile, 1f);
            stats.Apply(UpgradeKind.Pierce, 1f);

            Assert.AreEqual(2, stats.ExtraProjectiles);
            Assert.AreEqual(1, stats.ExtraPierce);
        }

        [Test]
        public void Apply_KindsOwnedElsewhere_ReturnFalseAndChangeNothing()
        {
            var stats = new PlayerStats(MoveSpeed, PickupRadius);

            Assert.IsFalse(stats.Apply(UpgradeKind.MaxHealth, 20f));
            Assert.IsFalse(stats.Apply(UpgradeKind.Heal, 20f));
            Assert.IsFalse(stats.Apply(UpgradeKind.NewWeapon, 0f));
            Assert.AreEqual(MoveSpeed, stats.MoveSpeed);
        }
    }
}
