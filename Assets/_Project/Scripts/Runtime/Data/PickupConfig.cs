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
        [Tooltip("A looping sheet for a gem on the ground.")]
        [SerializeField] private SpriteSheet sprite;
        [Tooltip("Gems worth at least this much XP are drawn at twice the size.")]
        [SerializeField, Min(1)] private int bigGemValue = 5;

        public int MaxGems => maxGems;
        public float MagnetSpeed => magnetSpeed;
        public float CollectRadius => collectRadius;
        public SpriteSheet Sprite => sprite;
        public int BigGemValue => bigGemValue;
    }
}
