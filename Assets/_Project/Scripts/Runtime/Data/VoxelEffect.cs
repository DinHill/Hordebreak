using System;
using System.Collections.Generic;
using Hordebreak.Core;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>One layer of a voxel effect: a voxel model (a shard, a puff, a ring, a pillar, a blade) and how its pieces move.</summary>
    [Serializable]
    public sealed class VoxelEffectLayer
    {
        [SerializeField] private VoxelModel model;
        [SerializeField] private EffectMotion motion = new EffectMotion
        {
            Kind = EffectMotionKind.Burst, Count = 6, Duration = 0.4f, SpeedMin = 2f, SpeedMax = 4f, Spread = EffectMath.FullCircle,
            StartSize = 1f, EndSize = 0f
        };

        public VoxelEffectLayer() { }

        public VoxelEffectLayer(VoxelModel model, EffectMotion motion)
        {
            this.model = model;
            this.motion = motion;
        }

        public VoxelModel Model => model;
        public EffectMotion Motion => motion;
    }

    /// <summary>
    /// A one-shot effect made of voxels: sparks bursting, a shock-wave ring, a pillar of light, a blade's sweep, played by
    /// VfxService where a <see cref="VfxCue"/> says. Each layer's pieces are placed by <see cref="EffectMath"/> from the
    /// effect's seed, so nothing is stored per piece. Made by Tools > Hordebreak > Build Survivor Content.
    /// <code>
    /// float end = effect.Duration;                               // seconds until every layer is done
    /// foreach (VoxelEffectLayer layer in effect.Layers) { ... EffectMath.Pose(layer.Motion, i, seed, age, angle) ... }
    /// </code>
    /// </summary>
    [CreateAssetMenu(menuName = "Hordebreak/Voxel Effect", fileName = "VoxelEffect")]
    public sealed class VoxelEffect : ScriptableObject
    {
        [SerializeField] private List<VoxelEffectLayer> layers = new List<VoxelEffectLayer>();

        public IReadOnlyList<VoxelEffectLayer> Layers => layers;

        /// <summary>Seconds until the last layer ends.</summary>
        public float Duration
        {
            get
            {
                float end = 0f;
                foreach (VoxelEffectLayer layer in layers) end = Mathf.Max(end, EffectMath.End(layer.Motion));
                return end;
            }
        }
    }
}
