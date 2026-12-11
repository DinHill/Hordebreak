using System.Collections.Generic;
using Hordebreak.Core;
using Hordebreak.Data;
using NUnit.Framework;

namespace Hordebreak.Tests.EditMode
{
    public class WeaponLevelsTests
    {
        private static readonly List<WeaponLevelStep> Table = WeaponLevelStep.DefaultTable();

        [Test]
        public void MaxLevel_DefaultTable_IsOneMoreThanItsSteps()
        {
            Assert.AreEqual(Table.Count + 1, WeaponLevels.MaxLevel(Table));
            Assert.AreEqual(1, WeaponLevels.MaxLevel(null));
        }

        [Test]
        public void Evaluate_LevelOne_IsTheBaseWeapon()
        {
            WeaponBoost boost = WeaponLevels.Evaluate(Table, 1);
            Assert.AreEqual(1f, boost.Damage);
            Assert.AreEqual(1f, boost.Cooldown);
            Assert.AreEqual(0, boost.Projectiles);
        }

        [Test]
        public void Evaluate_TopLevel_MultipliesAndAddsEveryStep()
        {
            WeaponBoost boost = WeaponLevels.Evaluate(Table, WeaponLevels.MaxLevel(Table));
            Assert.AreEqual(1.25f * 1.25f, boost.Damage, 1e-5f);
            Assert.AreEqual(0.85f, boost.Cooldown, 1e-5f);
            Assert.AreEqual(2, boost.Projectiles);
        }

        [Test]
        public void Evaluate_PastTheTop_StaysAtTheTop()
        {
            WeaponBoost top = WeaponLevels.Evaluate(Table, WeaponLevels.MaxLevel(Table));
            WeaponBoost past = WeaponLevels.Evaluate(Table, 99);
            Assert.AreEqual(top.Damage, past.Damage);
            Assert.AreEqual(top.Projectiles, past.Projectiles);
        }

        [Test]
        public void Describe_StepWithoutText_IsWrittenFromItsNumbers()
        {
            Assert.AreEqual("+1 projectile.", WeaponLevels.Describe(Table, 2));
            Assert.AreEqual("Fires 15% faster.", WeaponLevels.Describe(Table, 4));
        }

        [Test]
        public void Describe_OutsideTheTable_IsEmpty()
        {
            Assert.AreEqual("", WeaponLevels.Describe(Table, 1));
            Assert.AreEqual("", WeaponLevels.Describe(Table, 99));
        }
    }
}
