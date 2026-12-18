using Hordebreak.Core;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>
    /// Breakable lanterns, floor food and the Vacuum (GDD: "Planned pickups"; numbers: balance sheet, Pickups tab, under the
    /// same names). A few lanterns in the stage's style stand just outside the view; any weapon breaks one (each is a
    /// stationary enemy with 1 health, the run's <see cref="RunConfig.LanternEnemy"/>), and it drops food, gold or, rarely,
    /// the Vacuum (<see cref="LanternRules.Roll"/>). LanternService runs them from it. A run without one (the lobby) has none.
    /// <code>
    /// if (LanternRules.ShouldLight(standing, sinceLast, config.Odds)) Light();
    /// LanternDrop drop = LanternRules.Roll(random, session.Elapsed, lastVacuumAt, config.Odds);
    /// </code>
    /// </summary>
    [CreateAssetMenu(menuName = "Hordebreak/Lantern Config", fileName = "LanternConfig")]
    public sealed class LanternConfig : ScriptableObject
    {
        [Header("Lighting")]
        [Tooltip("Lanterns standing at once.")]
        [SerializeField, Min(0)] private int maxLanterns = 6;
        [Tooltip("Seconds between new lanterns while fewer than the most stand.")]
        [SerializeField, Min(1f)] private float interval = 20f;
        [Tooltip("Shortest and longest distance from the hero a lantern is lit at: just outside the view.")]
        [SerializeField, Min(1f)] private float lightMinDistance = 16f;
        [SerializeField, Min(1f)] private float lightMaxDistance = 22f;
        [Tooltip("A lantern or a drop this far from the hero is taken away (the hero has moved on).")]
        [SerializeField, Min(5f)] private float removeDistance = 45f;
        [Tooltip("Tries for open ground before giving up on a lantern this time.")]
        [SerializeField, Range(1, 16)] private int spotTries = 6;

        [Header("Drops")]
        [SerializeField, Min(0f)] private float foodWeight = 0.6f;
        [SerializeField, Min(0f)] private float goldWeight = 0.3f;
        [SerializeField, Min(0f)] private float vacuumWeight = 0.1f;
        [Tooltip("Run seconds before which no Vacuum drops (food instead).")]
        [SerializeField, Min(0f)] private float vacuumEarliest = 180f;
        [Tooltip("Seconds after a Vacuum before the next can drop (food instead).")]
        [SerializeField, Min(0f)] private float vacuumCooldown = 180f;
        [Tooltip("Health the food heals. At full health the hero leaves it lying.")]
        [SerializeField, Min(0f)] private float foodHeal = 30f;
        [Tooltip("Gold a gold drop is worth.")]
        [SerializeField, Min(0)] private int gold = 5;

        [Header("Pickups")]
        [Tooltip("Drops lying at once; past it the oldest goes.")]
        [SerializeField, Min(1)] private int maxDrops = 12;
        [Tooltip("Units from the hero's body at which a drop is picked up (touch: the gem magnet does not pull them).")]
        [SerializeField, Min(0.05f)] private float touchRadius = 0.5f;
        [SerializeField] private VoxelModel foodModel;
        [SerializeField] private VoxelModel goldModel;
        [SerializeField] private VoxelModel vacuumModel;
        [Tooltip("Height (units) a drop hovers at, how far it bobs, and how fast it turns (degrees per second).")]
        [SerializeField, Min(0f)] private float hoverHeight = 0.15f;
        [SerializeField, Min(0f)] private float bobHeight = 0.08f;
        [SerializeField] private float spinSpeed = 90f;
        [Tooltip("How much bigger a drop is drawn than its model, so it reads among gems on the ground.")]
        [SerializeField, Min(0.1f)] private float dropScale = 2.4f;
        [Tooltip("The light pool and glint under each drop (0.1 readability): runs for food, gold and the Vacuum (DropGlow).")]
        [SerializeField] private SpriteSheet dropGlow;
        [Tooltip("Glints a second of a drop's light pool.")]
        [SerializeField, Min(0f)] private float glowRate = 0.8f;
        [SerializeField] private SfxCue eatSfx = new SfxCue();
        [SerializeField] private SfxCue goldSfx = new SfxCue();
        [Tooltip("The Vacuum's pull: every gem on the map flies to the hero.")]
        [SerializeField] private SfxCue vacuumSfx = new SfxCue();
        [SerializeField] private VfxCue vacuumVfx = new VfxCue();

        public int MaxLanterns => maxLanterns;
        public float LightMinDistance => lightMinDistance;
        public float LightMaxDistance => Mathf.Max(lightMinDistance, lightMaxDistance);
        public float RemoveDistance => removeDistance;
        public int SpotTries => spotTries;
        public float FoodHeal => foodHeal;
        public int Gold => gold;
        public int MaxDrops => maxDrops;
        public float TouchRadius => touchRadius;
        public VoxelModel FoodModel => foodModel;
        public VoxelModel GoldModel => goldModel;
        public VoxelModel VacuumModel => vacuumModel;
        public float HoverHeight => hoverHeight;
        public float BobHeight => bobHeight;
        public float SpinSpeed => spinSpeed;
        public float DropScale => dropScale;
        public SpriteSheet DropGlow => dropGlow;
        public float GlowRate => glowRate;
        public SfxCue EatSfx => eatSfx;
        public SfxCue GoldSfx => goldSfx;
        public SfxCue VacuumSfx => vacuumSfx;
        public VfxCue VacuumVfx => vacuumVfx;

        /// <summary>The lighting and drop numbers for <see cref="LanternRules"/>.</summary>
        public LanternOdds Odds => new LanternOdds
        {
            MaxStanding = maxLanterns, Interval = interval, FoodWeight = foodWeight, GoldWeight = goldWeight,
            VacuumWeight = vacuumWeight, VacuumEarliest = vacuumEarliest, VacuumCooldown = vacuumCooldown
        };
    }
}
