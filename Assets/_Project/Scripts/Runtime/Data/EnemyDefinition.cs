using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>One enemy type: its stats, its drop, its pixel art and its effects (drawn instanced, no GameObject).</summary>
    [CreateAssetMenu(menuName = "Hordebreak/Enemy", fileName = "Enemy")]
    public sealed class EnemyDefinition : ScriptableObject
    {
        [SerializeField] private string displayName = "Enemy";
        [SerializeField, Min(1f)] private float maxHealth = 10f;
        [Tooltip("Units per second toward the player.")]
        [SerializeField, Min(0f)] private float moveSpeed = 2f;
        [Tooltip("Damage per touch. The player's invulnerability window spaces out repeated touches.")]
        [SerializeField, Min(0f)] private float contactDamage = 5f;
        [Tooltip("Collision radius on the ground plane.")]
        [SerializeField, Min(0.05f)] private float radius = 0.5f;
        [Tooltip("XP in the gem it drops.")]
        [SerializeField, Min(0)] private int xpDrop = 1;

        [Header("Look")]
        [Tooltip("A looping sheet. It is mirrored to face the player.")]
        [SerializeField] private SpriteSheet sprite;
        [Tooltip("Art pixel scale: whole numbers keep the pixels square (2 = a big brute).")]
        [SerializeField, Min(1f)] private float spriteScale = 1f;
        [Tooltip("The 3D voxel monster. When set it is drawn instead of the sprite, at the same scale, facing the player.")]
        [SerializeField] private VoxelRig rig;
        [Tooltip("Arrives with a boss entrance: its spawn effect and a camera shake.")]
        [SerializeField] private bool isBoss;
        [SerializeField] private VfxCue spawnVfx = new VfxCue();
        [SerializeField] private VfxCue deathVfx = new VfxCue();

        public string DisplayName => displayName;
        public float MaxHealth => maxHealth;
        public float MoveSpeed => moveSpeed;
        public float ContactDamage => contactDamage;
        public float Radius => radius;
        public int XpDrop => xpDrop;
        public SpriteSheet Sprite => sprite;
        public float SpriteScale => spriteScale;
        public VoxelRig Rig => rig;
        public bool IsBoss => isBoss;
        public VfxCue SpawnVfx => spawnVfx;
        public VfxCue DeathVfx => deathVfx;
    }
}
