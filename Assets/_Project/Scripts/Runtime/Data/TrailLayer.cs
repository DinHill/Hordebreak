using System;
using Hordebreak.Core;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>
    /// One layer of a projectile's trail: a voxel model (a spark, an ember, a smoke puff) dropped along the flight path and
    /// how each piece lingers (<see cref="TrailMotion"/>). A weapon can stack several: embers over smoke.
    /// </summary>
    [Serializable]
    public sealed class TrailLayer
    {
        [SerializeField] private VoxelModel model;
        [SerializeField] private TrailMotion motion = new TrailMotion
        {
            Spacing = 0.04f, Life = 0.25f, StartSize = 0.8f, EndSize = 0f, Scatter = 0.15f, Height = 0.4f
        };

        public TrailLayer() { }

        public TrailLayer(VoxelModel model, TrailMotion motion)
        {
            this.model = model;
            this.motion = motion;
        }

        public VoxelModel Model => model;
        public TrailMotion Motion => motion;
    }
}
