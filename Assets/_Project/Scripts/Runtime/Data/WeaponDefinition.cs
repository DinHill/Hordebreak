using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>How a weapon attacks. Design: design/game-brief.md, "Weapons".</summary>
    public enum WeaponPattern
    {
        /// <summary>At the nearest enemy in range; several projectiles fan out across the spread. Holds fire with no target.</summary>
        AimedAtNearest,
        /// <summary>Evenly around the player, whether or not enemies are near.</summary>
        Radial,
        /// <summary>In the direction the player last moved, fanned across the spread.</summary>
        Facing,
        /// <summary>Projectiles circle the player at the orbit radius until they expire, hitting each enemy again every rehit interval.</summary>
        Orbit,
        /// <summary>No projectile: hits up to one random enemy per projectile within range, everything in the area radius around it.</summary>
        Strike,
        /// <summary>No projectile: a melee sweep of the spread's arc in the direction the player last moved, as far as the target range.</summary>
        Sweep,
        /// <summary>A zone that follows the player and hurts every enemy inside it every cooldown.</summary>
        Aura,
        /// <summary>Leaves a zone on up to one random enemy per projectile within range, hurting what stands in it for a while.</summary>
        Cloud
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
        [Tooltip("How far it looks for a target (aimed, strike, cloud; homing seeks this far), or how far a sweep reaches.")]
        [SerializeField, Min(0f)] private float targetRange = 14f;

        [Header("Projectile")]
        [SerializeField, Min(0f)] private float projectileSpeed = 15f;
        [SerializeField, Min(0.05f)] private float projectileLifetime = 1.5f;
        [SerializeField, Min(0.05f)] private float projectileRadius = 0.3f;
        [Tooltip("Degrees per second a projectile turns toward the nearest enemy. 0 = flies straight.")]
        [SerializeField, Min(0f)] private float homingTurnDegrees;
        [Tooltip("Orbit pattern: distance from the player.")]
        [SerializeField, Min(0f)] private float orbitRadius = 2f;
        [Tooltip("Seconds before a projectile can hit the same enemy again. 0 = once only (orbiting projectiles want this).")]
        [SerializeField, Min(0f)] private float rehitInterval;

        [Header("Area")]
        [Tooltip("Radius hurt around each hit: a projectile's blast, a strike, an aura or a cloud. 0 = a projectile hits one enemy.")]
        [SerializeField, Min(0f)] private float areaRadius;
        [Tooltip("Cloud pattern: seconds a cloud lasts.")]
        [SerializeField, Min(0f)] private float zoneDuration = 3f;
        [Tooltip("Cloud pattern: seconds between a cloud's hits. Auras hit every cooldown.")]
        [SerializeField, Min(0.05f)] private float zoneTickInterval = 0.5f;

        [Header("Look")]
        [Tooltip("The projectile: a voxel model whose nose points forward (+z); it turns to the flight direction.")]
        [SerializeField] private VoxelModel projectileModel;
        [Tooltip("The projectile model's size.")]
        [SerializeField, Min(0.1f)] private float projectileScale = 1f;
        [Tooltip("Height (units) the projectile flies at.")]
        [SerializeField, Min(0f)] private float projectileHeight = 0.45f;
        [Tooltip("Degrees per second the projectile turns about its own up axis as it flies (discs and orbs spin).")]
        [SerializeField] private float projectileSpin;
        [Tooltip("Aura and cloud patterns: the voxel model, built one unit across the radius and sized to the area radius.")]
        [SerializeField] private VoxelModel zoneModel;
        [Tooltip("Aura and cloud patterns: degrees per second the zone turns.")]
        [SerializeField] private float zoneSpin = 30f;
        [Tooltip("Aura and cloud patterns: how much the zone swells and shrinks, as a share of its size.")]
        [SerializeField, Range(0f, 0.5f)] private float zonePulse = 0.06f;
        [Tooltip("Aura and cloud patterns: swells per second.")]
        [SerializeField, Min(0f)] private float zonePulseRate = 1.2f;
        [Tooltip("Plays at the player each time the weapon fires.")]
        [SerializeField] private VfxCue castVfx = new VfxCue();
        [Tooltip("Plays where a projectile hits an enemy, or where a strike lands.")]
        [SerializeField] private VfxCue impactVfx = new VfxCue();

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
        public float HomingTurnDegrees => homingTurnDegrees;
        public float OrbitRadius => orbitRadius;
        public float RehitInterval => rehitInterval;
        public float AreaRadius => areaRadius;
        public float ZoneDuration => zoneDuration;
        public float ZoneTickInterval => zoneTickInterval;
        public VoxelModel ProjectileModel => projectileModel;
        public float ProjectileHeight => projectileHeight;
        public float ProjectileSpin => projectileSpin;
        public VoxelModel ZoneModel => zoneModel;
        public float ZoneSpin => zoneSpin;
        public float ZonePulse => zonePulse;
        public float ZonePulseRate => zonePulseRate;

        /// <summary>Whether it fires projectiles (aimed, radial, facing, orbit), as opposed to hitting directly or leaving zones.</summary>
        public bool UsesProjectiles => pattern <= WeaponPattern.Orbit;

        /// <summary>Whether it leaves zones (aura, cloud).</summary>
        public bool UsesZones => pattern == WeaponPattern.Aura || pattern == WeaponPattern.Cloud;
        public float ProjectileScale => projectileScale;
        public VfxCue CastVfx => castVfx;
        public VfxCue ImpactVfx => impactVfx;
    }
}
