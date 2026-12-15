using System.Collections.Generic;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// The stage's hazards: lays its ground out from the run's <see cref="TerrainConfig"/> and map seed when the run
    /// starts (clear of the spawn point and the hand-placed landmarks), then answers for everyone who moves: what lies
    /// underfoot, how fast they go there, how they slide on ice, where a cliff stops them, and which way the horde should
    /// walk to get round the cliffs to the player (a <see cref="FlowField"/> rebuilt when the player changes cell).
    /// MapDecorService draws the tiles. On a stage without a TerrainConfig every answer is plain ground.
    /// Design: the stage recipes' hazard lines (GDD, "Stages").
    /// </summary>
    public sealed class TerrainService : MonoBehaviour, IGameService, ITickService
    {
        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartTerrain;
        [SerializeField] private int tickPriority = ServicePriorities.TickTerrain;

        [Header("Scene")]
        [Tooltip("Hand-placed landmarks: every child is kept clear of hazards.")]
        [SerializeField] private Transform landmarksRoot;

        private readonly List<DecorKeepOut> keepOut = new List<DecorKeepOut>(64);
        private PlayerService player;
        private GameSession session;
        private TelegraphService telegraphs;
        private WeatherService weather;
        private FlowField flow;
        private float fallTimer;

        /// <summary>What the run log names a falling bone that hurt the hero.</summary>
        public const string FallingBonesSource = "Falling bones";

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        /// <summary>The ground, or null on plain ground.</summary>
        public TerrainMap Map { get; private set; }

        /// <summary>The run's terrain settings, or null on plain ground.</summary>
        public TerrainConfig Config { get; private set; }

        public void Initialize(ServiceRegistry services)
        {
            Map = null;
            flow = null;
            session = services.Get<GameSession>();
            RunConfig run = session.Config;
            services.TryGet(out player);
            services.TryGet(out telegraphs);
            services.TryGet(out weather);
            Config = run.Terrain;
            fallTimer = Config != null ? Config.FallingHazardStart : 0f;
            if (Config == null) return;

            MapConfig decor = run.Map;
            keepOut.Clear();
            keepOut.Add(new DecorKeepOut(Vector2.zero, decor != null ? decor.SpawnClearing : 0f));
            if (landmarksRoot != null)
            {
                float clearance = decor != null ? decor.LandmarkClearance : 0f;
                foreach (Transform landmark in landmarksRoot)
                    keepOut.Add(new DecorKeepOut(GroundPlane.FromWorld(landmark.position), clearance));
            }

            Map = new TerrainMap(run.ArenaHalfSize, Config.CellSize);
            TerrainLayout.Generate(unchecked((decor != null ? decor.Seed : 0) * 31 + 17), Map, Config.Rules, keepOut);
            if (Map.BlockedCells > 0) flow = new FlowField(Config.FlowWindowCells);
            Debug.Log($"[Hordebreak] Terrain: {Map.HazardCells} hazard cells, {Map.BlockedCells} of them cliffs.");
        }

        public void Tick(float deltaTime)
        {
            if (Config != null && Config.FallingHazard && telegraphs != null && player != null && session.IsRunning)
            {
                // Falling bones: every cooldown, spots round the hero are marked, then struck (GDD, Ossuary Hills).
                fallTimer -= deltaTime;
                if (fallTimer <= 0f)
                {
                    telegraphs.Rain(Config.BoneFall, player.Position, session.Random, FallingBonesSource);
                    fallTimer = Config.BoneFall.Cooldown;
                }
            }
            if (flow == null || player == null) return;
            Map.CellOf(player.Position, out int x, out int y);
            if (flow.TargetCell.x != x || flow.TargetCell.y != y || flow.StepsAt(Map, player.Position) == FlowField.Unreached)
                flow.Rebuild(Map, player.Position);
        }

        /// <summary>What lies under <paramref name="point"/>.</summary>
        public TerrainKind KindAt(Vector2 point) => Map != null ? Map.KindAt(point) : TerrainKind.None;

        /// <summary>The move-speed multiplier on <paramref name="kind"/>: slower in water, 1 elsewhere.</summary>
        public float SpeedFactor(TerrainKind kind) => kind == TerrainKind.Water ? Config.WaterSpeedFactor : 1f;

        /// <summary>
        /// The velocity a body has after <paramref name="deltaTime"/> when it wants <paramref name="desired"/>: on ice it
        /// eases toward it at the config's grip (sliding, slow to turn and stop); anywhere else it takes it at once.
        /// </summary>
        public Vector2 Steer(Vector2 velocity, Vector2 desired, TerrainKind kind, float deltaTime) =>
            kind == TerrainKind.Ice ? Vector2.MoveTowards(velocity, desired, Config.IceGrip * IceGripWeather * deltaTime) : desired;

        // A blizzard loosens the ice's grip further (GDD: Weather system, Blizzard).
        private float IceGripWeather => weather != null ? weather.IceGrip : 1f;

        /// <summary>Moves a round body by <paramref name="delta"/>, stopped and slid along by cliffs.</summary>
        public Vector2 Move(Vector2 from, Vector2 delta, float radius) => Map != null ? Map.Move(from, delta, radius) : from + delta;

        /// <summary>True if a body of <paramref name="radius"/> can stand at <paramref name="point"/> (no cliff in the way).</summary>
        public bool IsOpen(Vector2 point, float radius) => Map == null || !Map.Overlaps(point, radius);

        /// <summary>
        /// The way to walk from <paramref name="from"/> to the player when a cliff stands between them. False when the
        /// way is straight (no cliffs, a clear line, or no path known): walk straight at the player.
        /// </summary>
        public bool TryPath(Vector2 from, Vector2 to, out Vector2 direction)
        {
            direction = Vector2.zero;
            if (flow == null || Map.LineClear(from, to)) return false;
            return flow.TryDirection(Map, from, out direction);
        }
    }
}
