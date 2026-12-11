using System;
using System.Collections.Generic;

namespace Hordebreak.Core
{
    /// <summary>The timing numbers a <see cref="WeatherSchedule"/> is rolled from (Weather tab of the balance sheet).</summary>
    public struct WeatherTimings
    {
        /// <summary>Seconds of notice before an event starts.</summary>
        public float WarningTime;
        /// <summary>Seconds an event takes to reach its strength, and to fade at the end.</summary>
        public float RampTime;
        /// <summary>Shortest and longest event, in seconds.</summary>
        public float MinDuration, MaxDuration;
        /// <summary>Run seconds where each regular event's window opens; one event per window.</summary>
        public float[] WindowStarts;
        /// <summary>Seconds each window stays open: the event starts somewhere inside it.</summary>
        public float WindowLength;
        /// <summary>Strength of each regular event, 0 to 1 (the night deepens). Missing entries take the last one.</summary>
        public float[] Strengths;
        /// <summary>Seconds before the run length in which no event may still be blowing.</summary>
        public float CalmBeforeDawn;
        /// <summary>Endless (past the run length): first gap, shrink per event and shortest gap, in seconds.</summary>
        public float EndlessGap, EndlessGapShrink, EndlessGapMin;

        /// <summary>The GDD's starting numbers.</summary>
        public static WeatherTimings Default => new WeatherTimings
        {
            WarningTime = 15f, RampTime = 3f, MinDuration = 60f, MaxDuration = 75f,
            WindowStarts = new[] { 90f, 240f, 420f }, WindowLength = 60f, Strengths = new[] { 0.7f, 0.85f, 1f },
            CalmBeforeDawn = 30f, EndlessGap = 120f, EndlessGapShrink = 15f, EndlessGapMin = 45f
        };
    }

    /// <summary>One weather event: when it starts, how long it blows and how strong it gets.</summary>
    public struct WeatherEvent
    {
        public float Start, Duration, Strength;

        /// <summary>The run second the event is over.</summary>
        public float End => Start + Duration;
    }

    /// <summary>The weather at one moment, as <see cref="WeatherSchedule.Sample"/> gives it.</summary>
    public struct WeatherSample
    {
        public WeatherPhase Phase;
        /// <summary>The event blowing (Active) or coming (Warning, Clear); -1 when none is left.</summary>
        public int EventIndex;
        /// <summary>Seconds until the next event starts; 0 while one blows; infinity when none is left.</summary>
        public float SecondsToNext;
        /// <summary>How hard it blows now, 0 to 1: the event's strength times its ramp in and out.</summary>
        public float Intensity;
        /// <summary>How far through the warning, 0 to 1 (1 the moment the event starts); 0 outside a warning.</summary>
        public float WarningProgress;
    }

    /// <summary>
    /// The run's weather timeline (GDD: "Weather system", Rules and Formulas): one weather kind and its events. Regular
    /// event k starts at t(k) = W(k) + u × L (its window's start plus a random share of the window), lasts between the
    /// shortest and longest event, and never blows into the last seconds before the run length. Past the run length
    /// (endless), events keep coming at full strength with gap(n) = max(min, gap − shrink × n). The intensity at time t is
    /// i = strength × ramp, the ramp rising over the first ramp seconds and falling over the last.
    /// <code>
    /// var schedule = WeatherSchedule.Roll(session.Random, config.Timings, config.RunDuration);
    /// WeatherSample now = schedule.Sample(session.Elapsed);
    /// if (now.Phase == WeatherPhase.Active) speed *= WeatherEffects.Scaled(0.8f, now.Intensity);
    /// </code>
    /// </summary>
    public sealed class WeatherSchedule
    {
        private static readonly WeatherKind[] Rollable =
            { WeatherKind.Fog, WeatherKind.Rain, WeatherKind.Wind, WeatherKind.AshStorm, WeatherKind.Blizzard };

        private readonly List<WeatherEvent> events = new List<WeatherEvent>();
        private readonly WeatherTimings timings;
        private readonly float runLength;
        private int regularCount;
        private readonly Random endlessRandom;

        private WeatherSchedule(WeatherKind kind, WeatherTimings timings, float runLength, int seed)
        {
            Kind = kind;
            this.timings = timings;
            this.runLength = Math.Max(0f, runLength);
            endlessRandom = new Random(seed);
        }

        /// <summary>
        /// A schedule with the events given, in order (tests and saved runs). Endless events follow after the run length.
        /// </summary>
        public WeatherSchedule(WeatherKind kind, WeatherTimings timings, float runLength, IEnumerable<WeatherEvent> regular,
            int endlessSeed = 0) : this(kind, timings, runLength, endlessSeed)
        {
            if (regular != null) events.AddRange(regular);
            regularCount = events.Count;
        }

