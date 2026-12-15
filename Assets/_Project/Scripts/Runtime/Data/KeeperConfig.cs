using System.Collections.Generic;
using Hordebreak.Core;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>
    /// The Graveyard keepers' tuning (GDD: "Graveyard keepers"; numbers: balance sheet, Keepers tab, under the same names):
    /// when keepers rise and where, how long they wait, the ring and the grace, the trial lengths, the curses and rewards
    /// tables, the keeper's gold, and how a keeper looks and sounds. A run without one (the lobby) has no keepers.
    /// KeeperService runs them from it.
    /// <code>
    /// KeeperSchedule schedule = KeeperSchedule.Roll(session.Random, config.Timings);
    /// KeeperDeal light = KeeperRules.Draw(DealTier.Light, config.Curses, config.Rewards, context, taken, session.Random);
    /// </code>
    /// </summary>
    [CreateAssetMenu(menuName = "Hordebreak/Keeper Config", fileName = "KeeperConfig")]
    public sealed class KeeperConfig : ScriptableObject
    {
        [Header("Schedule")]
        [Tooltip("Run seconds where each keeper's window opens: one keeper per window.")]
        [SerializeField] private float[] windowStarts = { 60f, 240f, 420f };
        [Tooltip("Seconds each window stays open: the keeper rises at a random moment inside it.")]
        [SerializeField] private float[] windowLengths = { 120f, 120f, 60f };
        [Tooltip("Endless mode: seconds into each loop its keeper's window opens, and how long it stays open (one keeper a loop).")]
        [SerializeField, Min(0f)] private float endlessWindowStart = 60f;
        [SerializeField, Min(0f)] private float endlessWindowLength = 120f;
        [Tooltip("Seconds a keeper takes to rise out of the ground (and to sink back).")]
        [SerializeField, Min(0.1f)] private float riseTime = 1.5f;

        [Header("Spot")]
        [Tooltip("Shortest and longest distance from the hero a keeper rises at.")]
        [SerializeField, Min(0f)] private float spotMinDistance = 15f;
        [SerializeField, Min(0f)] private float spotMaxDistance = 25f;
        [Tooltip("Tries for open ground (no cliff, inside the arena) before taking the last open one.")]
        [SerializeField, Range(1, 32)] private int spotTries = 8;

        [Header("Wait and offer")]
        [Tooltip("Seconds a keeper waits for the hero (from when it starts rising) before it sinks.")]
        [SerializeField, Min(1f)] private float waitTime = 45f;
        [Tooltip("Units from the altar at which the deal panel opens.")]
        [SerializeField, Min(0.1f)] private float reachRadius = 1.5f;
        [Tooltip("Seconds the deal panel ignores input after it opens, so a held key does not take a deal.")]
        [SerializeField, Min(0f)] private float choiceInputDelay = 0.35f;

        [Header("Trial")]
        [Tooltip("Radius of the ring round the altar the hero must hold.")]
        [SerializeField, Min(1f)] private float ringRadius = 6f;
        [Tooltip("Seconds the hero may be outside the ring before the trial breaks.")]
        [SerializeField, Min(0f)] private float graceTime = 1.5f;
        [SerializeField, Min(1f)] private float lightTrialTime = 45f;
        [SerializeField, Min(1f)] private float heavyTrialTime = 60f;

        [Header("Curses and rewards")]
        [Tooltip("The curses table: each curse's deal, strength (see KeeperCurseEntry.Value) and weight.")]
        [SerializeField] private KeeperCurseEntry[] curses = KeeperRules.DefaultCurses;
        [Tooltip("The rewards table: each reward's deal, amount (free picks) and weight.")]
        [SerializeField] private KeeperRewardEntry[] rewards = KeeperRules.DefaultRewards;

        [Header("Pay")]
        [Tooltip("The keeper's gold: this plus goldPerMinute for each whole minute on the clock.")]
        [SerializeField, Min(0)] private int goldBase = 20;
        [SerializeField, Min(0)] private int goldPerMinute = 10;
        [Tooltip("Gold the bonus pays when nothing owned can be upgraded.")]
        [SerializeField, Min(0)] private int bonusFallbackGold = 25;
        [Tooltip("What a reward that can no longer be paid pays instead: gold and a heal.")]
        [SerializeField, Min(0)] private int unpayableGold = 25;
        [SerializeField, Min(0f)] private float unpayableHeal = 20f;

        [Header("Look")]
        [Tooltip("The hooded keeper (a voxel rig), standing behind its altar.")]
        [SerializeField] private VoxelRig keeperRig;
        [Tooltip("The grave altar with its candles (a voxel model).")]
        [SerializeField] private VoxelModel altarModel;
        [Tooltip("Units behind the altar (away from the camera) the keeper stands.")]
        [SerializeField, Min(0f)] private float keeperBehind = 0.75f;
        [Tooltip("Units the keeper and the altar start below the ground before they rise.")]
        [SerializeField, Min(0f)] private float sinkDepth = 2.4f;
        [Tooltip("The trial ring on the ground (flat): frame i is i / (frames - 1) of the trial spent.")]
        [SerializeField] private SpriteSheet ringSheet;
        [Tooltip("Seconds a flash of the ring lasts while the hero is outside it.")]
        [SerializeField, Min(0.02f)] private float ringFlashSeconds = 0.12f;
        [Tooltip("The violet glow round the altar while the keeper is up (a blend sheet, flat).")]
        [SerializeField] private VfxCue riseVfx = new VfxCue();
        [Tooltip("The keeper crumbling when a trial breaks.")]
        [SerializeField] private VfxCue breakVfx = new VfxCue();

        [Header("Sound")]
        [SerializeField] private SfxCue riseSfx = new SfxCue();
        [SerializeField] private SfxCue dealSfx = new SfxCue();
        [Tooltip("Ticks while the hero is outside the ring.")]
        [SerializeField] private SfxCue outsideSfx = new SfxCue();
        [Tooltip("Seconds between outside ticks.")]
        [SerializeField, Min(0.05f)] private float outsideTickGap = 0.3f;
        [SerializeField] private SfxCue passSfx = new SfxCue();
        [SerializeField] private SfxCue breakSfx = new SfxCue();

        public float RiseTime => riseTime;
        public float SpotMinDistance => spotMinDistance;
        public float SpotMaxDistance => Mathf.Max(spotMinDistance, spotMaxDistance);
        public int SpotTries => spotTries;
        public float WaitTime => waitTime;
        public float ReachRadius => reachRadius;
        public float ChoiceInputDelay => choiceInputDelay;
        public float RingRadius => ringRadius;
        public float GraceTime => graceTime;
        public IReadOnlyList<KeeperCurseEntry> Curses => curses;
        public IReadOnlyList<KeeperRewardEntry> Rewards => rewards;
        public int GoldBase => goldBase;
        public int GoldPerMinute => goldPerMinute;
        public int BonusFallbackGold => bonusFallbackGold;
        public int UnpayableGold => unpayableGold;
        public float UnpayableHeal => unpayableHeal;
        public VoxelRig KeeperRig => keeperRig;
        public VoxelModel AltarModel => altarModel;
        public float KeeperBehind => keeperBehind;
        public float SinkDepth => sinkDepth;
        public SpriteSheet RingSheet => ringSheet;
        public float RingFlashSeconds => ringFlashSeconds;
        public VfxCue RiseVfx => riseVfx;
        public VfxCue BreakVfx => breakVfx;
        public SfxCue RiseSfx => riseSfx;
        public SfxCue DealSfx => dealSfx;
        public SfxCue OutsideSfx => outsideSfx;
        public float OutsideTickGap => outsideTickGap;
        public SfxCue PassSfx => passSfx;
        public SfxCue BreakSfx => breakSfx;

        /// <summary>The schedule and trial numbers for <see cref="KeeperSchedule"/> and <see cref="KeeperTrial"/>.</summary>
        public KeeperTimings Timings => new KeeperTimings
        {
            WindowStarts = windowStarts, WindowLengths = windowLengths, RiseTime = riseTime, WaitTime = waitTime,
            RingRadius = ringRadius, GraceTime = graceTime, LightTrialTime = lightTrialTime, HeavyTrialTime = heavyTrialTime,
            EndlessWindowStart = endlessWindowStart, EndlessWindowLength = endlessWindowLength
        };
    }
}
