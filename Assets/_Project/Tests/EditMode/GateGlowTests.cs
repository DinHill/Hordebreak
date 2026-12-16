using Hordebreak.Core;
using NUnit.Framework;
using UnityEngine;

namespace Hordebreak.Tests
{
    /// <summary>A lobby gate glows in its stage's colour, brighter when picked, grey when locked (GDD, "Lobby").</summary>
    public sealed class GateGlowTests
    {
        private static readonly Color Accent = new Color(0.2f, 0.6f, 0.5f, 1f);
        private static readonly Color Locked = new Color(0.3f, 0.3f, 0.35f, 0.45f);
        private const float Boost = 1.5f;

        [Test]
        public void Tint_Open_IsTheAccent()
        {
            Assert.AreEqual(Accent, GateGlow.Tint(Accent, true, false, Locked, Boost));
        }

        [Test]
        public void Tint_OpenAndSelected_IsBrighterWithTheSameAlpha()
        {
            Color tint = GateGlow.Tint(Accent, true, true, Locked, Boost);
            Assert.AreEqual(Accent.r * Boost, tint.r, 1e-5f);
            Assert.AreEqual(Accent.g * Boost, tint.g, 1e-5f);
            Assert.AreEqual(Accent.b * Boost, tint.b, 1e-5f);
            Assert.AreEqual(Accent.a, tint.a, 1e-5f);
        }

        [Test]
        public void Tint_Locked_IsGrey_EvenWhenSelected()
        {
            Assert.AreEqual(Locked, GateGlow.Tint(Accent, false, false, Locked, Boost));
            Assert.AreEqual(Locked, GateGlow.Tint(Accent, false, true, Locked, Boost));
        }

        [Test]
        public void Tint_BoostBelowOne_NeverDims()
        {
            Assert.AreEqual(Accent, GateGlow.Tint(Accent, true, true, Locked, 0.5f));
        }
    }
}
