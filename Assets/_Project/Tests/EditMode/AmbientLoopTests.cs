using Hordebreak.Core;
using NUnit.Framework;
using UnityEngine;

namespace Hordebreak.Tests
{
    public sealed class AmbientLoopTests
    {
        private const float Radius = 10f;

        [Test]
        public void Wrap_PointInsideStays()
        {
            Vector2 p = AmbientLoop.Wrap(new Vector2(3f, -4f), Vector2.zero, Radius);
            Assert.That(p.x, Is.EqualTo(3f).Within(1e-4f));
            Assert.That(p.y, Is.EqualTo(-4f).Within(1e-4f));
        }

        [Test]
        public void Wrap_LeavingOneSideComesBackOnTheOther()
        {
            Vector2 p = AmbientLoop.Wrap(new Vector2(11f, 0f), Vector2.zero, Radius);
            Assert.That(p.x, Is.EqualTo(-9f).Within(1e-4f));
        }

        [Test]
        public void Wrap_FollowsTheCenter()
        {
            Vector2 p = AmbientLoop.Wrap(new Vector2(0f, 0f), new Vector2(50f, 0f), Radius);
            Assert.That(p.x, Is.InRange(40f, 60f));
        }

        [Test]
        public void WrapHeight_BelowTheFloorStartsAgainAtTheTop()
        {
            Assert.That(AmbientLoop.WrapHeight(-3.5f, -3f, 2f), Is.EqualTo(1.5f).Within(1e-4f));
            Assert.That(AmbientLoop.WrapHeight(0f, -3f, 2f), Is.EqualTo(0f).Within(1e-4f));
        }
    }
}
