using Hordebreak.Core;
using NUnit.Framework;

namespace Hordebreak.Tests.EditMode
{
    public class RunChargesTests
    {
        [Test]
        public void TryUse_WithCharges_SpendsOne()
        {
            var charges = new RunCharges(rerolls: 2);
            Assert.IsTrue(charges.TryUse(ChargeKind.Reroll));
            Assert.AreEqual(1, charges.Count(ChargeKind.Reroll));
        }

        [Test]
        public void TryUse_NoneLeft_IsRefused()
        {
            var charges = new RunCharges();
            Assert.IsFalse(charges.TryUse(ChargeKind.Banish));
            Assert.AreEqual(0, charges.Count(ChargeKind.Banish));
        }

        [Test]
        public void Add_BossChest_AddsARerollAndRaisesChanged()
        {
            var charges = new RunCharges();
            ChargeKind? changed = null;
            charges.OnChanged += k => changed = k;
            charges.Add(ChargeKind.Reroll, 1);
            Assert.AreEqual(1, charges.Count(ChargeKind.Reroll));
            Assert.AreEqual(ChargeKind.Reroll, changed);
        }

        [Test]
        public void Constructor_NegativeCounts_StartAtZero()
        {
            var charges = new RunCharges(-1, -2, -3);
            Assert.AreEqual(0, charges.Count(ChargeKind.Skip));
        }
    }
}
