using System;
using System.Collections.Generic;
using Hordebreak.Core;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>One part of a <see cref="VoxelRig"/>: a voxel model on a joint, and the waves that move it.</summary>
    [Serializable]
    public sealed class RigPart
    {
        [SerializeField] private string name = "Part";
        [SerializeField] private VoxelModel model;
        [Tooltip("Index of the parent part; -1 for a part on the actor's feet. Parents come first.")]
        [SerializeField] private int parent = -1;
        [Tooltip("The joint, relative to the parent's joint (or the feet), world units. Front is -z.")]
        [SerializeField] private Vector3 joint;
        [Tooltip("The mesh's bottom centre, relative to the joint: an arm hangs below its shoulder.")]
        [SerializeField] private Vector3 meshOffset;
        [SerializeField] private List<RigMotion> motions = new List<RigMotion>();

        public RigPart() { }

        public RigPart(string name, VoxelModel model, int parent, Vector3 joint, Vector3 meshOffset, List<RigMotion> motions)
        {
            this.name = name;
            this.model = model;
            this.parent = parent;
            this.joint = joint;
            this.meshOffset = meshOffset;
            this.motions = motions ?? new List<RigMotion>();
        }

        public string Name => name;
        public VoxelModel Model => model;
        public int Parent => parent;
        public Vector3 Joint => joint;
        public Vector3 MeshOffset => meshOffset;
        public IReadOnlyList<RigMotion> Motions => motions;
    }

    /// <summary>
    /// A 3D voxel character (the hero, a monster): voxel body parts on joints, each moved by simple waves (a stride, a
    /// flap, a squash) blended by how much it is moving. Made by Tools > Hordebreak > Build Survivor Content from the
    /// .rig.json files tools/voxelart/build.py writes into Art/Voxel; edit the art there, not here. Drawn by RigBatch.
    /// <code>
    /// var batch = new RigBatch(rig, capacity: 600);
    /// batch.Add(position, RigPose.YawToward(facing), time, moving: 1f, flash: false, scale: 1f);
    /// </code>
    /// </summary>
    [CreateAssetMenu(menuName = "Hordebreak/Voxel Rig", fileName = "VoxelRig")]
    public sealed class VoxelRig : ScriptableObject
    {
        [SerializeField] private List<RigPart> parts = new List<RigPart>();
        [Tooltip("The characters' voxel material (warmer fill light than the props). Empty: each part's own material.")]
        [SerializeField] private Material material;
        [Tooltip("The voxel material drawn white for a hit flash.")]
        [SerializeField] private Material flashMaterial;
        [Tooltip("The voxel material flushed red: a monster still reacting to a hit, after the white flash.")]
        [SerializeField] private Material hurtMaterial;
        [Tooltip("Drawn where something hides the character (the hero, a boss): SH_Actor_Silhouette. Empty: hidden is hidden.")]
        [SerializeField] private Material silhouetteMaterial;
        [Tooltip("World units from the feet to the top of the head, at rest: for health bars and effects.")]
        [SerializeField, Min(0f)] private float height = 1.5f;
        [Tooltip("Where the art came from.")]
        [SerializeField] private string source = "";

        public IReadOnlyList<RigPart> Parts => parts;
        public Material Material => material;
        public Material FlashMaterial => flashMaterial;
        public Material HurtMaterial => hurtMaterial;
        public Material SilhouetteMaterial => silhouetteMaterial;
        public float Height => height;
        public string Source => source;

        /// <summary>The parts as <see cref="RigJoint"/>s for <see cref="RigPose.Evaluate"/>. Allocates: call once and keep it.</summary>
        public RigJoint[] BuildJoints()
        {
            var joints = new RigJoint[parts.Count];
            for (int i = 0; i < parts.Count; i++)
            {
                RigPart p = parts[i];
                joints[i] = new RigJoint(p.Parent, p.Joint, p.MeshOffset, p.Motions);
            }
            return joints;
        }
    }
}
