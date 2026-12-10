using System;
using System.Collections.Generic;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;
using UnityEngine.Pool;

namespace Hordebreak.Gameplay
{
    /// <summary>One enemy in the horde: plain data moved by <see cref="EnemyService"/>, never a GameObject.</summary>
    public sealed class Enemy
    {
        public EnemyDefinition Definition;
        public Vector2 Position;
        /// <summary>Last frame's movement in units per second: kept so bodies on ice slide.</summary>
        public Vector2 Velocity;
        public float Health;
        public float HitPulse;
        /// <summary>Seconds added to the animation clock, so a crowd doesn't move in step.</summary>
        public float AnimOffset;
        public bool Alive;
        internal int Index;
    }

    /// <summary>
    /// The horde: every enemy moved in one loop toward the player, pushed apart from its neighbours,
    /// hurting the player on touch, and drawn instanced: as 3D voxel rigs turned to face the player when the definition
    /// has one, else as pixel sprites (mirrored to face the player, a soft shadow underneath); either flashes white when
    /// hit. Enemies come from a pool filled
    /// before play. Its spatial grid answers "which enemies are near here" for weapons and projectiles.
    /// The stage's ground (<see cref="TerrainService"/>) slows them in water, slides them on ice, burns them in ash, and
    /// turns them round cliffs along its flow field.
    /// Design: design/game-brief.md, "Enemies".
    /// </summary>
    public sealed class EnemyService : MonoBehaviour, IGameService, ITickService
    {
        private const float HitPulseSeconds = 0.1f;
        /// <summary>Golden-ratio steps spread each new enemy's animation offset evenly.</summary>
        private const float OffsetStep = 0.618034f;
        private const float OffsetSpanSeconds = 8f;

        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartEnemies;
        [SerializeField] private int tickPriority = ServicePriorities.TickEnemies;

        private GameSession session;
        private PlayerService player;
        private PickupService pickups;
        private TerrainService terrain;
        private WaveConfig waves;

        private readonly List<Enemy> active = new List<Enemy>(1024);
        private readonly List<Enemy> neighbours = new List<Enemy>(64);
        private readonly List<Enemy> areaHits = new List<Enemy>(128);
        private readonly Dictionary<EnemyDefinition, SpriteBatch> batches = new Dictionary<EnemyDefinition, SpriteBatch>();
        private readonly Dictionary<EnemyDefinition, RigBatch> rigs = new Dictionary<EnemyDefinition, RigBatch>();
        private SpriteBatch shadows;
        private ObjectPool<Enemy> pool;
        private SpatialHashGrid<Enemy> grid;
        private float animClock;
        private float nextOffset;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        public int AliveCount => active.Count;
        public IReadOnlyList<Enemy> Active => active;

        /// <summary>The largest radius of any enemy type, for padding hit queries.</summary>
        public float MaxRadius { get; private set; } = 0.5f;

        /// <summary>Raised when an enemy dies, before it returns to the pool.</summary>
        public event Action<Enemy> OnEnemyKilled;

        /// <summary>Raised when an enemy joins the horde.</summary>
        public event Action<Enemy> OnEnemySpawned;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            player = services.Get<PlayerService>();
            pickups = services.Get<PickupService>();
            services.TryGet(out terrain);
            waves = session.Config.Waves;
            if (waves == null) throw new InvalidOperationException("[Hordebreak] The RunConfig has no WaveConfig.");

            int capacity = waves.MaxAliveEnemies;
            pool = new ObjectPool<Enemy>(() => new Enemy(), null, e => { e.Alive = false; e.Definition = null; },
                null, false, capacity, capacity);
            PoolPrewarm.Fill(pool, capacity);
            grid = new SpatialHashGrid<Enemy>(waves.GridCellSize);
            shadows = new SpriteBatch(session.Config.Shadow, capacity);
            animClock = 0f;
            nextOffset = 0f;

            foreach (SpawnWave wave in waves.Waves)
            {
                if (wave?.Enemy != null) EnsureBatch(wave.Enemy);
            }
        }

