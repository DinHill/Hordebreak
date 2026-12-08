using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>How a weapon aims its projectiles.</summary>
    public enum WeaponPattern
    {
        /// <summary>At the nearest enemy in range; several projectiles fan out across the spread. Holds fire with no target.</summary>
        AimedAtNearest,
        /// <summary>Evenly around the player, whether or not enemies are near.</summary>
        Radial,
        /// <summary>In the direction the player last moved, fanned across the spread.</summary>
        Facing
    }

    /// <summary>One auto-firing weapon. The player's <c>PlayerStats</c> multipliers apply on top.</summary>
    [CreateAssetMenu(menuName = "Hordebreak/Weapon", fileName = "Weapon")]
    public sealed class WeaponDefinition : ScriptableObject
    {
        [SerializeField] private string displayName = "Weapon";
        [SerializeField, TextArea] private string description = "";
        [SerializeField] private WeaponPattern pattern = WeaponPattern.AimedAtNearest;
        [SerializeField, Min(0f)] private float damage = 10f;
        [Tooltip("Seconds between shots.")]
        [SerializeField, Min(0.05f)] private float cooldown = 1f;
        [SerializeField, Min(1)] private int projectiles = 1;
        [Tooltip("Degrees the projectiles fan across (aimed and facing patterns).")]
        [SerializeField, Range(0f, 360f)] private float spreadDegrees = 15f;
        [Tooltip("Extra enemies each projectile passes through (0 = stops at the first hit).")]
        [SerializeField, Min(0)] private int pierce;
        [Tooltip("Aimed pattern only: how far it looks for a target.")]
        [SerializeField, Min(0f)] private float targetRange = 14f;

        [Header("Projectile")]
        [SerializeField, Min(0f)] private float projectileSpeed = 15f;
        [SerializeField, Min(0.05f)] private float projectileLifetime = 1.5f;
        [SerializeField, Min(0.05f)] private float projectileRadius = 0.3f;
        [SerializeField] private Mesh mesh;
        [Tooltip("Must have GPU instancing enabled.")]
        [SerializeField] private Material material;
        [SerializeField] private Vector3 scale = new Vector3(0.4f, 0.4f, 0.4f);

        public string DisplayName => displayName;
        public string Description => description;
        public WeaponPattern Pattern => pattern;
        public float Damage => damage;
        public float Cooldown => cooldown;
        public int Projectiles => projectiles;
        public float SpreadDegrees => spreadDegrees;
        public int Pierce => pierce;
        public float TargetRange => targetRange;
        public float ProjectileSpeed => projectileSpeed;
        public float ProjectileLifetime => projectileLifetime;
        public float ProjectileRadius => projectileRadius;
        public Mesh Mesh => mesh;
        public Material Material => material;
        public Vector3 Scale => scale;
    }
}
