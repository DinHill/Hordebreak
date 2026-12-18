namespace Hordebreak.Core
{
    /// <summary>
    /// The horde's share of the ground's effects (0.1 fix): monsters wading, sliding or burning may start at most one
    /// effect per ground kind every <see cref="Interval"/> seconds between them, so a horde in the water ripples now and
    /// then instead of in a flood. The hero is never asked: its effects keep their own step, whatever the horde does.
    /// <code>
    /// var gate = new HordeFxGate(0.3f);
    /// if (gate.TryPass(TerrainKind.Water, clock)) vfx.Play(wade, monster.Position, 0f);
    /// </code>
    /// </summary>
    public sealed class HordeFxGate
    {
        private const int Kinds = 8;
        private readonly float[] readyAt = new float[Kinds];

        /// <summary>Seconds between two horde effects on one ground kind.</summary>
        public float Interval { get; }

        public HordeFxGate(float interval)
        {
            Interval = interval < 0f ? 0f : interval;
            Reset();
        }

        /// <summary>Opens every kind at once (a new run).</summary>
        public void Reset()
        {
            for (int i = 0; i < Kinds; i++) readyAt[i] = float.NegativeInfinity;
        }

        /// <summary>True, and closes <paramref name="kind"/> for <see cref="Interval"/>, if it is open at <paramref name="now"/>.</summary>
        public bool TryPass(TerrainKind kind, float now)
        {
            int k = (int)kind;
            if (k < 0 || k >= Kinds || now < readyAt[k]) return false;
            readyAt[k] = now + Interval;
            return true;
        }
    }
}
