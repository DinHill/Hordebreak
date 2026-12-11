using System.Collections.Generic;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// Static copies of one mesh and material, filed by chunk once and drawn instanced each frame from the visible chunks
    /// only: how the map's thousands of decor pieces cost what is on screen, not what is in the arena. Fill with
    /// <see cref="Add"/>, call <see cref="Seal"/>, then <see cref="Draw"/> every frame. Allocates only while filling.
    /// Single-thread only.
    /// <code>
    /// var set = new ChunkedInstances(model.Mesh, model.Material, chunks.Count, castShadows: true);
    /// set.Add(chunks.IndexOf(at), matrix);
    /// set.Seal();
    /// set.Draw(visibleChunks, visibleCount); // each frame
    /// </code>
    /// </summary>
    public sealed class ChunkedInstances
    {
        private readonly Mesh mesh;
        private readonly Material material;
        private readonly bool castShadows;
        private readonly List<Matrix4x4>[] filing;
        private Matrix4x4[][] chunks;
        private InstancedBatch batch;

        /// <summary>Copies placed, over every chunk.</summary>
        public int Count { get; private set; }

        /// <summary>Copies sent to the GPU by the last <see cref="Draw"/>.</summary>
        public int DrawnLastFrame { get; private set; }

        public ChunkedInstances(Mesh mesh, Material material, int chunkCount, bool castShadows)
        {
            this.mesh = mesh;
            this.material = material;
            this.castShadows = castShadows;
            filing = new List<Matrix4x4>[chunkCount];
        }

        /// <summary>Files one copy under <paramref name="chunk"/>. Only before <see cref="Seal"/>.</summary>
        public void Add(int chunk, in Matrix4x4 matrix)
        {
            if (chunks != null) throw new System.InvalidOperationException("[Hordebreak] ChunkedInstances is sealed.");
            (filing[chunk] ??= new List<Matrix4x4>()).Add(matrix);
            Count++;
        }

        /// <summary>Freezes the copies into arrays and makes the draw buffer: the last allocation this set makes.</summary>
        public void Seal()
        {
            chunks = new Matrix4x4[filing.Length][];
            for (int i = 0; i < filing.Length; i++) chunks[i] = filing[i]?.ToArray();
            batch = new InstancedBatch(mesh, material, Mathf.Max(1, Count), castShadows);
        }

        /// <summary>Draws the copies in the first <paramref name="visibleCount"/> chunks of <paramref name="visible"/>.</summary>
        public void Draw(int[] visible, int visibleCount)
        {
            if (batch == null) return;
            batch.Clear();
            for (int v = 0; v < visibleCount; v++)
            {
                Matrix4x4[] list = chunks[visible[v]];
                if (list == null) continue;
                for (int i = 0; i < list.Length; i++) batch.Add(list[i]);
            }
            DrawnLastFrame = batch.Count;
            batch.Draw();
        }
    }
}
