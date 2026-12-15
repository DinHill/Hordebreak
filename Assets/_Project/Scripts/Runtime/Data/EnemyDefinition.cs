using System.Collections.Generic;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>How a monster moves and attacks. Design: GDD, "Enemies" and "Stages".</summary>
    public enum EnemyBehaviour
    {
        /// <summary>Walks straight at the hero and hurts on touch.</summary>
        Chase = 0,
        /// <summary>Closes to its preferred range, holds there and fires its shot every fire interval.</summary>
        Ranged = 1,
        /// <summary>Chases; near the hero it stops, crouches for the windup, then dashes at its lunge speed.</summary>
        Lunger = 2,
        /// <summary>
        /// Stands still and never hurts: a breakable lantern (GDD: "Planned pickups"). Not counted as a kill, no XP, never
        /// fills the Break meter, never moved back round the hero, and weapons aim at a monster first.
        /// </summary>
        Prop = 3,
    }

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
        [SerializeField] private SfxCue deathSfx = new SfxCue();

        [Header("Behaviour")]
        [SerializeField] private EnemyBehaviour behaviour = EnemyBehaviour.Chase;
        [Tooltip("Ranged: the distance it keeps from the hero.")]
        [SerializeField, Min(1f)] private float preferredRange = 7f;
        [Tooltip("Ranged: seconds between volleys.")]
        [SerializeField, Min(0.2f)] private float fireInterval = 2.5f;
        [Tooltip("Ranged: what it fires.")]
        [SerializeField] private HostileShot shot = new HostileShot();
        [Tooltip("Lunger: how near the hero it starts a lunge.")]
        [SerializeField, Min(0.5f)] private float lungeRange = 4f;
        [Tooltip("Lunger: seconds it crouches before the dash (shown by a squash).")]
        [SerializeField, Min(0.1f)] private float lungeWindup = 0.45f;
        [SerializeField, Min(1f)] private float lungeSpeed = 12f;
        [SerializeField, Min(0.05f)] private float lungeSeconds = 0.35f;
        [SerializeField, Min(0.2f)] private float lungeCooldown = 2.5f;

        [Header("Traits")]
        [Tooltip("Splits into this many of the split monster when it dies (a bog crawler).")]
        [SerializeField, Min(0)] private int splitCount;
        [SerializeField] private EnemyDefinition splitInto;
        [Tooltip("Degrees of its front a shield covers (0 = no shield). Hits from inside the arc are cut.")]
        [SerializeField, Range(0f, 360f)] private float shieldArc;
        [Tooltip("Share of the damage a shielded hit still does.")]
        [SerializeField, Range(0f, 1f)] private float shieldFactor = 0.3f;
        [Tooltip("When it dies it bursts: this radius is marked on the ground, then hurts the hero inside it.")]
        [SerializeField, Min(0f)] private float deathBlastRadius;
        [SerializeField, Min(0f)] private float deathBlastDamage;
        [SerializeField, Min(0.1f)] private float deathBlastDelay = 0.7f;
        [SerializeField] private VfxCue deathBlastVfx = new VfxCue();

        [Header("Boss")]
        [Tooltip("The attacks it cycles through, in order (bosses only).")]
        [SerializeField] private List<BossAttack> attacks = new List<BossAttack>();
        [SerializeField] private SfxCue arriveSfx = new SfxCue();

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
        public SfxCue DeathSfx => deathSfx;
        public EnemyBehaviour Behaviour => behaviour;
        /// <summary>A breakable lantern: see <see cref="EnemyBehaviour.Prop"/>.</summary>
        public bool IsProp => behaviour == EnemyBehaviour.Prop;
        public float PreferredRange => preferredRange;
        public float FireInterval => fireInterval;
        public HostileShot Shot => shot;
        public float LungeRange => lungeRange;
        public float LungeWindup => lungeWindup;
        public float LungeSpeed => lungeSpeed;
        public float LungeSeconds => lungeSeconds;
        public float LungeCooldown => lungeCooldown;
        public int SplitCount => splitInto != null ? splitCount : 0;
        public EnemyDefinition SplitInto => splitInto;
        public float ShieldArc => shieldArc;
        public float ShieldFactor => shieldFactor;
        public float DeathBlastRadius => deathBlastRadius;
        public float DeathBlastDamage => deathBlastDamage;
        public float DeathBlastDelay => deathBlastDelay;
        public VfxCue DeathBlastVfx => deathBlastVfx;
        public IReadOnlyList<BossAttack> Attacks => attacks;
        public SfxCue ArriveSfx => arriveSfx;
    }
}
