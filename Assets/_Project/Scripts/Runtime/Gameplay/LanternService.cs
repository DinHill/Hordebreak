using System;
using System.Collections.Generic;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// Breakable lanterns, floor food and the Vacuum (GDD: "Planned pickups"; numbers: balance sheet, Pickups tab). A lantern
    /// in the stage's style is lit just outside the view every 20 s while fewer than six stand
    /// (<see cref="LanternRules.ShouldLight"/>). Each is an enemy with the Prop behaviour and 1 health, so any weapon breaks
    /// it; a broken lantern drops food, gold or, rarely, the Vacuum (<see cref="LanternRules.Roll"/>). The hero picks a drop
    /// up by touch: food heals (and is left lying at full health), gold joins the run's gold, and the Vacuum pulls every gem
    /// on the map in at once (<see cref="PickupService.MagnetizeAll"/>). Lanterns and drops the hero leaves far behind are
    /// taken away. Off in a run with no <see cref="RunConfig.Lanterns"/> (the lobby).
    /// <code>
    /// lanterns.CheatDrop(LanternDrop.Vacuum); // testing: a Vacuum at the hero's feet
    /// </code>
    /// </summary>
    public sealed class LanternService : MonoBehaviour, IGameService, ITickService
    {
        private const float ArenaMargin = 2f;
        private const float DropAhead = 1.5f;
        private const float PhaseStep = 0.618034f;
        private const float FullTurn = 360f;
        private const float BobRate = 0.6f;

        private struct Drop
        {
            public Vector2 Position;
            public LanternDrop Kind;
            public float Phase;
        }

        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartLanterns;
        [SerializeField] private int tickPriority = ServicePriorities.TickLanterns;

        private GameSession session;
        private PlayerService player;
        private EnemyService enemies;
        private PickupService pickups;
        private TerrainService terrain;
        private AudioService audioService;
        private VfxService vfx;
        private LanternConfig config;
        private EnemyDefinition lantern;
        private LanternOdds odds;
        private System.Random random;
        private readonly List<Enemy> lit = new List<Enemy>(8);
        private Drop[] drops = new Drop[0];
        private int dropCount;
        private float sinceLast, lastVacuumAt, clock, nextPhase;
        private InstancedBatch foodBatch, goldBatch, vacuumBatch;
        private SpriteBatch glowBatch;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        /// <summary>False in a run with no LanternConfig or no lantern (the lobby).</summary>
        public bool Enabled => config != null && lantern != null;

        /// <summary>Lanterns standing now.</summary>
        public int Standing => lit.Count;

        /// <summary>Drops lying on the ground now.</summary>
        public int DropCount => dropCount;

        /// <summary>Where drop <paramref name="index"/> (0 to <see cref="DropCount"/> - 1) lies, and what it is.</summary>
        public Vector2 DropPosition(int index) => drops[index].Position;

        /// <summary>What drop <paramref name="index"/> is. Example: <c>lanterns.DropKind(0) == LanternDrop.Food</c>.</summary>
        public LanternDrop DropKind(int index) => drops[index].Kind;

        /// <summary>Raised when the hero picks a drop up, with its kind.</summary>
        public event Action<LanternDrop> OnPickedUp;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            config = session.Config != null ? session.Config.Lanterns : null;
            lantern = session.Config != null ? session.Config.LanternEnemy : null;
            lit.Clear();
            dropCount = 0;
            if (!Enabled) return;

            player = services.Get<PlayerService>();
            enemies = services.Get<EnemyService>();
            pickups = services.Get<PickupService>();
            services.TryGet(out terrain);
            services.TryGet(out audioService);
            services.TryGet(out vfx);

            odds = config.Odds;
            // The lanterns keep their own generator, seeded once from the run's, so they never shift the rest of the run.
            random = new System.Random(session.Random.Next());
            drops = new Drop[config.MaxDrops];
            sinceLast = clock = nextPhase = 0f;
            lastVacuumAt = LanternRules.NeverDropped;
            foodBatch = Batch(config.FoodModel);
            glowBatch = config.DropGlow != null ? new SpriteBatch(config.DropGlow, config.MaxDrops) : null;
            goldBatch = Batch(config.GoldModel);
            vacuumBatch = Batch(config.VacuumModel);
            enemies.OnEnemyKilled += OnKilled;
        }

        private InstancedBatch Batch(VoxelModel model) =>
            model != null ? new InstancedBatch(model.Mesh, model.Material, config.MaxDrops, model.CastsShadow) : null;

        public void Tick(float deltaTime)
        {
            if (!Enabled) return;
            if (session.IsRunning)
            {
                Simulate(deltaTime);
                clock += deltaTime;
            }
            Render();
        }

        private void Simulate(float deltaTime)
        {
            Vector2 at = player.Position;
            float farSq = config.RemoveDistance * config.RemoveDistance;

            for (int i = lit.Count - 1; i >= 0; i--)
            {
                if ((lit[i].Position - at).sqrMagnitude <= farSq) continue;
                enemies.Remove(lit[i]);
                lit.RemoveAt(i);
            }

            sinceLast += deltaTime;
            if (!session.IsHarvest && LanternRules.ShouldLight(lit.Count, sinceLast, odds))
            {
                // No open ground this time: try again in a second.
                sinceLast = TryLight(config.LightMinDistance, config.LightMaxDistance) ? 0f : odds.Interval - 1f;
            }

            float touch = player.Radius + config.TouchRadius;
            for (int i = dropCount - 1; i >= 0; i--)
            {
                float sq = (drops[i].Position - at).sqrMagnitude;
                if (sq > farSq) RemoveDrop(i);
                else if (sq <= touch * touch && PickUp(drops[i].Kind)) RemoveDrop(i);
            }
        }

        // A lantern at a random spot on the ring, on open ground inside the arena.
        private bool TryLight(float minDistance, float maxDistance)
        {
            float half = session.Config.ArenaHalfSize - ArenaMargin;
            for (int i = 0; i < config.SpotTries; i++)
            {
                float angle = (float)(random.NextDouble() * 360.0);
                float distance = Mathf.Lerp(minDistance, maxDistance, (float)random.NextDouble());
                Vector2 spot = player.Position + GroundPlane.Direction(angle) * distance;
                if (Mathf.Abs(spot.x) > half || Mathf.Abs(spot.y) > half) continue;
                if (terrain != null && !terrain.IsOpen(spot, lantern.Radius)) continue;
                if (!enemies.Spawn(lantern, spot, false, true)) return false;
                lit.Add(enemies.Active[enemies.AliveCount - 1]); // Spawn adds at the end
                return true;
            }
            return false;
        }

        private void OnKilled(Enemy enemy)
        {
            if (enemy.Definition != lantern) return;
            lit.Remove(enemy);
            LanternDrop drop = LanternRules.Roll(random, session.Elapsed, lastVacuumAt, odds);
            if (drop == LanternDrop.Vacuum) lastVacuumAt = session.Elapsed;
            AddDrop(enemy.Position, drop);
        }

        private void AddDrop(Vector2 position, LanternDrop kind)
        {
            if (dropCount == drops.Length) RemoveDrop(0); // the oldest goes
            nextPhase = (nextPhase + PhaseStep) % 1f;
            drops[dropCount++] = new Drop { Position = position, Kind = kind, Phase = nextPhase };
        }

        // Keeps the drops oldest first, so a full floor loses its oldest.
        private void RemoveDrop(int index)
        {
            for (int i = index; i < dropCount - 1; i++) drops[i] = drops[i + 1];
            dropCount--;
        }

        // False when the drop stays: food at full health.
        private bool PickUp(LanternDrop kind)
        {
            switch (kind)
            {
                case LanternDrop.Food:
                    if (!LanternRules.Eats(player.Health.Current, player.Health.Max)) return false;
                    player.Heal(config.FoodHeal);
                    audioService?.Play(config.EatSfx);
                    break;
                case LanternDrop.Gold:
                    session.AddGold(config.Gold);
                    audioService?.Play(config.GoldSfx);
                    break;
                case LanternDrop.Vacuum:
                    pickups.MagnetizeAll();
                    audioService?.Play(config.VacuumSfx);
                    vfx?.Play(config.VacuumVfx, player.Position, 0f);
                    Debug.Log($"[Hordebreak] The Vacuum pulls {pickups.GemCount} gems in.");
                    break;
            }
            OnPickedUp?.Invoke(kind);
            return true;
        }

        private void Render()
        {
            foodBatch?.Clear();
            goldBatch?.Clear();
            vacuumBatch?.Clear();
            glowBatch?.Clear();
            for (int i = 0; i < dropCount; i++)
            {
                ref Drop d = ref drops[i];
                // The light pool and glint under it (0.1 readability): DropGlow's runs follow LanternDrop's order.
                glowBatch?.Add(d.Position, PixelGrid.DecalLayer, PickupGlow.Frame((int)d.Kind, clock, config.GlowRate, d.Phase));
                InstancedBatch batch = d.Kind == LanternDrop.Food ? foodBatch : d.Kind == LanternDrop.Gold ? goldBatch : vacuumBatch;
                if (batch == null) continue;
                float bob = Mathf.Sin((clock * BobRate + d.Phase) * Mathf.PI * 2f) * config.BobHeight;
                float yaw = clock * config.SpinSpeed + d.Phase * FullTurn;
                batch.Add(Matrix4x4.TRS(GroundPlane.ToWorld(d.Position, config.HoverHeight + bob), Quaternion.Euler(0f, yaw, 0f), Vector3.one * config.DropScale));
            }
            glowBatch?.Draw();
            foodBatch?.Draw();
            goldBatch?.Draw();
            vacuumBatch?.Draw();
        }

        // ---------------- Testing (the cheat panel) ----------------

        /// <summary>Testing only: lights a lantern now, just inside the view.</summary>
        public void CheatLightNow()
        {
            if (Enabled && session.IsRunning) TryLight(config.LightMinDistance * 0.4f, config.LightMinDistance * 0.5f);
        }

        /// <summary>Testing only: drops <paramref name="kind"/> just in front of the hero.</summary>
        public void CheatDrop(LanternDrop kind)
        {
            if (Enabled && session.IsRunning) AddDrop(player.Position + player.Facing * (player.Radius + config.TouchRadius + DropAhead), kind);
        }

        private void OnDestroy()
        {
            if (enemies != null) enemies.OnEnemyKilled -= OnKilled;
        }
    }
}
