using Hordebreak.Core;
using NUnit.Framework;

namespace Hordebreak.Tests.EditMode
{
    public class HitReactionTests
    {
        private const float Duration = 0.2f;

        [Test]
        public void TintAt_StartOfReaction_IsWhite()
        {
            Assert.AreEqual(HitTint.White, HitReaction.TintAt(Duration, Duration, 0.35f));
        }

        [Test]
        public void TintAt_AfterWhiteShare_IsRed()
        {
            Assert.AreEqual(HitTint.Red, HitReaction.TintAt(Duration * 0.5f, Duration, 0.35f));
        }

        [Test]
        public void TintAt_ReactionOver_IsNone()
        {
            Assert.AreEqual(HitTint.None, HitReaction.TintAt(0f, Duration, 0.35f));
            Assert.AreEqual(HitTint.None, HitReaction.TintAt(-0.01f, Duration, 0.35f));
        }

        [Test]
        public void SquashAt_Hit_IsFlatByTheAmount()
        {
            Assert.AreEqual(-0.25f, HitReaction.SquashAt(Duration, Duration, 0.25f), 1e-5f);
        }

        [Test]
        public void SquashAt_Later_SpringsBackPastItsHeight()
        {
            // Two thirds of the way through the cosine has turned: the body stretches a little before settling.
            Assert.Greater(HitReaction.SquashAt(Duration / 3f, Duration, 0.25f), 0f);
        }

        [Test]
        public void SquashAt_ReactionOver_IsZero()
        {
            Assert.AreEqual(0f, HitReaction.SquashAt(0f, Duration, 0.25f));
        }
    }
}
