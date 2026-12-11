using System.Collections.Generic;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// The air of a stage: falling leaves, ash or snow (voxel models) and low fog banks (a sprite), looped through a square
    /// round the hero and drawn instanced. Pieces fall and drift with the wind; one that sinks below the ground starts
    /// again at the top, one that leaves the square comes back on the far side (<see cref="AmbientLoop"/>). Everything
    /// comes from the run's <see cref="MapConfig"/>; a stage with no drift and no fog draws nothing. Scenery only: nothing
    /// collides with it. Design: GDD, "The map" (fog and leaves decor).
    /// </summary>
    public sealed class AmbientService : MonoBehaviour, IGameService, ITickService
    {
        private const float Low = -3.2f;   // every piece of a drift model is under the ground here
        private const float High = 2f;
        private const float FogHeight = 0.05f;
        private const float FogDriftShare = 0.35f;

        private struct Piece
        {
            public Vector2 Ground;
            public float Height;
            public float Yaw;
            public int Model;
            public bool Flip;
        }

        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartAmbient;
        [SerializeField] private int tickPriority = ServicePriorities.TickAmbient;

        private MapConfig map;
        private PlayerService player;
        private readonly List<InstancedBatch> driftBatches = new List<InstancedBatch>(4);
        private SpriteBatch fogBatch;
        private Piece[] drift = new Piece[0];
        private Piece[] fog = new Piece[0];

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        /// <summary>Drifting pieces and fog banks in the loop.</summary>
        public int PieceCount => drift.Length + fog.Length;

        public void Initialize(ServiceRegistry services)
        {
            player = services.Get<PlayerService>();
            GameSession session = services.Get<GameSession>();
            map = session.Config != null ? session.Config.Map : null;
            driftBatches.Clear();
            if (map == null) return;

            var random = new System.Random(map.Seed + 101);
            float radius = map.AmbientRadius;
            Vector2 center = player.Position;

            int models = 0;
            for (int i = 0; i < map.Drift.Count; i++)
            {
                VoxelModel model = map.Drift[i];
                driftBatches.Add(model != null ? new InstancedBatch(model.Mesh, model.Material, Mathf.Max(1, map.DriftCount)) : null);
                if (model != null) models++;
            }
            drift = new Piece[models > 0 ? map.DriftCount : 0];
            for (int i = 0; i < drift.Length; i++)
            {
                int model;
                do model = random.Next(map.Drift.Count); while (map.Drift[model] == null);
                drift[i] = new Piece
                {
                    Ground = center + RandomOffset(random, radius),
                    Height = Low + (float)random.NextDouble() * (High - Low),
                    Yaw = (float)random.NextDouble() * 360f,
                    Model = model
                };
            }

            fogBatch = map.FogBank != null && map.FogCount > 0 ? new SpriteBatch(map.FogBank, map.FogCount) : null;
            fog = new Piece[fogBatch != null ? map.FogCount : 0];
            for (int i = 0; i < fog.Length; i++)
            {
                fog[i] = new Piece
                {
                    Ground = center + RandomOffset(random, radius),
                    Model = random.Next(Mathf.Max(1, map.FogBank.FrameCount)),
                    Flip = random.Next(2) == 0
                };
            }
        }

        public void Tick(float deltaTime)
        {
            if (map == null) return;
            Vector2 center = player.Position;
            float radius = map.AmbientRadius;

            if (drift.Length > 0)
            {
                Vector2 wind = map.DriftWind * deltaTime;
                float fall = map.DriftFall * deltaTime;
                for (int b = 0; b < driftBatches.Count; b++) driftBatches[b]?.Clear();
                for (int i = 0; i < drift.Length; i++)
                {
                    ref Piece p = ref drift[i];
                    p.Ground = AmbientLoop.Wrap(p.Ground + wind, center, radius);
                    p.Height = AmbientLoop.WrapHeight(p.Height - fall, Low, High);
                    p.Yaw += 20f * deltaTime;
                    driftBatches[p.Model]?.Add(Matrix4x4.TRS(GroundPlane.ToWorld(p.Ground, p.Height), Quaternion.Euler(0f, p.Yaw, 0f), Vector3.one));
                }
                for (int b = 0; b < driftBatches.Count; b++) driftBatches[b]?.Draw();
            }

            if (fogBatch != null)
            {
                Vector2 wind = map.DriftWind * (FogDriftShare * deltaTime);
                fogBatch.Clear();
                for (int i = 0; i < fog.Length; i++)
                {
                    ref Piece p = ref fog[i];
                    p.Ground = AmbientLoop.Wrap(p.Ground + wind, center, radius);
                    fogBatch.Add(p.Ground, FogHeight, p.Model, p.Flip, false, 0f, map.FogScale);
                }
                fogBatch.Draw();
            }
        }

        private static Vector2 RandomOffset(System.Random random, float radius) =>
            new Vector2(((float)random.NextDouble() * 2f - 1f) * radius, ((float)random.NextDouble() * 2f - 1f) * radius);
    }
}
