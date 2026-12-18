using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>XP gems: how they look, how they fly to the player and how many can lie around.</summary>
    [CreateAssetMenu(menuName = "Hordebreak/Pickup Config", fileName = "PickupConfig")]
    public sealed class PickupConfig : ScriptableObject
    {
        [Tooltip("Gems on the ground at once. Past it, new XP merges into an existing gem.")]
        [SerializeField, Min(1)] private int maxGems = 400;
        [Tooltip("Speed (units per second) of a gem flying to the player.")]
        [SerializeField, Min(0f)] private float magnetSpeed = 14f;
        [Tooltip("Distance at which a flying gem is collected.")]
        [SerializeField, Min(0.05f)] private float collectRadius = 0.6f;
        [Tooltip("The gem: a glowing voxel crystal (tools/voxelart/build.py, XpGem).")]
        [SerializeField] private VoxelModel model;
        [Tooltip("Gems worth at least this much XP are drawn bigger.")]
        [SerializeField, Min(1)] private int bigGemValue = 5;
        [Tooltip("A big gem's size against a small one's.")]
        [SerializeField, Min(1f)] private float bigGemScale = 1.6f;
        [Tooltip("Degrees per second a gem turns.")]
        [SerializeField] private float spinSpeed = 120f;
        [Tooltip("Height (units) a gem hovers at, before its bob.")]
        [SerializeField, Min(0f)] private float hoverHeight = 0.2f;
        [Tooltip("How far (units) a gem bobs up and down.")]
        [SerializeField, Min(0f)] private float bobHeight = 0.08f;
        [Tooltip("Bobs per second.")]
        [SerializeField, Min(0f)] private float bobRate = 0.6f;
        [Tooltip("The light pool under each gem (0.1 readability): one looping run (tools/pixelart, GemGlow).")]
        [SerializeField] private SpriteSheet glow;
        [Tooltip("Breaths a second of a gem's light pool.")]
        [SerializeField, Min(0f)] private float glowRate = 0.7f;

        public int MaxGems => maxGems;
        public float MagnetSpeed => magnetSpeed;
        public float CollectRadius => collectRadius;
        public VoxelModel Model => model;
        public int BigGemValue => bigGemValue;
        public float BigGemScale => bigGemScale;
        public float SpinSpeed => spinSpeed;
        public float HoverHeight => hoverHeight;
        public float BobHeight => bobHeight;
        public float BobRate => bobRate;
        public SpriteSheet Glow => glow;
        public float GlowRate => glowRate;
    }
}
