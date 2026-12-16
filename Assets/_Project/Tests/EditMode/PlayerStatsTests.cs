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
        public void Apply_Area_StartsAtOneAndAddsPercents()
        {
            var stats = new PlayerStats(MoveSpeed, PickupRadius);
            Assert.AreEqual(1f, stats.AreaMultiplier, 1e-5f, "No area bonus until a hero or a card gives one.");

            // The Ashwitch's +15% and two Breadth stacks add: 1 + 0.15 + 0.10 x 2 (GDD, "Characters").
            Assert.IsTrue(stats.Apply(UpgradeKind.Area, 15f));
            stats.Apply(UpgradeKind.Area, 10f);
            stats.Apply(UpgradeKind.Area, 10f);

            Assert.AreEqual(1.35f, stats.AreaMultiplier, 1e-5f);
        }

        [Test]
        public void Apply_Area_LeavesEveryOtherStatAlone()
        {
            var stats = new PlayerStats(MoveSpeed, PickupRadius);

            stats.Apply(UpgradeKind.Area, 50f);

            Assert.AreEqual(MoveSpeed, stats.MoveSpeed, 1e-5f);
            Assert.AreEqual(PickupRadius, stats.PickupRadius, 1e-5f);
            Assert.AreEqual(1f, stats.DamageMultiplier, 1e-5f);
            Assert.AreEqual(1f, stats.ProjectileSpeedMultiplier, 1e-5f);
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

        [Test]
        public void Mitigate_Armour_TakesItOffEachHit()
        {
            var stats = new PlayerStats(5f, 2f);
            stats.AddArmour(2f);
            Assert.AreEqual(4f, stats.Mitigate(6f));
        }

        [Test]
        public void Mitigate_ArmourAboveTheHit_LeavesOneDamage()
        {
            var stats = new PlayerStats(5f, 2f);
            stats.AddArmour(3f);
            Assert.AreEqual(1f, stats.Mitigate(2f));
            Assert.AreEqual(0.5f, stats.Mitigate(0.5f), "a hit below 1 is never raised");
        }

        [Test]
        public void Mitigate_NoArmour_ChangesNothing()
        {
            Assert.AreEqual(6f, new PlayerStats(5f, 2f).Mitigate(6f));
        }

        [Test]
        public void Remove_UndoesApplyForEveryPassiveKind()
        {
            var stats = new PlayerStats(MoveSpeed, PickupRadius, 1f);
            UpgradeKind[] kinds =
            {
                UpgradeKind.MoveSpeed, UpgradeKind.PickupRadius, UpgradeKind.Damage, UpgradeKind.Cooldown, UpgradeKind.ProjectileSpeed,
                UpgradeKind.XpGain, UpgradeKind.ExtraProjectile, UpgradeKind.Pierce, UpgradeKind.Regeneration, UpgradeKind.Area
            };
            foreach (UpgradeKind kind in kinds) Assert.IsTrue(stats.Apply(kind, 10f));
            foreach (UpgradeKind kind in kinds) Assert.IsTrue(stats.Remove(kind, 10f));

            Assert.AreEqual(MoveSpeed, stats.MoveSpeed, 1e-4f);
            Assert.AreEqual(PickupRadius, stats.PickupRadius, 1e-4f);
            Assert.AreEqual(1f, stats.DamageMultiplier, 1e-5f);
            Assert.AreEqual(1f, stats.CooldownMultiplier, 1e-5f);
            Assert.AreEqual(1f, stats.ProjectileSpeedMultiplier, 1e-5f);
            Assert.AreEqual(1f, stats.XpMultiplier, 1e-5f);
            Assert.AreEqual(0, stats.ExtraProjectiles);
            Assert.AreEqual(0, stats.ExtraPierce);
            Assert.AreEqual(1f, stats.Regeneration, 1e-5f);
            Assert.AreEqual(1f, stats.AreaMultiplier, 1e-5f);
        }

        [Test]
        public void Remove_Cooldown_BelowTheFloor_RestoresTheRealValue()
        {
            var stats = new PlayerStats(MoveSpeed, PickupRadius);
            for (int i = 0; i < 3; i++) stats.Apply(UpgradeKind.Cooldown, 50f); // 0.125, held at the 0.25 floor
            Assert.AreEqual(PlayerStats.MinCooldownMultiplier, stats.CooldownMultiplier, 1e-5f);

            stats.Remove(UpgradeKind.Cooldown, 50f);
            Assert.AreEqual(0.25f, stats.CooldownMultiplier, 1e-5f, "0.25 unfloored");
            stats.Remove(UpgradeKind.Cooldown, 50f);
            Assert.AreEqual(0.5f, stats.CooldownMultiplier, 1e-5f);
        }
    }
}
