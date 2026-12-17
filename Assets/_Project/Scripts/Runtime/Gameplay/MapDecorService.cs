using System.Collections.Generic;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// The arena's scattered decor (graves in plots, groves, ruins, rocks, grass, flowers, the forest wall), laid out once
    /// from the run's <see cref="MapConfig"/> and seed. 3D voxel props (trees, graves, ruins, rocks) are lit and cast the
    /// moon's shadow; sprites (grass, flowers, litter, fireflies) stand up facing the camera or lie flat. Everything is
    /// filed into square chunks when the run starts, and each frame only the chunks the camera can see (plus a margin for
    /// shadows) are drawn, instanced: thousands of pieces, a few dozen draw calls, no GameObjects, cost set by what is on
    /// screen. It keeps clear of the spawn point and of every hand-placed landmark under <c>landmarksRoot</c>
    /// (Environment/Landmarks in Game.unity). Decor is scenery: nothing collides with it. On a stage with hazards it also
    /// draws one voxel tile per <see cref="TerrainService"/> cell (water, cliffs, ash, ice), and keeps its scatter off them.
    /// Design: design/game-brief.md, "Look and references".
    /// </summary>
    public sealed class MapDecorService : MonoBehaviour, IGameService, ITickService
    {
        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartMap;
        [SerializeField] private int tickPriority = ServicePriorities.TickMap;

        [Header("Scene")]
        [Tooltip("Hand-placed landmarks: every child is kept clear of scattered decor.")]
        [SerializeField] private Transform landmarksRoot;

        [Header("Culling")]
        [Tooltip("Side of a culling chunk in world units. Smaller culls tighter but tests more chunks.")]
        [SerializeField, Min(4f)] private float chunkSize = 16f;
        [Tooltip("Tallest decor, in world units: the chunk boxes reach this high.")]
        [SerializeField, Min(1f)] private float decorHeight = 6f;
        [Tooltip("Chunks this far outside the view still draw, so pieces overhanging a chunk and shadows cast into view never pop.")]
        [SerializeField, Min(0f)] private float cullMargin = 4f;
        [Tooltip("Graves and other camera-facing models turn up to this many degrees either way.")]
        [SerializeField, Range(0f, 45f)] private float faceCameraJitter = 10f;

        private readonly List<ChunkedInstances> sets = new List<ChunkedInstances>(64);
        private readonly List<DecorPlacement> placements = new List<DecorPlacement>(4096);
        private readonly List<DecorRule> rules = new List<DecorRule>(16);
        private readonly List<DecorKeepOut> keepOut = new List<DecorKeepOut>(64);
        private readonly Plane[] frustum = new Plane[6];
        private ChunkGrid chunks;
        private Bounds[] chunkBounds;
        private int[] visible;
        private int visibleCount;
        private CameraFollow cameraFollow;
        private TerrainService terrain;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        /// <summary>Decor pieces placed this run.</summary>
        public int PlacedCount => placements.Count;

        /// <summary>Chunks drawn last frame, out of <see cref="ChunkCount"/>.</summary>
        public int VisibleChunkCount => visibleCount;
        public int ChunkCount => chunks?.Count ?? 0;

        public void Initialize(ServiceRegistry services)
        {
            sets.Clear();
            placements.Clear();
            visibleCount = 0;
            cameraFollow = services.Get<CameraFollow>();
            services.TryGet(out terrain);
            RunConfig run = services.Get<GameSession>().Config;
            MapConfig map = run.Map;
            if (map == null) return;

            rules.Clear();
            foreach (DecorGroup group in map.Groups) rules.Add(group.Rule);

            keepOut.Clear();
            keepOut.Add(new DecorKeepOut(Vector2.zero, map.SpawnClearing));
            if (landmarksRoot != null)
            {
                foreach (Transform landmark in landmarksRoot)
                    keepOut.Add(new DecorKeepOut(GroundPlane.FromWorld(landmark.position), map.LandmarkClearance));
            }

            DecorLayout.Generate(map.Seed, run.ArenaHalfSize, rules, keepOut, placements);
            TerrainMap ground = terrain != null ? terrain.Map : null;
            if (ground != null) placements.RemoveAll(p => ground.KindAt(p.Position) != TerrainKind.None);

            // The border rule plants a band just outside the arena too: size the chunks to hold it.
            float extent = run.ArenaHalfSize + MaxBorderDepth(map) + chunkSize;
            chunks = new ChunkGrid(extent, chunkSize);
            chunkBounds = new Bounds[chunks.Count];
            for (int i = 0; i < chunks.Count; i++) chunkBounds[i] = chunks.BoundsOf(i, 0f, decorHeight, cullMargin);
            visible = new int[chunks.Count];
            BuildSets(map);
        }

        public void Tick(float deltaTime)
        {
            if (chunks == null) return;
            FindVisibleChunks();
            for (int i = 0; i < sets.Count; i++) sets[i].Draw(visible, visibleCount);
        }

        private void FindVisibleChunks()
        {
            Camera view = cameraFollow != null ? cameraFollow.View : null;
            visibleCount = 0;
            if (view == null)
            {
                for (int i = 0; i < chunks.Count; i++) visible[visibleCount++] = i;
                return;
            }
            GeometryUtility.CalculateFrustumPlanes(view, frustum);
            for (int i = 0; i < chunks.Count; i++)
            {
                if (GeometryUtility.TestPlanesAABB(frustum, chunkBounds[i])) visible[visibleCount++] = i;
            }
        }

        // One set per (group, variant), filled once: decor never moves, so the matrices are built here and only drawn after.
        private void BuildSets(MapConfig map)
        {
            var lookup = new Dictionary<(int, int), ChunkedInstances>();
            foreach (DecorPlacement p in placements)
            {
                DecorGroup group = map.Groups[p.Rule];
                if (!lookup.TryGetValue((p.Rule, p.Variant), out ChunkedInstances set))
                {
                    set = MakeSet(group, p.Variant);
                    lookup.Add((p.Rule, p.Variant), set);
                    if (set != null) sets.Add(set);
                }
                if (set == null) continue;

                int chunk = chunks.IndexOf(p.Position);
                int spriteCount = group.Sprites.Count;
                if (p.Variant < spriteCount)
                {
                    float height = group.Flat ? PixelGrid.DecalLayer : PixelGrid.ActorLayer;
                    set.Add(chunk, SpriteBatch.Matrix(p.Position, height, 0, p.Flip));
                }
                else
                {
                    bool random = group.Yaw == DecorYaw.Random;
                    float yaw = DecorLayout.YawFor(p.Position, random, faceCameraJitter);
                    set.Add(chunk, Matrix4x4.TRS(GroundPlane.ToWorld(p.Position, 0f), Quaternion.Euler(0f, yaw, 0f), Vector3.one));
                }
            }
            AddTerrainTiles();
            foreach (ChunkedInstances set in sets) set.Seal();
        }

        // One tile per hazard cell, its variant and quarter turn picked by the cell so the same map always looks the same.
        // Flat tiles (water, ash, ice) are squashed to PixelGrid.TerrainLayer, so everything laid on the ground (auras,
        // shadows, warning marks) draws over a patch; each side that borders other ground gets an edge rim a hair above
        // the tile, the rims along x and along y at two heights so where they cross at a corner they never z-fight.
        private void AddTerrainTiles()
        {
            TerrainMap ground = terrain != null ? terrain.Map : null;
            if (ground == null) return;
            var tileSets = new Dictionary<VoxelModel, ChunkedInstances>();
            float cell = ground.CellSize;
            foreach (TerrainLook look in terrain.Config.Looks)
            {
                if (look == null || look.Tiles.Count == 0) continue;
                bool flat = look.Kind != TerrainKind.Cliff;
                for (int y = 0; y < ground.Side; y++)
                for (int x = 0; x < ground.Side; x++)
                {
                    if (ground.KindOf(x, y) != look.Kind) continue;
                    uint hash = CellHash(x, y);
                    Vector2 at = ground.CenterOf(x, y);
                    VoxelModel model = look.Tiles[(int)(hash % (uint)look.Tiles.Count)];
                    float yaw = (hash >> 8 & 3u) * 90f;
                    PlaceTile(tileSets, model, at, yaw, flat ? FlatScale(model, cell, PixelGrid.TerrainLayer) : Vector3.one * cell);
                    if (!flat || look.Rims.Count == 0) continue;
                    int sides = ground.OpenSides(x, y);
                    for (int side = 0; side < 4; side++)
                    {
                        if ((sides & 1 << side) == 0) continue;
                        VoxelModel rim = look.Rims[(int)((hash >> 12) + (uint)side) % look.Rims.Count];
                        float top = PixelGrid.TerrainLayer + (side % 2 == 0 ? RimLift : RimLift * 2f);
                        PlaceTile(tileSets, rim, at, side * 90f + RimFacing, FlatScale(rim, cell, top));
                    }
                }
            }
        }

        /// <summary>Height of an edge rim's top above the tile it lies on; the rims along y lie twice as high.</summary>
        private const float RimLift = 0.003f;

        /// <summary>The turn that puts a rim's strip (its model's front edge) on the south side: side i adds i quarter turns.</summary>
        private const float RimFacing = 180f;

        private void PlaceTile(Dictionary<VoxelModel, ChunkedInstances> tileSets, VoxelModel model, Vector2 at, float yaw, Vector3 scale)
        {
            if (model == null || model.Mesh == null || model.Material == null) return;
            if (!tileSets.TryGetValue(model, out ChunkedInstances set))
            {
                set = new ChunkedInstances(model.Mesh, model.Material, chunks.Count, model.CastsShadow);
                tileSets.Add(model, set);
                sets.Add(set);
            }
            set.Add(chunks.IndexOf(at), Matrix4x4.TRS(GroundPlane.ToWorld(at, 0f), Quaternion.Euler(0f, yaw, 0f), scale));
        }

        /// <summary>A cell-wide scale that squashes <paramref name="model"/> to lie with its top at <paramref name="top"/>.</summary>
        private static Vector3 FlatScale(VoxelModel model, float cell, float top)
        {
            float height = model != null && model.Height > 0f ? model.Height : 1f;
            return new Vector3(cell, top / height, cell);
        }

        private static uint CellHash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)x * 73856093u ^ (uint)y * 19349663u;
                h ^= h >> 13;
                h *= 0x5bd1e995u;
                return h ^ (h >> 15);
            }
        }

        private ChunkedInstances MakeSet(DecorGroup group, int variant)
        {
            int spriteCount = group.Sprites.Count;
            if (variant < spriteCount)
            {
                SpriteSheet sheet = group.Sprites[variant];
                if (sheet == null || sheet.Mesh == null || sheet.Material == null) return null;
                return new ChunkedInstances(sheet.Mesh, sheet.Material, chunks.Count, castShadows: false);
            }
            int m = variant - spriteCount;
            VoxelModel model = m < group.Models.Count ? group.Models[m] : null;
            if (model == null || model.Mesh == null || model.Material == null)
            {
                Debug.LogWarning($"[Hordebreak] Decor group {group.Name} has a missing voxel model. Run Tools > Hordebreak > Build Survivor Content.");
                return null;
            }
            return new ChunkedInstances(model.Mesh, model.Material, chunks.Count, model.CastsShadow);
        }

        private static float MaxBorderDepth(MapConfig map)
        {
            float depth = 0f;
            foreach (DecorGroup group in map.Groups)
            {
                DecorRule rule = group.Rule;
                if (rule.Pattern == DecorPattern.Border) depth = Mathf.Max(depth, rule.Radius);
            }
            return depth;
        }
    }
}
