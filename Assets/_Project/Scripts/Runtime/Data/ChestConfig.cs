using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>
    /// Chests: what elites and bosses drop, what they hold, and how they look and sound. Design: GDD, "Chests and rewards".
    /// </summary>
    [CreateAssetMenu(menuName = "Hordebreak/Chest Config", fileName = "ChestConfig")]
    public sealed class ChestConfig : ScriptableObject
    {
        [Tooltip("Chests on the ground at once; the pool is filled before play.")]
        [SerializeField, Min(1)] private int maxChests = 16;
        [Tooltip("Distance from the hero at which a chest opens.")]
        [SerializeField, Min(0.1f)] private float openRadius = 1.1f;
        [Tooltip("Seconds the reveal takes before Continue shows (any button skips it).")]
        [SerializeField, Min(0f)] private float revealSeconds = 1.5f;

        [Header("Contents")]
        [Tooltip("Chance an elite chest holds 3 items instead of 1.")]
        [SerializeField, Range(0f, 1f)] private float eliteThreeChance = 0.2f;
        [Tooltip("Chance a boss chest holds 5 items instead of 3.")]
        [SerializeField, Range(0f, 1f)] private float bossFiveChance = 0.3f;
        [SerializeField, Min(0)] private int eliteGoldMin = 10;
        [SerializeField, Min(0)] private int eliteGoldMax = 25;
        [SerializeField, Min(0)] private int bossGold = 50;
        [Tooltip("An item with nothing left to upgrade pays this much gold...")]
        [SerializeField, Min(0)] private int emptyItemGold = 25;
        [Tooltip("...and heals this much.")]
        [SerializeField, Min(0f)] private float emptyItemHeal = 20f;
        [Tooltip("Reroll charges a boss chest gives (GDD, \"Reroll, skip and banish\").")]
        [SerializeField, Min(0)] private int bossRerolls = 1;

        [Header("Look")]
        [SerializeField] private VoxelModel eliteModel;
        [SerializeField] private VoxelModel eliteOpenModel;
        [SerializeField] private VoxelModel bossModel;
        [SerializeField] private VoxelModel bossOpenModel;
        [Tooltip("The gold light pool and glint under each shut chest (0.1 readability): runs for an elite and a boss chest (ChestGlow).")]
        [SerializeField] private SpriteSheet glow;
        [Tooltip("Glints a second of a chest's light pool.")]
        [SerializeField, Min(0f)] private float glowRate = 0.7f;
        [Tooltip("Seconds an opened chest stays on the ground before it goes.")]
        [SerializeField, Min(0f)] private float openLinger = 2f;
        [SerializeField] private VfxCue openVfx = new VfxCue();
        [SerializeField] private VfxCue evolveVfx = new VfxCue();

        [Header("Sound")]
        [SerializeField] private SfxCue dropSfx = new SfxCue();
        [SerializeField] private SfxCue openSfx = new SfxCue();
        [SerializeField] private SfxCue itemSfx = new SfxCue();
        [SerializeField] private SfxCue evolveSfx = new SfxCue();

        public int MaxChests => maxChests;
        public float OpenRadius => openRadius;
        public float RevealSeconds => revealSeconds;
        public float EliteThreeChance => eliteThreeChance;
        public float BossFiveChance => bossFiveChance;
        public int EliteGoldMin => eliteGoldMin;
        public int EliteGoldMax => eliteGoldMax;
        public int BossGold => bossGold;
        public int EmptyItemGold => emptyItemGold;
        public int BossRerolls => bossRerolls;
        public float EmptyItemHeal => emptyItemHeal;
        public VoxelModel EliteModel => eliteModel;
        public VoxelModel EliteOpenModel => eliteOpenModel;
        public VoxelModel BossModel => bossModel;
        public VoxelModel BossOpenModel => bossOpenModel;
        public SpriteSheet Glow => glow;
        public float GlowRate => glowRate;
        public float OpenLinger => openLinger;
        public VfxCue OpenVfx => openVfx;
        public VfxCue EvolveVfx => evolveVfx;
        public SfxCue DropSfx => dropSfx;
        public SfxCue OpenSfx => openSfx;
        public SfxCue ItemSfx => itemSfx;
        public SfxCue EvolveSfx => evolveSfx;
    }
}
