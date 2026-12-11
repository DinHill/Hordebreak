using System;
using System.Collections.Generic;
using Hordebreak.Core;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>How a 3D decor piece is turned about its vertical axis.</summary>
    public enum DecorYaw
    {
        /// <summary>Front to the camera, give or take a few degrees: graves in rows.</summary>
        FaceCamera,
        /// <summary>Any way at all: trees, rocks, bushes, ruins.</summary>
        Random
    }

    /// <summary>
    /// One kind of decor: the sprites and 3D voxel models it picks between, whether its sprites stand up or lie flat, how
    /// its models turn, and how it spreads. A piece's variant indexes the sprites first, then the models.
    /// </summary>
    [Serializable]
    public sealed class DecorGroup
    {
        [SerializeField] private string name = "Decor";
        [SerializeField] private List<SpriteSheet> sprites = new List<SpriteSheet>();
        [Tooltip("3D voxel props (tools/voxelart). Lit by the moon and cast shadows.")]
        [SerializeField] private List<VoxelModel> models = new List<VoxelModel>();
        [Tooltip("Sprites lie on the ground under everything (litter, puddles) instead of standing up.")]
        [SerializeField] private bool flat;
        [Tooltip("How the models turn.")]
        [SerializeField] private DecorYaw yaw = DecorYaw.Random;
        [SerializeField] private DecorRule rule = new DecorRule { Pattern = DecorPattern.Scatter, Count = 100, MinPerGroup = 1, MaxPerGroup = 1, Spacing = 2f, RandomFlip = true };

        public DecorGroup() { }

        public DecorGroup(string name, IEnumerable<SpriteSheet> sprites, bool flat, DecorRule rule,
            IEnumerable<VoxelModel> models = null, DecorYaw yaw = DecorYaw.Random)
        {
            this.name = name;
            this.sprites = new List<SpriteSheet>(sprites);
            this.models = models != null ? new List<VoxelModel>(models) : new List<VoxelModel>();
            this.flat = flat;
            this.yaw = yaw;
            this.rule = rule;
        }

        public string Name => name;
        public IReadOnlyList<SpriteSheet> Sprites => sprites;
        public IReadOnlyList<VoxelModel> Models => models;
        public bool Flat => flat;
        public DecorYaw Yaw => yaw;

        /// <summary>The layout rule with <see cref="DecorRule.Variants"/> set to the number of sprites plus models.</summary>
        public DecorRule Rule
        {
            get
            {
                DecorRule r = rule;
                r.Variants = sprites.Count + models.Count;
                return r;
            }
        }
    }

    /// <summary>
    /// The arena's decor, laid out from a seed when a run starts (see <see cref="DecorLayout"/>) and drawn instanced, a
    /// visible chunk at a time, by MapDecorService. Hand-placed landmarks live in the scene under Environment/Landmarks;
    /// the scatter keeps clear of them.
    /// </summary>
    [CreateAssetMenu(menuName = "Hordebreak/Map Config", fileName = "MapConfig")]
    public sealed class MapConfig : ScriptableObject
    {
        [Tooltip("The same seed gives the same map.")]
        [SerializeField] private int seed = 7;
        [Tooltip("Radius round the spawn point left bare, so the run starts in the open.")]
        [SerializeField, Min(0f)] private float spawnClearing = 5f;
        [Tooltip("Room kept round each hand-placed landmark.")]
        [SerializeField, Min(0f)] private float landmarkClearance = 2.5f;
        [SerializeField] private List<DecorGroup> groups = new List<DecorGroup>();

        [Header("Ambient (AmbientService)")]
        [Tooltip("Drifting voxel models (falling leaves, ash or snow), looped round the hero. Empty for none.")]
        [SerializeField] private List<VoxelModel> drift = new List<VoxelModel>();
        [SerializeField, Min(0)] private int driftCount;
        [Tooltip("Ground drift of the falling pieces, in units per second.")]
        [SerializeField] private Vector2 driftWind = new Vector2(0.6f, -0.25f);
        [Tooltip("How fast the pieces fall, in units per second.")]
        [SerializeField, Min(0f)] private float driftFall = 0.45f;
        [Tooltip("Fog banks: a sprite drawn upright near the ground, drifting with the wind. Empty for none.")]
        [SerializeField] private SpriteSheet fogBank;
        [SerializeField, Min(0)] private int fogCount;
        [SerializeField, Min(0.1f)] private float fogScale = 2f;
        [Tooltip("Half the side of the square round the hero that the ambient pieces loop through.")]
        [SerializeField, Min(4f)] private float ambientRadius = 18f;

        public int Seed => seed;
        public IReadOnlyList<VoxelModel> Drift => drift;
        public int DriftCount => driftCount;
        public Vector2 DriftWind => driftWind;
        public float DriftFall => driftFall;
        public SpriteSheet FogBank => fogBank;
        public int FogCount => fogCount;
        public float FogScale => fogScale;
        public float AmbientRadius => ambientRadius;
        public float SpawnClearing => spawnClearing;
        public float LandmarkClearance => landmarkClearance;
        public IReadOnlyList<DecorGroup> Groups => groups;
    }
}
