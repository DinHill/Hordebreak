using System.Collections.Generic;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// The arena's scattered decor (graves in plots, groves, rocks, grass, flowers, the forest wall), laid out once from
    /// the run's <see cref="MapConfig"/> and seed and drawn every frame as static instanced sprites: thousands of pieces,
    /// a few draw calls, no GameObjects. It keeps clear of the spawn point and of every hand-placed landmark under
    /// <c>landmarksRoot</c> (Environment/Landmarks in Game.unity). Decor is scenery: nothing collides with it.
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

        private readonly List<SpriteBatch> batches = new List<SpriteBatch>(64);
        private readonly List<DecorPlacement> placements = new List<DecorPlacement>(4096);
        private readonly List<DecorRule> rules = new List<DecorRule>(16);
        private readonly List<DecorKeepOut> keepOut = new List<DecorKeepOut>(64);

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        /// <summary>Decor pieces placed this run.</summary>
        public int PlacedCount => placements.Count;

        public void Initialize(ServiceRegistry services)
        {
            batches.Clear();
            placements.Clear();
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
            BuildBatches(map);
        }

        public void Tick(float deltaTime)
        {
            for (int i = 0; i < batches.Count; i++) batches[i].Draw();
        }

        // One batch per (group, sprite), filled once: decor never moves, so the matrices are built here and only drawn after.
        private void BuildBatches(MapConfig map)
        {
            var counts = new Dictionary<(int, int), int>();
            foreach (DecorPlacement p in placements)
            {
                counts.TryGetValue((p.Rule, p.Variant), out int n);
                counts[(p.Rule, p.Variant)] = n + 1;
            }

            var lookup = new Dictionary<(int, int), SpriteBatch>();
            foreach (KeyValuePair<(int, int), int> entry in counts)
            {
                SpriteSheet sheet = map.Groups[entry.Key.Item1].Sprites[entry.Key.Item2];
                if (sheet == null) continue;
                var batch = new SpriteBatch(sheet, entry.Value);
                lookup.Add(entry.Key, batch);
                batches.Add(batch);
            }

            foreach (DecorPlacement p in placements)
            {
                if (!lookup.TryGetValue((p.Rule, p.Variant), out SpriteBatch batch)) continue;
                bool flat = map.Groups[p.Rule].Flat;
                float height = flat ? PixelGrid.DecalLayer : PixelGrid.SortHeight(PixelGrid.ActorLayer, p.Position.y);
                batch.Add(p.Position, height, 0, p.Flip);
            }
        }
    }
}
