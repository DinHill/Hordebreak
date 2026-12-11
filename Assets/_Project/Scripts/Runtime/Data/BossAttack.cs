using System;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>What a boss attack does. Every attack is shown on the ground before it lands (GDD: at least 0.8 s).</summary>
    public enum BossAttackKind
    {
        /// <summary>Calls a ring of its summon around itself.</summary>
        Summon = 0,
        /// <summary>A circle round the boss marked for the windup, then damage to the hero inside it.</summary>
        Slam = 1,
        /// <summary>A line toward the hero marked for the windup, then a dash along it at its speed for its duration.</summary>
        Charge = 2,
        /// <summary>Fires its shot: aimed at the hero and fanned across the spread, or in a full ring (spread 360).</summary>
        Volley = 3,
        /// <summary>Marks count spots round the hero within its range; after the windup each one is struck (falling bones, bells).</summary>
        Rain = 4,
    }

    /// <summary>One attack in a boss's (or a hazard's) pattern. Design: GDD, "Elites and bosses".</summary>
    [Serializable]
    public sealed class BossAttack
    {
        [SerializeField] private BossAttackKind kind = BossAttackKind.Slam;
        [Tooltip("Seconds of chasing before this attack starts, after the previous one ends.")]
        [SerializeField, Min(0.5f)] private float cooldown = 5f;
        [Tooltip("Seconds the attack is shown on the ground before it lands.")]
        [SerializeField, Min(0.2f)] private float windup = 1f;
        [Tooltip("Slam and rain: the struck circle's radius. Charge: the line's half width.")]
        [SerializeField, Min(0.1f)] private float radius = 2.5f;
        [SerializeField, Min(0f)] private float damage = 25f;
        [Tooltip("Summon: monsters called. Rain: spots struck.")]
        [SerializeField, Min(1)] private int count = 8;
        [Tooltip("Charge: speed as a multiple of the boss's own.")]
        [SerializeField, Min(0.5f)] private float speedMultiplier = 3f;
        [Tooltip("Charge: seconds it dashes.")]
        [SerializeField, Min(0.1f)] private float duration = 0.8f;
        [Tooltip("Rain: how far from the hero the spots fall.")]
        [SerializeField, Min(0f)] private float range = 6f;
        [SerializeField] private EnemyDefinition summon;
        [SerializeField] private HostileShot shot = new HostileShot();
        [Tooltip("Rain: the voxel model that falls onto each spot (a bone, a bell).")]
        [SerializeField] private VoxelModel fallModel;
        [Tooltip("Plays where the attack lands (slam, each rain spot) or at the boss (summon, volley, charge).")]
        [SerializeField] private VfxCue landVfx = new VfxCue();
        [SerializeField] private SfxCue windupSfx = new SfxCue();
        [SerializeField] private SfxCue landSfx = new SfxCue();

        public BossAttack() { }

        /// <summary>For the content builder and tests.</summary>
        public BossAttack(BossAttackKind kind, float cooldown, float windup, float radius = 2.5f, float damage = 25f, int count = 8,
            float speedMultiplier = 3f, float duration = 0.8f, float range = 6f, EnemyDefinition summon = null, HostileShot shot = null,
            VoxelModel fallModel = null)
        {
            this.kind = kind;
            this.cooldown = cooldown;
            this.windup = windup;
            this.radius = radius;
            this.damage = damage;
            this.count = count;
            this.speedMultiplier = speedMultiplier;
            this.duration = duration;
            this.range = range;
            this.summon = summon;
            this.shot = shot ?? new HostileShot();
            this.fallModel = fallModel;
        }

        public BossAttackKind Kind => kind;
        public float Cooldown => cooldown;
        public float Windup => windup;
        public float Radius => radius;
        public float Damage => damage;
        public int Count => count;
        public float SpeedMultiplier => speedMultiplier;
        public float Duration => duration;
        public float Range => range;
        public EnemyDefinition Summon => summon;
        public HostileShot Shot => shot;
        public VoxelModel FallModel => fallModel;
        public VfxCue LandVfx => landVfx;
        public SfxCue WindupSfx => windupSfx;
        public SfxCue LandSfx => landSfx;

        /// <summary>Seconds the boss is busy acting after the windup: a charge's dash, else none.</summary>
        public float ActSeconds => kind == BossAttackKind.Charge ? duration : 0f;
    }
}