        /// <summary>Spawns an enemy at <paramref name="position"/>. Returns false when the horde is at its cap.</summary>
        public bool Spawn(EnemyDefinition definition, Vector2 position)
        {
            if (definition == null || active.Count >= waves.MaxAliveEnemies) return false;

            Enemy enemy = pool.Get();
            enemy.Definition = definition;
            enemy.Position = position;
            enemy.Velocity = Vector2.zero;
            enemy.Health = definition.MaxHealth;
            enemy.HitPulse = 0f;
            nextOffset = (nextOffset + OffsetStep) % 1f;
            enemy.AnimOffset = nextOffset * OffsetSpanSeconds;
            enemy.Alive = true;
            enemy.Index = active.Count;
            active.Add(enemy);
            EnsureBatch(definition);
            OnEnemySpawned?.Invoke(enemy);
            return true;
        }

        /// <summary>Damages an enemy; at zero health it dies, drops its XP and counts as a kill.</summary>
        public void Damage(Enemy enemy, float amount) => Damage(enemy, amount, true);

        /// <summary>Damage with or without the white hit flash: burning ash hurts every frame and would keep it lit.</summary>
        private void Damage(Enemy enemy, float amount, bool flash)
        {
            if (enemy == null || !enemy.Alive || amount <= 0f) return;
            enemy.Health -= amount;
            if (flash) enemy.HitPulse = HitPulseSeconds;
            if (enemy.Health <= 0f) Kill(enemy);
        }

        /// <summary>
        /// Damages every living enemy whose body overlaps the circle at <paramref name="center"/>: blasts, strikes, auras
        /// and clouds. Returns how many were hit.
        /// <code>enemies.DamageInRadius(blastPoint, weapon.AreaRadius, damage);</code>
        /// </summary>
        public int DamageInRadius(Vector2 center, float radius, float amount)
        {
            if (radius <= 0f || amount <= 0f) return 0;
            grid.Query(center, radius + MaxRadius, areaHits);
            int hit = 0;
            for (int i = 0; i < areaHits.Count; i++)
            {
                Enemy e = areaHits[i];
                if (!e.Alive) continue;
                float reach = radius + e.Definition.Radius;
                if ((e.Position - center).sqrMagnitude > reach * reach) continue;
                Damage(e, amount);
                hit++;
            }
            return hit;
        }

        /// <summary>Fills <paramref name="results"/> with enemies within <paramref name="radius"/> (as of this frame's grid). Check <see cref="Enemy.Alive"/>.</summary>
        public void QueryNear(Vector2 center, float radius, List<Enemy> results) => grid.Query(center, radius, results);

