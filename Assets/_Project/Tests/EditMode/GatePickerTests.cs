using System.Collections.Generic;
using Hordebreak.Core;
using NUnit.Framework;
using UnityEngine;

namespace Hordebreak.Tests
{
    /// <summary>The lobby picks the gate whose doorstep the hero stands on (GDD, "Lobby").</summary>
    public sealed class GatePickerTests
    {
        private const float Reach = 1.7f;
        private static readonly List<Vector2> Doorsteps = new List<Vector2> { new Vector2(-5f, 3f), new Vector2(0f, 5f), new Vector2(5f, 3f) };

        [Test]
        public void Nearest_OnADoorstep_PicksThatGate()
        {
            Assert.AreEqual(1, GatePicker.Nearest(new Vector2(0.3f, 4.6f), Doorsteps, Reach));
            Assert.AreEqual(2, GatePicker.Nearest(new Vector2(5f, 3f), Doorsteps, Reach));
        }

        [Test]
        public void Nearest_OutOfReach_PicksNone()
        {
            Assert.AreEqual(-1, GatePicker.Nearest(Vector2.zero, Doorsteps, Reach));
        }

        [Test]
        public void Nearest_JustInsideReach_Picks_JustOutside_DoesNot()
        {
            Vector2 door = Doorsteps[0];
            Assert.AreEqual(0, GatePicker.Nearest(door + new Vector2(Reach - 0.01f, 0f), Doorsteps, Reach));
            Assert.AreEqual(-1, GatePicker.Nearest(door + new Vector2(-(Reach + 0.01f), 0f), Doorsteps, Reach));
        }

        [Test]
        public void Nearest_TwoInReach_PicksTheCloser()
        {
            var close = new List<Vector2> { new Vector2(0f, 0f), new Vector2(1f, 0f) };
            Assert.AreEqual(1, GatePicker.Nearest(new Vector2(0.7f, 0f), close, Reach));
            Assert.AreEqual(0, GatePicker.Nearest(new Vector2(0.3f, 0f), close, Reach));
        }

        [Test]
        public void Nearest_Tie_PicksTheEarlierGate()
        {
            var tied = new List<Vector2> { new Vector2(-1f, 0f), new Vector2(1f, 0f) };
            Assert.AreEqual(0, GatePicker.Nearest(Vector2.zero, tied, Reach));
        }

        [Test]
        public void Nearest_NoGatesOrNull_PicksNone()
        {
            Assert.AreEqual(-1, GatePicker.Nearest(Vector2.zero, new List<Vector2>(), Reach));
            Assert.AreEqual(-1, GatePicker.Nearest(Vector2.zero, null, Reach));
        }
    }
}
