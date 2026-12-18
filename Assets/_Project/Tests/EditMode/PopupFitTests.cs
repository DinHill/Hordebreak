using Hordebreak.Core;
using NUnit.Framework;

namespace Hordebreak.Tests
{
    public class PopupFitTests
    {
        [Test]
        public void Scale_PopupThatFits_StaysFullSize()
        {
            Assert.AreEqual(1f, PopupFit.Scale(1280f, 720f, 840f, 640f));
        }

        [Test]
        public void Scale_PopupTallerThanTheScreen_ShrinksToTheHeight()
        {
            // Text and menus at 115%: the reference is 1113 x 626, and the heroes window is 676 tall.
            float s = PopupFit.Scale(1113f, 626f, 1024f, 676f);
            Assert.AreEqual(626f * PopupFit.Margin / 676f, s, 1e-5f);
            Assert.LessOrEqual(676f * s, 626f * PopupFit.Margin + 1e-3f);
        }

        [Test]
        public void Scale_PopupWiderThanTheScreen_ShrinksToTheWidth()
        {
            float s = PopupFit.Scale(800f, 720f, 1000f, 400f);
            Assert.AreEqual(800f * PopupFit.Margin / 1000f, s, 1e-5f);
        }

        [Test]
        public void Scale_TooTallAndTooWide_TakesTheSmallerScale()
        {
            float s = PopupFit.Scale(1000f, 500f, 1000f, 1000f);
            Assert.AreEqual(500f * PopupFit.Margin / 1000f, s, 1e-5f);
        }

        [Test]
        public void Scale_NotLaidOutYet_IsOne()
        {
            Assert.AreEqual(1f, PopupFit.Scale(1280f, 720f, 0f, 0f));
            Assert.AreEqual(1f, PopupFit.Scale(1280f, 720f, float.NaN, float.NaN));
            Assert.AreEqual(1f, PopupFit.Scale(0f, 0f, 840f, 640f));
        }
    }
}
