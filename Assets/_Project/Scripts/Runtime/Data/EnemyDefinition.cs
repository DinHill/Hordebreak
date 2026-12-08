using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>One enemy type: its stats, its drop and how it is drawn (instanced, no GameObject).</summary>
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
        [SerializeField] private Mesh mesh;
        [Tooltip("Must have GPU instancing enabled.")]
        [SerializeField] private Material material;
        [SerializeField] private Vector3 scale = Vector3.one;

        public string DisplayName => displayName;
        public float MaxHealth => maxHealth;
        public float MoveSpeed => moveSpeed;
        public float ContactDamage => contactDamage;
        public float Radius => radius;
        public int XpDrop => xpDrop;
        public Mesh Mesh => mesh;
        public Material Material => material;
        public Vector3 Scale => scale;
    }
}
