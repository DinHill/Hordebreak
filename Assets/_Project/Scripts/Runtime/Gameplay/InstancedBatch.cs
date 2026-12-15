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
        private const float WorldBoundsSize = 2000f;

        private readonly Mesh mesh;
        private static MaterialPropertyBlock effectProperties;
        private static MaterialPropertyBlock threatProperties;
        private RenderParams renderParams;
        private readonly Matrix4x4[] matrices;
        private readonly bool canDraw;
        private int lastDrawFrame = -1;

        public int Count { get; private set; }

        /// <summary>Instanced draw calls sent to the GPU so far: for diagnostics and tests.</summary>
        public int Submissions { get; private set; }
        public int Capacity => matrices.Length;

        /// <param name="castShadows">True for solid 3D props (voxel models) that cast the moon's shadow and receive it.
        /// Sprites leave it false: they are unlit and carry their own shadow.</param>
        public InstancedBatch(Mesh mesh, Material material, int capacity, bool castShadows = false)
        {
            this.mesh = mesh;
            matrices = new Matrix4x4[Mathf.Max(1, capacity)];
            canDraw = mesh != null && material != null;
            if (!canDraw) return;

            if (!material.enableInstancing)
                Debug.LogWarning($"[Hordebreak] Material {material.name} needs GPU instancing enabled to draw crowds.", material);
            // One big bounds box, so Unity skips per-instance bounds work: callers cull (MapDecorService by chunk) or the
            // batches are small enough to draw whole.
            renderParams = new RenderParams(material)
            {
                shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off,
                receiveShadows = castShadows,
                worldBounds = new Bounds(Vector3.zero, new Vector3(WorldBoundsSize, WorldBoundsSize, WorldBoundsSize))
            };
        }

        /// <summary>
        /// Draws this batch as an effect: the effect opacity option fades it (the shaders' <c>_IsEffect</c>). For the
        /// player's weapons and one-shot effects only, never for threats the player must see.
        /// <code>sprites = new SpriteBatch(sheet, capacity); sprites.MarkAsEffect();</code>
        /// </summary>
        public void MarkAsEffect()
        {
            if (!canDraw) return;
            if (effectProperties == null)
            {
                effectProperties = new MaterialPropertyBlock();
                effectProperties.SetFloat("_IsEffect", 1f);
            }
            renderParams.matProps = effectProperties;
        }

        /// <summary>
        /// Draws this batch as a threat: the colour-blind and high-contrast options recolour and boost it (the shaders'
        /// <c>_IsThreat</c>). For telegraphs and enemy shots: what can hurt the hero.
        /// <code>marks = new SpriteBatch(config.Telegraph, capacity); marks.MarkAsThreat();</code>
        /// </summary>
        public void MarkAsThreat()
        {
            if (!canDraw) return;
            if (threatProperties == null)
            {
                threatProperties = new MaterialPropertyBlock();
                threatProperties.SetFloat("_IsThreat", 1f);
            }
            renderParams.matProps = threatProperties;
        }

        public void Clear() => Count = 0;

        /// <summary>Adds one copy. Copies past the capacity are dropped.</summary>
        public void Add(in Matrix4x4 matrix)
        {
            if (Count < matrices.Length) matrices[Count++] = matrix;
        }

        /// <summary>
        /// Draws this frame's copies, in chunks the GPU accepts. Sends at most once per rendered frame: a frame that
        /// ticks the game many times (the EditMode smoke test runs a minute of play in one editor frame) would otherwise
        /// queue a full copy of every batch per tick, gigabytes for the map decor, until the GPU device is lost.
        /// </summary>
        public void Draw()
        {
            if (!canDraw || Count == 0 || Time.frameCount == lastDrawFrame) return;
            lastDrawFrame = Time.frameCount;
            for (int start = 0; start < Count; start += MaxPerDraw)
            {
                Graphics.RenderMeshInstanced(renderParams, mesh, 0, matrices, Mathf.Min(MaxPerDraw, Count - start), start);
                Submissions++;
            }
        }
    }
}
