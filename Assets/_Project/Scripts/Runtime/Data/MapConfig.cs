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

        public int Seed => seed;
        public float SpawnClearing => spawnClearing;
        public float LandmarkClearance => landmarkClearance;
        public IReadOnlyList<DecorGroup> Groups => groups;
    }
}