        /// <summary>The nearest living enemy within <paramref name="range"/>, or null.</summary>
        public Enemy FindNearest(Vector2 center, float range)
        {
            grid.Query(center, range, neighbours);
            Enemy best = null;
            float bestSq = float.MaxValue;
            for (int i = 0; i < neighbours.Count; i++)
            {
                Enemy e = neighbours[i];
                if (!e.Alive) continue;
                float sq = (e.Position - center).sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    best = e;
                }
            }
            return best;
        }

        public void Tick(float deltaTime)
        {
            if (session.IsRunning)
            {
                Simulate(deltaTime);
                animClock += deltaTime;
            }
            Render();
        }

        private void Simulate(float deltaTime)
        {
            Vector2 target = player.Position;
            float despawnSq = waves.DespawnDistance * waves.DespawnDistance;
            bool hazards = terrain != null && terrain.Map != null;

            for (int i = 0; i < active.Count; i++)
            {
                Enemy e = active[i];
                EnemyDefinition def = e.Definition;
                Vector2 toPlayer = target - e.Position;
                float distSq = toPlayer.sqrMagnitude;

                // Stragglers left far behind come back around the player instead of being lost.
                if (distSq > despawnSq)
                {
                    e.Position = target - toPlayer.normalized * waves.SpawnDistanceMin;
                    e.Velocity = Vector2.zero;
                    continue;
                }

                TerrainKind ground = hazards ? terrain.KindAt(e.Position) : TerrainKind.None;
                if (!hazards || !terrain.TryPath(e.Position, target, out Vector2 way))
                    way = distSq > 1e-6f ? toPlayer / Mathf.Sqrt(distSq) : Vector2.zero;
                Vector2 step = way * (def.MoveSpeed * (hazards ? terrain.SpeedFactor(ground) : 1f));

                if (waves.Separation > 0f)
                {
                    grid.Query(e.Position, def.Radius + MaxRadius, neighbours);
                    Vector2 push = Vector2.zero;
                    for (int n = 0; n < neighbours.Count; n++)
                    {
                        Enemy other = neighbours[n];
                        if (other == e || !other.Alive) continue;
                        Vector2 away = e.Position - other.Position;
                        float minDist = def.Radius + other.Definition.Radius;
                        float sq = away.sqrMagnitude;
                        if (sq >= minDist * minDist || sq < 1e-8f) continue;
                        float dist = Mathf.Sqrt(sq);
                        push += away / dist * (minDist - dist);
                    }
                    step += push * waves.Separation;
                }

                e.Velocity = hazards ? terrain.Steer(e.Velocity, step, ground, deltaTime) : step;
                e.Position = hazards ? terrain.Move(e.Position, e.Velocity * deltaTime, def.Radius) : e.Position + e.Velocity * deltaTime;
                if (e.HitPulse > 0f) e.HitPulse -= deltaTime;

                float touch = def.Radius + player.Radius;
                if ((target - e.Position).sqrMagnitude <= touch * touch) player.TakeDamage(def.ContactDamage);
            }

            if (hazards) Burn(deltaTime);
            grid.Clear();
            for (int i = 0; i < active.Count; i++) grid.Insert(active[i], active[i].Position);
        }

        // Monsters standing in ash take its damage. Backwards: a death swaps the last monster into this slot, already done.
        private void Burn(float deltaTime)
        {
            float burn = terrain.Config.AshEnemyDamagePerSecond * deltaTime;
            if (burn <= 0f) return;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                Enemy e = active[i];
                if (terrain.KindAt(e.Position) == TerrainKind.Ash) Damage(e, burn, false);
            }
        }

        private void Render()
        {
            foreach (SpriteBatch batch in batches.Values) batch.Clear();
            foreach (RigBatch rig in rigs.Values) rig.Clear();
            shadows.Clear();

            Vector2 playerAt = player.Position;
            float playerX = playerAt.x;
            for (int i = 0; i < active.Count; i++)
            {
                Enemy e = active[i];
                EnemyDefinition def = e.Definition;
                if (rigs.TryGetValue(def, out RigBatch rigBatch))
                {
                    rigBatch.Add(e.Position, RigPose.YawToward(playerAt - e.Position), animClock + e.AnimOffset, 1f, e.HitPulse > 0f, def.SpriteScale);
                    continue;
                }
                if (!batches.TryGetValue(def, out SpriteBatch batch) || def.Sprite == null) continue;
                int frame = def.Sprite.FrameAt(animClock + e.AnimOffset);
                bool faceLeft = playerX < e.Position.x;
                float height = PixelGrid.ActorLayer;
                batch.Add(e.Position, height, frame, faceLeft, e.HitPulse > 0f, 0f, def.SpriteScale);
                shadows.Add(e.Position, PixelGrid.ShadowLayer, 0, false, false, 0f, def.SpriteScale);
            }

            shadows.Draw();
            foreach (SpriteBatch batch in batches.Values) batch.Draw();
            foreach (RigBatch rig in rigs.Values) rig.Draw();
        }

        private void Kill(Enemy enemy)
        {
            pickups.DropXp(enemy.Position, enemy.Definition.XpDrop);
            session.AddKill();
            OnEnemyKilled?.Invoke(enemy);

            // Swap-remove: O(1). Nothing iterates the active list while projectiles hit.
            int index = enemy.Index;
            int last = active.Count - 1;
            if (index != last)
            {
                active[index] = active[last];
                active[index].Index = index;
            }
            active.RemoveAt(last);
            pool.Release(enemy);
        }

        private void EnsureBatch(EnemyDefinition definition)
        {
            if (batches.ContainsKey(definition) || rigs.ContainsKey(definition)) return;
            if (definition.Rig != null) rigs.Add(definition, new RigBatch(definition.Rig, waves.MaxAliveEnemies));
            else batches.Add(definition, new SpriteBatch(definition.Sprite, waves.MaxAliveEnemies));
            MaxRadius = Mathf.Max(MaxRadius, definition.Radius);
        }
    }
}
