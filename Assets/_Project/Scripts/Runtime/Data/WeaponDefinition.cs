using System.Collections.Generic;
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

    /// <summary>
    /// What a weapon is made of, for the things that treat it differently (GDD: "Weather system": rain makes Lightning
    /// weapons fire more often and Fire weapons hit softer). Set by the content builder, so nothing matches weapons by name.
    /// </summary>
    public enum WeaponElement
    {
        None,
        Fire,
        Lightning
    }

    /// <summary>One auto-firing weapon. The player's <c>PlayerStats</c> multipliers apply on top.</summary>
    [CreateAssetMenu(menuName = "Hordebreak/Weapon", fileName = "Weapon")]
    public sealed class WeaponDefinition : ScriptableObject
    {
        [SerializeField] private string displayName = "Weapon";
        [SerializeField, TextArea] private string description = "";
        [SerializeField] private WeaponPattern pattern = WeaponPattern.AimedAtNearest;
        [Tooltip("Fire or Lightning: the weather treats these differently. None for the rest.")]
        [SerializeField] private WeaponElement element = WeaponElement.None;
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

        [Header("Levels and evolution")]
        [Tooltip("Level 2, 3 and so on: each adds its step on top of the one before. Level 1 is the base weapon.")]
        [SerializeField] private List<WeaponLevelStep> levels = WeaponLevelStep.DefaultTable();
        [Tooltip("What it becomes in a boss chest at its top level, if the hero owns its partner passive.")]
        [SerializeField] private WeaponDefinition evolution;
        [Tooltip("The passive it needs to evolve.")]
        [SerializeField] private UpgradeDefinition partner;
        [Tooltip("An evolved weapon: it has no levels left and never evolves again.")]
        [SerializeField] private bool isEvolution;

        [Header("Extras (evolutions)")]
        [Tooltip("Fires this many more times after each attack, a repeat interval apart (a second ring).")]
        [SerializeField, Min(0)] private int repeats;
        [Tooltip("Seconds between repeats.")]
        [SerializeField, Min(0.02f)] private float repeatInterval = 0.25f;
        [Tooltip("Degrees each repeat turns the volley (a reversed ring sits between the first one's bolts).")]
        [SerializeField] private float repeatTurn;
        [Tooltip("Health the hero regains for each enemy an aura or cloud tick hurts, at most once per enemy per tick.")]
        [SerializeField, Min(0f)] private float healPerHit;
        [Tooltip("Hits slow enemies to this share of their speed for the slow seconds (0 = no slow; 0.7 = 30% slower).")]
        [SerializeField, Range(0f, 1f)] private float slowTo = 1f;
        [SerializeField, Min(0f)] private float slowSeconds = 0.6f;
        [Tooltip("+% pickup radius while the hero owns it (a lantern that draws gems).")]
        [SerializeField, Min(0f)] private float pickupRadiusBonus;
        [Tooltip("Projectiles that also strike one more enemy near each one they hit, for this share of the damage (0 = off).")]
        [SerializeField, Min(0f)] private float chainShare;

        [Header("Look")]
        [Tooltip("The projectile's energy: a looping pixel art sheet facing right, standing up to the camera and rolled to " +
                 "the flight direction on screen (bolts, flame, orbs). Drawn with the voxel model when both are set.")]
        [SerializeField] private SpriteSheet projectileSprite;
        [Tooltip("The projectile sprite's art pixel scale: 1 = the sheet's own size.")]
        [SerializeField, Min(0.25f)] private float projectileSpriteScale = 1f;
        [Tooltip("The projectile's solid body: a voxel model whose nose points forward (+z); it turns to the flight direction. " +
                 "Leave empty for a projectile that is all energy (its sprite).")]
        [SerializeField] private VoxelModel projectileModel;
        [Tooltip("The projectile model's size.")]
        [SerializeField, Min(0.1f)] private float projectileScale = 1f;
        [Tooltip("Height (units) the projectile flies at.")]
        [SerializeField, Min(0f)] private float projectileHeight = 0.45f;
        [Tooltip("Degrees per second the projectile turns about its own up axis as it flies (discs and orbs spin).")]
        [SerializeField] private float projectileSpin;
        [Tooltip("Degrees per second the projectile rolls about its flight direction (shards and rockets turn as they fly).")]
        [SerializeField] private float projectileRoll;
        [Tooltip("More frames after the projectile model, cycled in order with it: a bolt that crackles, fire that roils.")]
        [SerializeField] private VoxelModel[] projectileFrames = new VoxelModel[0];
        [Tooltip("Frames per second through the projectile model and its frames.")]
        [SerializeField, Min(0f)] private float projectileFrameRate = 12f;
        [Tooltip("How much the projectile swells and shrinks as it flies, as a share of its size.")]
        [SerializeField, Range(0f, 0.5f)] private float projectilePulse;
        [Tooltip("Swells per second.")]
        [SerializeField, Min(0f)] private float projectilePulseRate = 6f;
        [Tooltip("What the projectile leaves behind as it flies: sparks, embers, frost, smoke. Layers draw together.")]
        [SerializeField] private List<TrailLayer> trail = new List<TrailLayer>();
        [Tooltip("Aura and cloud patterns: the looping pixel art sheet, sized to the area radius (flat or upright is the sheet's call).")]
        [SerializeField] private SpriteSheet zoneSprite;
        [Tooltip("Aura and cloud patterns: the voxel model, built one unit across the radius and sized to the area radius. " +
                 "Drawn with the sprite when both are set.")]
        [SerializeField] private VoxelModel zoneModel;
        [Tooltip("Aura and cloud patterns: degrees per second the zone turns.")]
        [SerializeField] private float zoneSpin = 30f;
        [Tooltip("Aura and cloud patterns: how much the zone swells and shrinks, as a share of its size.")]
        [SerializeField, Range(0f, 0.5f)] private float zonePulse = 0.06f;
        [Tooltip("Aura and cloud patterns: swells per second.")]
        [SerializeField, Min(0f)] private float zonePulseRate = 1.2f;
        [Tooltip("Plays at the player each time the weapon fires.")]
        [SerializeField] private VfxCue castVfx = new VfxCue();
        [Tooltip("The HUD and card icon (16 x 16 pixel art).")]
        [SerializeField] private Texture2D icon;
        [SerializeField] private SfxCue fireSfx = new SfxCue();
        [SerializeField] private SfxCue hitSfx = new SfxCue();
        [Tooltip("Plays where a projectile hits an enemy, or where a strike lands.")]
        [SerializeField] private VfxCue impactVfx = new VfxCue();
        [Tooltip("Plays where a projectile runs out of time without being used up, so it fizzles instead of vanishing.")]
        [SerializeField] private VfxCue expireVfx = new VfxCue();

        public string DisplayName => displayName;
        public Texture2D Icon => icon;
        public SfxCue FireSfx => fireSfx;
        public SfxCue HitSfx => hitSfx;
        public IReadOnlyList<WeaponLevelStep> Levels => isEvolution ? NoLevels : levels;
        public WeaponDefinition Evolution => isEvolution ? null : evolution;
        public UpgradeDefinition Partner => partner;
        public bool IsEvolution => isEvolution;
        public int Repeats => repeats;
        public float RepeatInterval => repeatInterval;
        public float RepeatTurn => repeatTurn;
        public float HealPerHit => healPerHit;
        public float SlowTo => slowTo;
        public float SlowSeconds => slowSeconds;
        public bool Slows => slowTo < 1f && slowSeconds > 0f;
        public float PickupRadiusBonus => pickupRadiusBonus;
        public float ChainShare => chainShare;

        private static readonly List<WeaponLevelStep> NoLevels = new List<WeaponLevelStep>();
        public string Description => description;
        public WeaponPattern Pattern => pattern;
        public WeaponElement Element => element;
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
        public SpriteSheet ProjectileSprite => projectileSprite;
        public float ProjectileSpriteScale => projectileSpriteScale;
        public SpriteSheet ZoneSprite => zoneSprite;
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
        public VfxCue ExpireVfx => expireVfx;
        public float ProjectileRoll => projectileRoll;
        public float ProjectileFrameRate => projectileFrameRate;
        public float ProjectilePulse => projectilePulse;
        public float ProjectilePulseRate => projectilePulseRate;
        public IReadOnlyList<TrailLayer> Trail => trail;

        /// <summary>The projectile model plus its extra frames: 1 when it has none.</summary>
        public int ProjectileFrameCount => 1 + (projectileFrames?.Length ?? 0);

        /// <summary>
        /// Frame <paramref name="index"/> of the projectile (0 = the projectile model), wrapping round. A missing extra
        /// frame falls back to the projectile model.
        /// <code>VoxelModel model = weapon.ProjectileFrame((int)(age * weapon.ProjectileFrameRate));</code>
        /// </summary>
        public VoxelModel ProjectileFrame(int index)
        {
            int count = ProjectileFrameCount;
            int i = ((index % count) + count) % count;
            return i == 0 || projectileFrames[i - 1] == null ? projectileModel : projectileFrames[i - 1];
        }
    }
}
