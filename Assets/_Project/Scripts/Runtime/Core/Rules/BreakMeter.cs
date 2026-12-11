using System;

namespace Hordebreak.Core
{
    /// <summary>
    /// The Break meter's rules (GDD: "Break the horde"), with no scene in sight. Kills add points; the points needed to
    /// fill it grow with the run clock (<see cref="PointsNeeded"/>), so a Break takes about the same time at any minute.
    /// After a while without a kill it drains, unless it is full: a full meter waits for the player to fire. Firing empties
    /// it and starts the slow time, counted in real seconds of play; kills made meanwhile (the burst's own) add nothing.
    /// <code>
    /// var meter = new BreakMeter(basePoints: 30f, pointsPerMinute: 35f, drainDelay: 3f, drainPerSecond: 0.06f, slowSeconds: 1.5f);
    /// meter.AddPoints(1f, session.Elapsed / 60f);   // on a kill
    /// meter.Tick(deltaTime);                        // every frame of play
    /// if (fire &amp;&amp; meter.TryFire()) Burst();
    /// if (meter.TickSlow(realDeltaTime)) EndSlowTime();
    /// </code>
    /// </summary>
    public sealed class BreakMeter
    {
        private readonly float basePoints, pointsPerMinute, drainDelay, drainPerSecond, slowSeconds;
        private float sinceKill;

        /// <param name="basePoints">Points needed to fill the meter at 0:00.</param>
        /// <param name="pointsPerMinute">Points added to that for each minute of the run clock.</param>
        /// <param name="drainDelay">Seconds without a kill before the meter drains.</param>
        /// <param name="drainPerSecond">Share of a full meter lost each second while draining.</param>
        /// <param name="slowSeconds">Real seconds of slow time after a burst.</param>
        public BreakMeter(float basePoints, float pointsPerMinute, float drainDelay, float drainPerSecond, float slowSeconds)
        {
            this.basePoints = Math.Max(1f, basePoints);
            this.pointsPerMinute = Math.Max(0f, pointsPerMinute);
            this.drainDelay = Math.Max(0f, drainDelay);
            this.drainPerSecond = Math.Max(0f, drainPerSecond);
            this.slowSeconds = Math.Max(0f, slowSeconds);
        }

        /// <summary>How full the meter is, 0 to 1.</summary>
        public float Fill { get; private set; }

        /// <summary>Full and waiting for the press.</summary>
        public bool IsFull => Fill >= 1f;

        /// <summary>Real seconds of slow time left; 0 when none is running.</summary>
        public float SlowLeft { get; private set; }

        public bool IsSlowing => SlowLeft > 0f;

        /// <summary>
        /// Points needed to fill the meter <paramref name="minutes"/> into the run: base + per minute × minutes, at least 1.
        /// Example: <c>BreakMeter.PointsNeeded(30f, 35f, 2f)</c> is 100.
        /// </summary>
        public static float PointsNeeded(float basePoints, float pointsPerMinute, float minutes) =>
            Math.Max(1f, basePoints + pointsPerMinute * Math.Max(0f, minutes));

        /// <summary>This meter's <see cref="PointsNeeded"/> at <paramref name="minutes"/> into the run.</summary>
        public float PointsNeededAt(float minutes) => PointsNeeded(basePoints, pointsPerMinute, minutes);

        /// <summary>Adds a kill's points, sized against the meter at <paramref name="minutes"/>. Ignored during slow time.</summary>
        public void AddPoints(float points, float minutes)
        {
            if (points <= 0f || IsSlowing) return;
            Fill = Math.Min(1f, Fill + points / PointsNeededAt(minutes));
            sinceKill = 0f;
        }

        /// <summary>Fills the meter at once (a boss kill, the cheat panel). Ignored during slow time.</summary>
        public void FillUp()
        {
            if (IsSlowing) return;
            Fill = 1f;
            sinceKill = 0f;
        }

        /// <summary>Advances the drain by <paramref name="deltaTime"/> seconds of play.</summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f || IsSlowing || IsFull) return;
            sinceKill += deltaTime;
            if (sinceKill > drainDelay) Fill = Math.Max(0f, Fill - drainPerSecond * deltaTime);
        }

        /// <summary>Fires when full: empties the meter, starts the slow time and returns true. Otherwise false.</summary>
        public bool TryFire()
        {
            if (!IsFull || IsSlowing) return false;
            Fill = 0f;
            sinceKill = 0f;
            SlowLeft = slowSeconds;
            return true;
        }

        /// <summary>Counts down the slow time by real seconds of play. Returns true on the call that ends it.</summary>
        public bool TickSlow(float realDeltaTime)
        {
            if (!IsSlowing || realDeltaTime <= 0f) return false;
            SlowLeft = Math.Max(0f, SlowLeft - realDeltaTime);
            return SlowLeft <= 0f;
        }
    }
}
