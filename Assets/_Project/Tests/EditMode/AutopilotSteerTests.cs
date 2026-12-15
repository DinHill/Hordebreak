using System.Collections.Generic;
using Hordebreak.Core;
using NUnit.Framework;
using UnityEngine;

namespace Hordebreak.Tests.EditMode
{
    public class AutopilotSteerTests
    {
        private const float WideAnchor = 100f;
        private static readonly AutopilotSettings Settings = AutopilotSettings.Default;
        private static readonly List<Vector2> None = new List<Vector2>();

        private static Vector2 Steer(List<Vector2> threats, Vector2 hero, Vector2 goal, bool hasGoal, float anchorRadius = WideAnchor,
            System.Func<Vector2, float> ground = null) =>
            AutopilotSteer.Choose(hero, threats, threats.Count, null, 0, goal, hasGoal, Vector2.zero, anchorRadius, ground, Settings);

        [Test]
        public void Choose_MovesAwayFromAThreat()
        {
            var threats = new List<Vector2> { new Vector2(1f, 0f) };

            Vector2 move = Steer(threats, Vector2.zero, Vector2.zero, false);

            Assert.Less(move.x, -0.5f);
        }

        [Test]
        public void Choose_HeadsForTheGoalInTheOpen()
        {
            Vector2 move = Steer(None, Vector2.zero, new Vector2(0f, 5f), true);

            Assert.Greater(move.y, 0.9f);
        }

        [Test]
        public void Choose_StandsStillWithNothingToDo()
        {
            Vector2 move = Steer(None, Vector2.zero, Vector2.zero, false);

            Assert.AreEqual(Vector2.zero, move);
        }

        [Test]
        public void Choose_ReturnsTowardTheAnchorFromPastItsRadius()
        {
            Vector2 move = Steer(None, new Vector2(30f, 0f), Vector2.zero, false, anchorRadius: 20f);

            Assert.Less(move.x, -0.9f);
        }

        [Test]
        public void Choose_LeavesAWarningMarkItStandsIn()
        {
            var marks = new List<Vector3> { new Vector3(0f, 0f, 1.5f) };

            Vector2 move = AutopilotSteer.Choose(Vector2.zero, None, 0, marks, marks.Count, Vector2.zero, false, Vector2.zero,
                WideAnchor, null, Settings);

            Assert.Greater(move.magnitude, 0.9f);
        }

        [Test]
        public void Choose_SidestepsBadGroundWhenFleeing()
        {
            var threats = new List<Vector2> { new Vector2(1f, 0f) };

            Vector2 move = Steer(threats, Vector2.zero, Vector2.zero, false, ground: p => p.x < -1f ? 1f : 0f);

            Assert.Greater(Mathf.Abs(move.y), Mathf.Abs(move.x));
        }
    }
}
