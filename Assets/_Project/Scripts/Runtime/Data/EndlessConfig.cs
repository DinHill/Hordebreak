using Hordebreak.Core;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>
    /// Dawn and endless mode (GDD: "End of run and endless mode"; numbers: balance sheet, Run_Globals, under the same
    /// names). At the run's length with no boss alive dawn breaks: a bell, the horde turns to ash, a short harvest, then
    /// the hero leaves (the win) or stays the night. The night loops the wave table from <see cref="LoopStart"/>, each loop
    /// tougher and richer, until the Sexton comes. A run without one (the lobby) simply ends at its length.
    /// <code>
    /// EndlessTimings t = config.Endless.TimingsFor(config.RunDuration);
    /// float waveTime = EndlessLoop.WaveTime(session.Elapsed, t);
    /// </code>
    /// </summary>
    [CreateAssetMenu(menuName = "Hordebreak/Endless Config", fileName = "EndlessConfig")]
    public sealed class EndlessConfig : ScriptableObject
    {
        [Header("Dawn")]
        [Tooltip("Seconds of harvest after the horde turns to ash: the clock stops, the gems fly in, level-ups still come.")]
        [SerializeField, Min(0f)] private float harvestSeconds = 10f;
        [Tooltip("The dawn bell, when the horde turns to ash.")]
        [SerializeField] private SfxCue dawnSfx = new SfxCue();
        [Tooltip("Each monster turning to ash at dawn.")]
        [SerializeField] private VfxCue ashVfx = new VfxCue();

        [Header("Loops")]
        [Tooltip("Wave-table seconds each loop starts from (5:00: the second half of the run).")]
        [SerializeField, Min(0f)] private float loopStart = 300f;
        [Tooltip("Seconds one loop lasts.")]
        [SerializeField, Min(1f)] private float loopLength = 300f;
        [Tooltip("Enemy health per loop: x(1 + this x loop).")]
        [SerializeField, Min(0f)] private float healthPerLoop = 0.5f;
        [Tooltip("Gold per loop: the night's gold x(1 + this x the last loop reached).")]
        [SerializeField, Min(0f)] private float goldPerLoop = 0.25f;
        [Tooltip("A bell as each new loop starts.")]
        [SerializeField] private SfxCue loopSfx = new SfxCue();

        [Header("The Sexton")]
        [Tooltip("Run seconds the Sexton comes at (20:00).")]
        [SerializeField, Min(1f)] private float sextonTime = 1200f;
        [Tooltip("The Sexton's speed against the hero's base speed (before any upgrade): it always gains.")]
        [SerializeField, Min(0.1f)] private float sextonSpeed = 1.5f;
        [Tooltip("The Sexton's body: touching it ends the run.")]
        [SerializeField, Min(0.1f)] private float sextonRadius = 0.6f;
        [Tooltip("Units from the hero the Sexton appears at, outside the view.")]
        [SerializeField, Min(1f)] private float sextonDistance = 24f;
        [Tooltip("The gaunt bell-ringer (a voxel rig).")]
        [SerializeField] private VoxelRig sextonRig;
        [Tooltip("The rig's scale.")]
        [SerializeField, Min(0.1f)] private float sextonScale = 1.3f;
        [Tooltip("The toll as the Sexton comes.")]
        [SerializeField] private SfxCue sextonArriveSfx = new SfxCue();
        [Tooltip("The hand bell as it walks: rung every bell gap, faster as it nears.")]
        [SerializeField] private SfxCue sextonBellSfx = new SfxCue();
        [Tooltip("Seconds between rings when the Sexton is far, and when it is near.")]
        [SerializeField, Min(0.1f)] private float bellGapFar = 2.4f;
        [SerializeField, Min(0.1f)] private float bellGapNear = 0.7f;
        [Tooltip("Units at which the bell rings fastest.")]
        [SerializeField, Min(1f)] private float bellNearDistance = 6f;
        [Tooltip("The Sexton's arrival, round where it appears.")]
        [SerializeField] private VfxCue sextonArriveVfx = new VfxCue();

        public float HarvestSeconds => harvestSeconds;
        public SfxCue DawnSfx => dawnSfx;
        public VfxCue AshVfx => ashVfx;
        public SfxCue LoopSfx => loopSfx;
        public float SextonSpeed => sextonSpeed;
        public float SextonRadius => sextonRadius;
        public float SextonDistance => sextonDistance;
        public VoxelRig SextonRig => sextonRig;
        public float SextonScale => sextonScale;
        public SfxCue SextonArriveSfx => sextonArriveSfx;
        public SfxCue SextonBellSfx => sextonBellSfx;
        public float BellGapFar => bellGapFar;
        public float BellGapNear => bellGapNear;
        public float BellNearDistance => bellNearDistance;
        public VfxCue SextonArriveVfx => sextonArriveVfx;

        /// <summary>The loop numbers for <see cref="EndlessLoop"/>, for a run of <paramref name="runLength"/> seconds.</summary>
        public EndlessTimings TimingsFor(float runLength) => new EndlessTimings
        {
            RunLength = runLength, LoopStart = loopStart, LoopLength = loopLength, HealthPerLoop = healthPerLoop,
            GoldPerLoop = goldPerLoop, SextonTime = sextonTime
        };
    }
}
