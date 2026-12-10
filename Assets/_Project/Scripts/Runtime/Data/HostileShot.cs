using System;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>
    /// A shot fired at the hero by a ranged monster or a boss: how it looks, how fast and far it flies, what it does on a
    /// hit, and how many fly at once. Flown by HostileShotService. Design: GDD, "Stages" (ranged enemies) and "Elites
    /// and bosses".
    /// </summary>
    [Serializable]
    public sealed class HostileShot
    {
        [Tooltip("The shot's energy: a looping pixel art sheet facing right, rolled to where it flies.")]
        [SerializeField] private SpriteSheet sprite;
        [SerializeField, Min(0.25f)] private float spriteScale = 1f;
        [Tooltip("The shot's solid body (a bone arrow): a voxel model, nose along +z. Drawn with the sprite when both are set.")]
        [SerializeField] private VoxelModel model;
        [SerializeField, Min(0.1f)] private float speed = 7f;
        [SerializeField, Min(0f)] private float damage = 8f;
        [SerializeField, Min(0.05f)] private float radius = 0.3f;
        [SerializeField, Min(0.1f)] private float lifetime = 4f;
        [Tooltip("Height (units) it flies at.")]
        [SerializeField, Min(0f)] private float height = 0.8f;
        [Tooltip("Shots per volley, fanned across the spread.")]
        [SerializeField, Min(1)] private int count = 1;
        [SerializeField, Range(0f, 360f)] private float spread;
        [Tooltip("Hits slow the hero to this share of their speed for the slow seconds (1 = no slow).")]
        [SerializeField, Range(0.1f, 1f)] private float slowTo = 1f;
        [SerializeField, Min(0f)] private float slowSeconds;
        [SerializeField] private SfxCue fireSfx = new SfxCue();

        public HostileShot() { }

        /// <summary>For the content builder and tests.</summary>
        public HostileShot(SpriteSheet sprite, VoxelModel model, float speed, float damage, float radius = 0.3f, float lifetime = 4f,
            int count = 1, float spread = 0f, float spriteScale = 1f, float height = 0.8f, float slowTo = 1f, float slowSeconds = 0f)
        {
            this.sprite = sprite;
            this.model = model;
            this.speed = speed;
            this.damage = damage;
            this.radius = radius;
            this.lifetime = lifetime;
            this.count = count;
            this.spread = spread;
            this.spriteScale = spriteScale;
            this.height = height;
            this.slowTo = slowTo;
            this.slowSeconds = slowSeconds;
        }

        public SpriteSheet Sprite => sprite;
        public float SpriteScale => spriteScale;
        public VoxelModel Model => model;
        public float Speed => speed;
        public float Damage => damage;
        public float Radius => radius;
        public float Lifetime => lifetime;
        public float Height => height;
        public int Count => count;
        public float Spread => spread;
        public float SlowTo => slowTo;
        public float SlowSeconds => slowSeconds;
        public SfxCue FireSfx => fireSfx;

        /// <summary>True when the shot has something to draw.</summary>
        public bool IsSet => sprite != null || model != null;
    }
}
