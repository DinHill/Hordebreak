using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// Draws many copies of one <see cref="VoxelRig"/> (the hero, a horde of one monster), each posed at its own moment,
    /// with GPU instancing and no GameObjects: one instanced batch per part, plus one per part in the flash material for
    /// copies that were just hit. The parts are lit by the moon and cast its shadow. With a silhouette (the hero, a boss),
    /// every copy is drawn a second time in the rig's silhouette material, which shows only where something hides it.
    /// Allocates only in the constructor.
    /// Single-thread only.
    /// <code>
    /// batch.Clear();
    /// foreach (Enemy e in enemies) batch.Add(e.Position, RigPose.YawToward(toPlayer), clock + e.AnimOffset, 1f, e.HitPulse > 0f, 1f);
    /// batch.Draw();
    /// </code>
    /// </summary>
    public sealed class RigBatch
    {
        private readonly RigJoint[] joints;
        private readonly InstancedBatch[] parts;
        private readonly InstancedBatch[] flashed;
        private readonly InstancedBatch[] hurt;
        private readonly InstancedBatch[] silhouettes;
        private readonly Matrix4x4[] pose;
        private readonly Matrix4x4[] jointScratch;

        public VoxelRig Rig { get; }
        /// <summary>Copies added since the last <see cref="Clear"/>.</summary>
        public int Count { get; private set; }

        /// <param name="silhouette">Also draw each copy's shape where a cliff or a tree hides it: the hero and bosses.</param>
        public RigBatch(VoxelRig rig, int capacity, bool castShadows = true, bool silhouette = false)
        {
            Rig = rig;
            joints = rig != null ? rig.BuildJoints() : new RigJoint[0];
            int n = joints.Length;
            parts = new InstancedBatch[n];
            flashed = new InstancedBatch[n];
            hurt = new InstancedBatch[n];
            pose = new Matrix4x4[n];
            jointScratch = new Matrix4x4[n];
            Material flash = rig != null ? rig.FlashMaterial : null;
            Material red = rig != null && rig.HurtMaterial != null ? rig.HurtMaterial : flash;
            Material shape = silhouette && rig != null ? rig.SilhouetteMaterial : null;
            silhouettes = shape != null ? new InstancedBatch[n] : null;
            for (int i = 0; i < n; i++)
            {
                VoxelModel model = rig.Parts[i].Model;
                Mesh mesh = model != null ? model.Mesh : null;
                Material look = rig.Material != null ? rig.Material : model != null ? model.Material : null;
                parts[i] = new InstancedBatch(mesh, look, capacity, castShadows);
                // Flashes are brief and few: a quarter of the capacity is plenty; the rest draw unflashed.
                flashed[i] = new InstancedBatch(mesh, flash != null ? flash : look, Mathf.Max(8, capacity / 4), castShadows);
                hurt[i] = new InstancedBatch(mesh, red != null ? red : look, Mathf.Max(8, capacity / 4), castShadows);
                if (silhouettes != null) silhouettes[i] = new InstancedBatch(mesh, shape, capacity);
            }
            if (rig != null && n == 0) Debug.LogWarning($"[Hordebreak] Voxel rig {rig.name} has no parts. Run Tools > Hordebreak > Build Survivor Content.", rig);
        }

        public void Clear()
        {
            Count = 0;
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i].Clear();
                flashed[i].Clear();
                hurt[i].Clear();
                silhouettes?[i].Clear();
            }
        }

        /// <summary>
        /// Adds one copy standing at <paramref name="ground"/> (x, z), turned <paramref name="yawDegrees"/> (see
        /// <see cref="RigPose.YawToward"/>), posed at <paramref name="time"/> seconds with <paramref name="moving"/> 0..1
        /// (standing to running), drawn white when <paramref name="flash"/>, scaled evenly by <paramref name="scale"/>.
        /// </summary>
        public void Add(Vector2 ground, float yawDegrees, float time, float moving, bool flash, float scale = 1f, float lift = 0f) =>
            Add(ground, yawDegrees, time, moving, flash ? HitTint.White : HitTint.None, 0f, scale, lift);

        /// <summary>
        /// Adds one copy reacting to a hit: drawn in <paramref name="tint"/> (white flash or red flush) and squashed by
        /// <paramref name="squash"/> (see <see cref="RigPose.SquashScale"/>; negative is flat and wide), from its feet.
        /// </summary>
        public void Add(Vector2 ground, float yawDegrees, float time, float moving, HitTint tint, float squash, float scale = 1f, float lift = 0f)
        {
            if (joints.Length == 0) return;
            RigPose.Evaluate(joints, time, moving, pose, jointScratch);
            Vector3 size = RigPose.SquashScale(squash) * scale;
            Matrix4x4 actor = Matrix4x4.TRS(new Vector3(ground.x, lift, ground.y), Quaternion.Euler(0f, yawDegrees, 0f), size);
            InstancedBatch[] target = tint == HitTint.White ? flashed : tint == HitTint.Red ? hurt : parts;
            for (int i = 0; i < joints.Length; i++)
            {
                Matrix4x4 part = actor * pose[i];
                target[i].Add(part);
                silhouettes?[i].Add(part);
            }
            Count++;
        }

        public void Draw()
        {
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i].Draw();
                flashed[i].Draw();
                hurt[i].Draw();
                silhouettes?[i].Draw();
            }
        }
    }
}
