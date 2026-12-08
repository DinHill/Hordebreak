using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>The player's starting stats.</summary>
    [CreateAssetMenu(menuName = "Hordebreak/Player Config", fileName = "PlayerConfig")]
    public sealed class PlayerConfig : ScriptableObject
    {
        [SerializeField, Min(1f)] private float maxHealth = 100f;
        [Tooltip("Units per second.")]
        [SerializeField, Min(0f)] private float moveSpeed = 5.5f;
        [Tooltip("XP gems inside this radius fly to the player.")]
        [SerializeField, Min(0f)] private float pickupRadius = 2.5f;
        [Tooltip("Health regenerated per second.")]
        [SerializeField, Min(0f)] private float regeneration;
        [Tooltip("Seconds of invulnerability after taking a hit.")]
        [SerializeField, Min(0f)] private float invulnerabilitySeconds = 0.4f;
        [Tooltip("Collision radius on the ground plane.")]
        [SerializeField, Min(0.05f)] private float radius = 0.5f;

        [Header("Look")]
        [Tooltip("Looping sheets facing right; mirrored when the player moves left.")]
        [SerializeField] private SpriteSheet idleSprite;
        [SerializeField] private SpriteSheet runSprite;

        public float MaxHealth => maxHealth;
        public float MoveSpeed => moveSpeed;
        public float PickupRadius => pickupRadius;
        public float Regeneration => regeneration;
        public float InvulnerabilitySeconds => invulnerabilitySeconds;
        public float Radius => radius;
        public SpriteSheet IdleSprite => idleSprite;
        public SpriteSheet RunSprite => runSprite;
    }
}
