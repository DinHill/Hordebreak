using Hordebreak.Core;
using NUnit.Framework;

namespace Hordebreak.Tests
{
    public sealed class XpProgressionTests
    {
        private const int BaseXp = 5;
        private const int Linear = 6;

        [Test]
        public void XpRequired_LinearCurve_GrowsByLinearStepPerLevel()
        {
            var xp = new XpProgression(BaseXp, Linear, 1f);

            Assert.AreEqual(5, xp.XpRequired(1));
            Assert.AreEqual(11, xp.XpRequired(2));
            Assert.AreEqual(17, xp.XpRequired(3));
        }

        [Test]
        public void XpRequired_ExponentialGrowth_MultipliesPerLevel()
        {
            var xp = new XpProgression(10, 0, 2f);

            Assert.AreEqual(10, xp.XpRequired(1));
            Assert.AreEqual(20, xp.XpRequired(2));
            Assert.AreEqual(40, xp.XpRequired(3));
        }

        [Test]
        public void Add_BelowThreshold_GainsNoLevel()
        {
            var xp = new XpProgression(BaseXp, Linear, 1f);

            Assert.AreEqual(0, xp.Add(4));
            Assert.AreEqual(1, xp.Level);
            Assert.AreEqual(4, xp.Xp);
            Assert.AreEqual(0.8f, xp.Fraction, 1e-5f);
        }

        [Test]
        public void Add_EnoughForSeveralLevels_GainsThemAllAndCarriesTheRest()
        {
            var xp = new XpProgression(BaseXp, Linear, 1f);

            int gained = xp.Add(5 + 11 + 3);

            Assert.AreEqual(2, gained);
            Assert.AreEqual(3, xp.Level);
            Assert.AreEqual(3, xp.Xp);
        }

        [Test]
        public void Add_ZeroOrNegative_ChangesNothing()
        {
            var xp = new XpProgression(BaseXp, Linear, 1f);

            Assert.AreEqual(0, xp.Add(0));
            Assert.AreEqual(0, xp.Add(-10));
            Assert.AreEqual(0, xp.Xp);
        }

        [Test]
        public void Constructor_InvalidCurve_Throws()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new XpProgression(0, 1, 1f));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new XpProgression(1, -1, 1f));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new XpProgression(1, 1, 0.5f));
        }
    }
}
