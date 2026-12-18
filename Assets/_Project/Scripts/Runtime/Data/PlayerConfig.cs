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

        [Header("Second wind (the shop)")]
        [Tooltip("Share of max health a revive brings back.")]
        [SerializeField, Range(0.1f, 1f)] private float reviveHealthShare = 0.5f;
        [Tooltip("Seconds of invulnerability after a revive.")]
        [SerializeField, Min(0f)] private float reviveInvulnerability = 2f;

        [Header("Look")]
        [Tooltip("Looping sheets facing right; mirrored when the player moves left.")]
        [SerializeField] private SpriteSheet idleSprite;
        [SerializeField] private SpriteSheet runSprite;
        [Tooltip("The 3D voxel hero. When set it is drawn instead of the sprites.")]
        [SerializeField] private VoxelRig rig;
        [Tooltip("Degrees per second the 3D hero turns toward where it moves.")]
        [SerializeField, Min(1f)] private float turnSpeed = 900f;
        [Tooltip("How fast the 3D hero blends between standing and running, per second.")]
        [SerializeField, Min(0.1f)] private float gaitBlendSpeed = 8f;
        [Tooltip("0.1: seconds the hero takes to change on the spot when another is picked in the lobby (shrink, flash, spring back). 0 swaps at once.")]
        [SerializeField, Min(0f)] private float heroSwapSeconds = 0.5f;
        [Tooltip("0.1 readability: a flat ring drawn on the ground under the hero, so they are found at a glance. Empty: none.")]
        [SerializeField] private SpriteSheet heroRing;
        [Tooltip("The ring's size against its art (40 px, about 1.7 units across at 1).")]
        [SerializeField, Min(0.1f)] private float heroRingScale = 1f;

        public float MaxHealth => maxHealth;
        public float MoveSpeed => moveSpeed;
        public float PickupRadius => pickupRadius;
        public float Regeneration => regeneration;
        public float InvulnerabilitySeconds => invulnerabilitySeconds;
        public float Radius => radius;
        public float ReviveHealthShare => reviveHealthShare;
        public float ReviveInvulnerability => reviveInvulnerability;
        public SpriteSheet IdleSprite => idleSprite;
        public SpriteSheet RunSprite => runSprite;
        public VoxelRig Rig => rig;
        public float TurnSpeed => turnSpeed;
        public float GaitBlendSpeed => gaitBlendSpeed;
        public float HeroSwapSeconds => heroSwapSeconds;
        /// <summary>The flat ring under the hero (0.1), or null for none.</summary>
        public SpriteSheet HeroRing => heroRing;
        /// <summary>The hero ring's size against its art.</summary>
        public float HeroRingScale => heroRingScale;
    }
}