        /// <summary>The run's weather.</summary>
        public WeatherKind Kind { get; private set; }

        /// <summary>The regular events (the endless ones come after these, made as the clock reaches them).</summary>
        public int RegularCount => regularCount;

        /// <summary>The five weathers a run can roll, in roll order.</summary>
        public static IReadOnlyList<WeatherKind> Kinds => Rollable;

        /// <summary>
        /// Rolls the run's weather (equal odds) and its regular events from <paramref name="random"/>: the same seed gives
        /// the same weather at the same times. <paramref name="runLength"/> 0 (endless from the start) makes no regular
        /// events. <paramref name="forced"/> other than None keeps the rolled times but sets the kind (the cheat panel).
        /// </summary>
        public static WeatherSchedule Roll(Random random, WeatherTimings timings, float runLength,
            WeatherKind forced = WeatherKind.None)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            WeatherKind kind = Rollable[random.Next(Rollable.Length)];
            if (forced != WeatherKind.None) kind = forced;
            var schedule = new WeatherSchedule(kind, timings, runLength, random.Next());
            schedule.RollRegular(random);
            return schedule;
        }

        private void RollRegular(Random random)
        {
            float[] windows = timings.WindowStarts ?? Array.Empty<float>();
            if (runLength <= 0f) return;
            float minDuration = Math.Max(1f, timings.MinDuration);
            float maxDuration = Math.Max(minDuration, timings.MaxDuration);
            float lastEnd = runLength - Math.Max(0f, timings.CalmBeforeDawn);
            float previousEnd = 0f;
            for (int k = 0; k < windows.Length; k++)
            {
                float start = Math.Max(previousEnd, windows[k] + (float)random.NextDouble() * Math.Max(0f, timings.WindowLength));
                float duration = minDuration + (float)random.NextDouble() * (maxDuration - minDuration);
                duration = Math.Min(duration, lastEnd - start);
                if (duration < minDuration * 0.5f) break; // no room left before dawn: the rest of the windows stay calm
                events.Add(new WeatherEvent { Start = start, Duration = duration, Strength = StrengthOf(k) });
                previousEnd = start + duration;
            }
            regularCount = events.Count;
        }

        /// <summary>The strength of regular event <paramref name="k"/>; endless events blow at full strength.</summary>
        public float StrengthOf(int k)
        {
            float[] strengths = timings.Strengths;
            if (strengths == null || strengths.Length == 0) return 1f;
            return Clamp01(strengths[Math.Min(k, strengths.Length - 1)]);
        }

        /// <summary>
        /// The gap, in seconds, before endless event <paramref name="n"/> (0 for the first): max(min, gap − shrink × n).
        /// Example: with 120, 15 and 45, the gaps run 120, 105, 90, 75, 60, 45, 45 ...
        /// </summary>
        public static float EndlessGap(float gap, float shrink, float min, int n) =>
            Math.Max(Math.Max(0f, min), gap - Math.Max(0f, shrink) * Math.Max(0, n));

        /// <summary>
        /// Event <paramref name="index"/>: regular ones first, then endless ones, made on demand past the run length.
        /// </summary>
        public WeatherEvent EventAt(int index)
        {
            EnsureEvents(index);
            return events[index];
        }

        /// <summary>How many events are made so far (regular plus the endless ones already reached).</summary>
        public int KnownEvents => events.Count;

        private void EnsureEvents(int index)
        {
            while (events.Count <= index) events.Add(NextEndless());
        }

        private WeatherEvent NextEndless()
        {
            int n = events.Count - regularCount;
            float after = Math.Max(runLength, events.Count > 0 ? events[events.Count - 1].End : 0f);
            float gap = EndlessGap(timings.EndlessGap, timings.EndlessGapShrink, timings.EndlessGapMin, n);
            float minDuration = Math.Max(1f, timings.MinDuration);
            float maxDuration = Math.Max(minDuration, timings.MaxDuration);
            float duration = minDuration + (float)endlessRandom.NextDouble() * (maxDuration - minDuration);
            return new WeatherEvent { Start = after + gap, Duration = duration, Strength = 1f };
        }

