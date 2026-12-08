using System;
using System.Collections.Generic;
using Hordebreak.Core;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>One kind of decor: the sprites it picks between, whether it stands up or lies flat, and how it spreads.</summary>
    [Serializable]
    public sealed class DecorGroup
    {
        [SerializeField] private string name = "Decor";
        [SerializeField] private List<SpriteSheet> sprites = new List<SpriteSheet>();
        [Tooltip("Lies on the ground under everything (grass, flowers) instead of standing in the sorted actor layer.")]
        [SerializeField] private bool flat;
        [SerializeField] private DecorRule rule = new DecorRule { Pattern = DecorPattern.Scatter, Count = 100, MinPerGroup = 1, MaxPerGroup = 1, Spacing = 2f, RandomFlip = true };

        public DecorGroup() { }

        public DecorGroup(string name, IEnumerable<SpriteSheet> sprites, bool flat, DecorRule rule)
        {
            this.name = name;
            this.sprites = new List<SpriteSheet>(sprites);
            this.flat = flat;
            this.rule = rule;
        }

        public string Name => name;
        public IReadOnlyList<SpriteSheet> Sprites => sprites;
        public bool Flat => flat;

        /// <summary>The layout rule with <see cref="DecorRule.Variants"/> set to the number of sprites.</summary>
        public DecorRule Rule
        {
            get
            {
                DecorRule r = rule;
                r.Variants = sprites.Count;
                return r;
            }
        }
    }

    /// <summary>
    /// The arena's decor, laid out from a seed when a run starts (see <see cref="DecorLayout"/>) and drawn instanced by
    /// MapDecorService. Hand-placed landmarks live in the scene under Environment/Landmarks; the scatter keeps clear of them.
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
