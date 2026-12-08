using UnityEngine;
using UnityEngine.Rendering;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// Draws many copies of one mesh and material with GPU instancing and no GameObjects: the way
    /// crowds (enemies, projectiles, gems) are drawn. Fill it each frame, then draw. Allocates only
    /// in the constructor. The material must have GPU instancing enabled. Single-thread only.
    /// <code>
    /// batch.Clear();
    /// foreach (Enemy e in enemies) batch.Add(Matrix4x4.TRS(pos, rot, scale));
    /// batch.Draw();
    /// </code>
    /// </summary>
    public sealed class InstancedBatch
    {
        private const int MaxPerDraw = 1023;

        private readonly Mesh mesh;
        private readonly RenderParams renderParams;
        private readonly Matrix4x4[] matrices;
        private readonly bool canDraw;

        public int Count { get; private set; }
        public int Capacity => matrices.Length;

        public InstancedBatch(Mesh mesh, Material material, int capacity)
        {
            this.mesh = mesh;
            matrices = new Matrix4x4[Mathf.Max(1, capacity)];
            canDraw = mesh != null && material != null;
            if (!canDraw) return;

            if (!material.enableInstancing)
                Debug.LogWarning($"[Hordebreak] Material {material.name} needs GPU instancing enabled to draw crowds.", material);
            renderParams = new RenderParams(material)
            {
                shadowCastingMode = ShadowCastingMode.On,
                receiveShadows = true
            };
        }

        public void Clear() => Count = 0;

        /// <summary>Adds one copy. Copies past the capacity are dropped.</summary>
        public void Add(in Matrix4x4 matrix)
        {
            if (Count < matrices.Length) matrices[Count++] = matrix;
        }

        /// <summary>Draws this frame's copies, in chunks the GPU accepts.</summary>
        public void Draw()
        {
            if (!canDraw || Count == 0) return;
            for (int start = 0; start < Count; start += MaxPerDraw)
            {
                Graphics.RenderMeshInstanced(renderParams, mesh, 0, matrices, Mathf.Min(MaxPerDraw, Count - start), start);
            }
        }
    }
}