        /// <summary>The weather at run second <paramref name="time"/>.</summary>
        public WeatherSample Sample(float time)
        {
            if (Kind == WeatherKind.None)
                return new WeatherSample { Phase = WeatherPhase.Clear, EventIndex = -1, SecondsToNext = float.PositiveInfinity };

            int index = 0;
            while (true)
            {
                WeatherEvent e = EventAt(index);
                if (time < e.End) break;
                index++;
            }

            WeatherEvent current = events[index];
            if (time >= current.Start)
            {
                return new WeatherSample
                {
                    Phase = WeatherPhase.Active, EventIndex = index, SecondsToNext = 0f, WarningProgress = 0f,
                    Intensity = current.Strength * Ramp(time - current.Start, current.Duration, timings.RampTime)
                };
            }

            float toNext = current.Start - time;
            float warning = Math.Max(0f, timings.WarningTime);
            bool warned = toNext <= warning && warning > 0f;
            return new WeatherSample
            {
                Phase = warned ? WeatherPhase.Warning : WeatherPhase.Clear, EventIndex = index, SecondsToNext = toNext,
                Intensity = 0f, WarningProgress = warned ? 1f - toNext / warning : 0f
            };
        }

        /// <summary>
        /// The ramp in and out, 0 to 1, <paramref name="age"/> seconds into an event of <paramref name="duration"/>:
        /// min(1, age / ramp, (duration − age) / ramp). Example: with a 3 s ramp, 1.5 s in gives 0.5.
        /// </summary>
        public static float Ramp(float age, float duration, float ramp)
        {
            if (age < 0f || age >= duration) return 0f;
            if (ramp <= 0f) return 1f;
            return Clamp01(Math.Min(age / ramp, (duration - age) / ramp));
        }

        /// <summary>Changes the weather kind, keeping the times (the cheat panel's roll).</summary>
        public void SetKind(WeatherKind kind) => Kind = kind;

        /// <summary>
        /// Moves the next event that has not started yet to start at <paramref name="time"/>, keeping its length; later
        /// events move with it so none overlap. Does nothing while an event blows. The cheat panel's "start now".
        /// </summary>
        public void StartNextAt(float time)
        {
            WeatherSample now = Sample(time);
            if (now.Phase == WeatherPhase.Active || now.EventIndex < 0) return;
            float shift = time - events[now.EventIndex].Start;
            for (int i = now.EventIndex; i < events.Count; i++)
            {
                WeatherEvent e = events[i];
                e.Start += shift;
                events[i] = e;
            }
        }

        /// <summary>Seconds a held event lasts: longer than any run, so it blows until <see cref="EndAt"/>.</summary>
        public const float HeldDuration = 100000f;

        /// <summary>
        /// Makes an event blow from <paramref name="time"/> at <paramref name="strength"/> until <see cref="EndAt"/> (the
        /// cheat panel's "start"). An event already blowing is taken over and keeps its start, so it does not ramp in
        /// again; otherwise the next event starts now, with no warning.
        /// <code>
        /// schedule.SetKind(WeatherKind.Rain);
        /// schedule.HoldAt(session.Elapsed);
        /// </code>
        /// </summary>
        public void HoldAt(float time, float strength = 1f)
        {
            if (Kind == WeatherKind.None) return;
            WeatherSample now = Sample(time);
            if (now.EventIndex < 0) return;
            WeatherEvent e = events[now.EventIndex];
            if (now.Phase != WeatherPhase.Active) e.Start = time;
            e.Duration = HeldDuration;
            e.Strength = Clamp01(strength);
            events[now.EventIndex] = e;
        }

        /// <summary>
        /// Stops the weather at <paramref name="time"/> (the cheat panel's "stop"): an event blowing fades out over the
        /// ramp from where it stands, a warning is called off, and the events after it move later, keeping their
        /// lengths, so the next one starts no sooner than <paramref name="calm"/> seconds after the sky clears.
        /// Example: an event at full strength stopped with a 3 s ramp is gone 3 s later; with calm 60 the next event
        /// starts 63 s or more after the stop.
        /// </summary>
        public void EndAt(float time, float calm)
        {
            if (Kind == WeatherKind.None) return;
            WeatherSample now = Sample(time);
            if (now.EventIndex < 0) return;
            int next = now.EventIndex;
            float clear = time;
            if (now.Phase == WeatherPhase.Active)
            {
                WeatherEvent e = events[next];
                float age = time - e.Start;
                float ramp = Math.Max(0f, timings.RampTime);
                // The ramp out starts from the ramp's value now, so the intensity never jumps.
                e.Duration = age + ramp * Ramp(age, e.Duration, ramp);
                events[next] = e;
                clear = e.End;
                next++;
            }
            EnsureEvents(next);
            float shift = clear + Math.Max(0f, calm) - events[next].Start;
            if (shift <= 0f) return;
            for (int i = next; i < events.Count; i++)
            {
                WeatherEvent e = events[i];
                e.Start += shift;
                events[i] = e;
            }
        }

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
