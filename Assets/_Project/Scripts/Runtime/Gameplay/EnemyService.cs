using System;
using System.Collections.Generic;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;
using UnityEngine.Pool;

namespace Hordebreak.Gameplay
{
    /// <summary>Where a lunging monster is in its lunge.</summary>
    public enum LungeState
    {
        None = 0,
        Windup = 1,
        Dash = 2,
    }

    /// <summary>One enemy in the horde: plain data moved by <see cref="EnemyService"/>, never a GameObject.</summary>
    public sealed class Enemy
    {
        public EnemyDefinition Definition;
        public Vector2 Position;
        /// <summary>Last frame's movement in units per second: kept so bodies on ice slide.</summary>
        public Vector2 Velocity;
        public float Health;
        public float MaxHealth;
        /// <summary>Seconds left of the hit reaction (flash, flush, squash).</summary>
        public float HitPulse;
        /// <summary>Seconds added to the animation clock, so a crowd doesn't move in step.</summary>
        public float AnimOffset;
        public bool Alive;
        /// <summary>A tougher, bigger, glowing copy that drops a chest (GDD: elites).</summary>
        public bool Elite;
        /// <summary>Size against its definition: 1, or the elite scale.</summary>
        public float Scale;
        /// <summary>Its collision radius: the definition's, times its scale.</summary>
        public float Radius;
        public float ContactDamage;
        public int XpDrop;
        /// <summary>Seconds left of a slow, and the share of its speed it keeps meanwhile.</summary>
        public float SlowTimer;
        public float SlowTo;
        /// <summary>Ranged: seconds to its next volley. Lunger: seconds until it may lunge again.</summary>
        public float ActionTimer;
        public LungeState Lunge;
        public float LungeTimer;
        public Vector2 LungeDirection;
        /// <summary>Set by the boss service: the body stands still (an attack's windup).</summary>
        public bool HoldStill;
        /// <summary>Set by the boss service: a dash along this velocity for the forced seconds left.</summary>
        public Vector2 ForcedVelocity;
        public float ForcedTimer;
        internal int Index;
    }

    /// <summary>
    /// The horde: every enemy moved in one loop toward the player, pushed apart from its neighbours, hurting the player on
    /// touch, and drawn instanced as 3D voxel rigs turned to face the player (pixel sprites when a definition has no rig).
    /// A hit makes a monster flash white, flush red and squash. Elites are bigger and tougher, glow on a ring and drop a
    /// chest (ChestService). Behaviours: ranged monsters hold their range and fire (HostileShotService); lungers crouch,
    /// then dash; splitters break into smaller ones when they die; shielded ones shrug off hits from the front; some
    /// burst on death (TelegraphService marks the blast first). Bosses are steered by BossService through
    /// <see cref="Enemy.HoldStill"/> and <see cref="Enemy.ForcedVelocity"/>. Enemies come from a pool filled before play.
    /// Its spatial grid answers "which enemies are near here" for weapons and projectiles. The stage's ground
    /// (<see cref="TerrainService"/>) slows them in water, slides them on ice, burns them in ash, and turns them round
    /// cliffs along its flow field. Breakable lanterns are enemies too (<see cref="EnemyBehaviour.Prop"/>): they stand still,
    /// never hurt, drop no XP and are not kills, so every weapon breaks them with no new hit code. At dawn every monster
    /// turns to ash and leaves its XP (<see cref="GameSession.OnDawn"/>); in endless mode the spawner raises
    /// <see cref="HealthMultiplier"/> each loop. Design: GDD, "Enemies", "Elites and bosses", "Stages", "Planned pickups" and
    /// "End of run and endless mode".
    /// </summary>
    public sealed class EnemyService : MonoBehaviour, IGameService, ITickService
    {
        /// <summary>The hit reaction when the run has no VfxConfig.</summary>
        private const float DefaultHitSeconds = 0.16f;
        /// <summary>Golden-ratio steps spread each new enemy's animation offset evenly.</summary>
        private const float OffsetStep = 0.618034f;
        private const float OffsetSpanSeconds = 8f;
        /// <summary>A lunger's crouch: how flat it squashes while winding up.</summary>
        private const float LungeCrouch = 0.3f;
        /// <summary>Split-off monsters land this far from where their parent died.</summary>
        private const float SplitScatter = 0.6f;

        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartEnemies;
        [SerializeField] private int tickPriority = ServicePriorities.TickEnemies;

        private GameSession session;
        private PlayerService player;
        private PickupService pickups;
        private TerrainService terrain;
        private WeatherService weather;
        private HostileShotService hostile;
        private TelegraphService telegraphs;
        private VfxService vfx;
        private CameraFollow view;
        private WaveConfig waves;
        private float hitSeconds, hitWhiteShare, hitSquash;

        private readonly List<Enemy> active = new List<Enemy>(1024);
        private readonly List<Enemy> neighbours = new List<Enemy>(64);
        private readonly List<Enemy> areaHits = new List<Enemy>(128);
        private readonly Dictionary<EnemyDefinition, SpriteBatch> batches = new Dictionary<EnemyDefinition, SpriteBatch>();
        private readonly Dictionary<EnemyDefinition, RigBatch> rigs = new Dictionary<EnemyDefinition, RigBatch>();
        private SpriteBatch shadows;
        private SpriteBatch auras;
        private ObjectPool<Enemy> pool;
        private SpatialHashGrid<Enemy> grid;
        private float animClock;
        private float nextOffset;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        public int AliveCount => active.Count;
        public IReadOnlyList<Enemy> Active => active;

        /// <summary>
        /// Where enemies spawn and stragglers come back: the wave table's ring, moved out past the camera's reach on a
        /// wide screen (<see cref="SpawnRing"/>). Updated every frame.
        /// </summary>
        public SpawnRing Ring { get; private set; }

        /// <summary>The largest radius of any enemy type (elites included), for padding hit queries.</summary>
        public float MaxRadius { get; private set; } = 0.5f;

        /// <summary>
        /// Set by KeeperService while a curse runs (GDD: Graveyard keepers): every enemy's speed is multiplied by this,
        /// after the ground and the weather (Quickened dead, Hunted). 1 outside a trial.
        /// </summary>
        public float SpeedMultiplier { get; set; } = 1f;

        /// <summary>
        /// Set by KeeperService while a curse runs: damage to enemies is divided by this, so they have that much more
        /// health and a wounded one keeps its share when the curse starts or lifts (Hardened dead, Iron dead). 1 outside a trial.
        /// </summary>
        public float Toughness { get; set; } = 1f;

        /// <summary>
        /// Set by the spawner as each endless loop starts (<see cref="EndlessLoop.HealthMultiplier"/>): monsters spawned from
        /// then on have this much more health. Lanterns keep theirs. 1 before the night.
        /// </summary>
        public float HealthMultiplier { get; set; } = 1f;

        /// <summary>Raised at dawn with how many monsters turned to ash.</summary>
        public event Action<int> OnAshed;

        /// <summary>Raised when an enemy dies, before it returns to the pool.</summary>
        public event Action<Enemy> OnEnemyKilled;

        /// <summary>Raised when an enemy joins the horde.</summary>
        public event Action<Enemy> OnEnemySpawned;

        /// <summary>Raised for every hit that does damage, with the damage done (after a shield): damage numbers, hit sounds.</summary>
        public event Action<Enemy, float> OnEnemyDamaged;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            player = services.Get<PlayerService>();
            pickups = services.Get<PickupService>();
            SpeedMultiplier = Toughness = HealthMultiplier = 1f;
            services.TryGet(out terrain);
            services.TryGet(out vfx);
            services.TryGet(out view);
            services.TryGet(out weather);
            services.TryGet(out hostile);
            services.TryGet(out telegraphs);
            waves = session.Config.Waves;
            if (waves == null) throw new InvalidOperationException("[Hordebreak] The RunConfig has no WaveConfig.");
            VfxConfig look = session.Config.Vfx;
            hitSeconds = look != null ? look.HitSeconds : DefaultHitSeconds;
            hitWhiteShare = look != null ? look.HitWhiteShare : 0.35f;
            hitSquash = look != null ? look.HitSquash : 0.2f;

            int capacity = waves.MaxAliveEnemies;
            pool = new ObjectPool<Enemy>(() => new Enemy(), null, e => { e.Alive = false; e.Definition = null; },
                null, false, capacity, capacity);
            PoolPrewarm.Fill(pool, capacity);
            grid = new SpatialHashGrid<Enemy>(waves.GridCellSize);
            UpdateRing();
            shadows = new SpriteBatch(session.Config.Shadow, capacity);
            auras = waves.EliteAura != null ? new SpriteBatch(waves.EliteAura, 64) : null;
            animClock = 0f;
            nextOffset = 0f;

            foreach (EnemyDefinition definition in RunEnemies.All(session.Config)) EnsureBatch(definition);
            session.OnDawn += AshAll;
        }

        private void OnDestroy()
        {
            if (session != null) session.OnDawn -= AshAll;
        }

        /// <summary>
        /// Spawns an enemy at <paramref name="position"/>, as an elite when <paramref name="elite"/>. Returns false when the
        /// horde is at its cap, unless <paramref name="force"/>: then the farthest ordinary enemy makes room (GDD: bosses
        /// never fall to the cap).
        /// </summary>
        public bool Spawn(EnemyDefinition definition, Vector2 position, bool elite = false, bool force = false)
        {
            if (definition == null) return false;
            if (active.Count >= waves.MaxAliveEnemies && (!force || !MakeRoom())) return false;

            Enemy enemy = pool.Get();
            enemy.Definition = definition;
            enemy.Position = position;
            enemy.Velocity = Vector2.zero;
            enemy.Elite = elite && !definition.IsBoss && !definition.IsProp;
            enemy.Scale = enemy.Elite ? waves.EliteScale : 1f;
            enemy.Radius = definition.Radius * enemy.Scale;
            enemy.MaxHealth = definition.MaxHealth * (enemy.Elite ? waves.EliteHealthMultiplier : 1f) *
                (definition.IsProp ? 1f : HealthMultiplier);
            enemy.Health = enemy.MaxHealth;
            enemy.ContactDamage = definition.ContactDamage * (enemy.Elite ? waves.EliteDamageMultiplier : 1f);
            enemy.XpDrop = Mathf.RoundToInt(definition.XpDrop * (enemy.Elite ? waves.EliteXpMultiplier : 1f));
            enemy.HitPulse = 0f;
            enemy.SlowTimer = 0f;
            enemy.SlowTo = 1f;
            enemy.ActionTimer = definition.Behaviour == EnemyBehaviour.Ranged ? definition.FireInterval * 0.5f : 0f;
            enemy.Lunge = LungeState.None;
            enemy.LungeTimer = 0f;
            enemy.HoldStill = false;
            enemy.ForcedTimer = 0f;
            nextOffset = (nextOffset + OffsetStep) % 1f;
            enemy.AnimOffset = nextOffset * OffsetSpanSeconds;
            enemy.Alive = true;
            enemy.Index = active.Count;
            active.Add(enemy);
            EnsureBatch(definition);
            OnEnemySpawned?.Invoke(enemy);
            return true;
        }

        /// <summary>Damages an enemy from above (blasts, strikes, auras, clouds: no shield stops them). At zero health it dies.</summary>
        public void Damage(Enemy enemy, float amount) => Damage(enemy, amount, true, false, Vector2.zero);

        /// <summary>Kills an enemy outright, whatever curse toughens the horde (a Break's burst).</summary>
        public void Slay(Enemy enemy)
        {
            if (enemy != null && enemy.Alive) Damage(enemy, (enemy.Health + 1f) * Mathf.Max(1f, Toughness), true, false, Vector2.zero);
        }

        /// <summary>
        /// Damages an enemy hit from <paramref name="from"/> (a projectile, the hero's sweep): a shielded monster facing
        /// the hero takes only its shield factor from inside its shield's arc. Returns the damage done.
        /// </summary>
        public float Damage(Enemy enemy, float amount, Vector2 from) => Damage(enemy, amount, true, true, from);

        /// <summary>Slows an enemy to <paramref name="speedShare"/> of its speed for <paramref name="seconds"/> (the stronger slow wins).</summary>
        public void Slow(Enemy enemy, float speedShare, float seconds)
        {
            if (enemy == null || !enemy.Alive || seconds <= 0f || speedShare >= 1f) return;
            if (enemy.SlowTimer <= 0f || speedShare < enemy.SlowTo) enemy.SlowTo = Mathf.Clamp01(speedShare);
            enemy.SlowTimer = Mathf.Max(enemy.SlowTimer, seconds);
        }

        private float Damage(Enemy enemy, float amount, bool react, bool directional, Vector2 from)
        {
            if (enemy == null || !enemy.Alive || amount <= 0f) return 0f;
            if (directional && Shielded(enemy, from)) amount *= enemy.Definition.ShieldFactor;
            if (Toughness != 1f) amount /= Mathf.Max(0.01f, Toughness);
            if (amount <= 0f) return 0f;
            enemy.Health -= amount;
            if (react) enemy.HitPulse = hitSeconds;
            OnEnemyDamaged?.Invoke(enemy, amount);
            if (enemy.Health <= 0f) Kill(enemy);
            return amount;
        }

        // A shield covers the arc in front of the monster, which always faces the hero.
        private bool Shielded(Enemy enemy, Vector2 from)
        {
            float arc = enemy.Definition.ShieldArc;
            if (arc <= 0f) return false;
            Vector2 front = player.Position - enemy.Position;
            Vector2 toSource = from - enemy.Position;
            if (front.sqrMagnitude < 1e-6f || toSource.sqrMagnitude < 1e-6f) return false;
            return Vector2.Angle(front, toSource) <= arc * 0.5f;
        }

        /// <summary>
        /// Damages every living enemy whose body overlaps the circle at <paramref name="center"/>: blasts, strikes, auras
        /// and clouds; slows them too when <paramref name="slowTo"/> is below 1. Returns how many were hit.
        /// <code>enemies.DamageInRadius(blastPoint, radius, damage);</code>
        /// </summary>
        public int DamageInRadius(Vector2 center, float radius, float amount, float slowTo = 1f, float slowSeconds = 0f)
        {
            if (radius <= 0f || amount <= 0f) return 0;
            grid.Query(center, radius + MaxRadius, areaHits);
            int hit = 0;
            for (int i = 0; i < areaHits.Count; i++)
            {
                Enemy e = areaHits[i];
                if (!e.Alive) continue;
                float reach = radius + e.Radius;
                if ((e.Position - center).sqrMagnitude > reach * reach) continue;
                Slow(e, slowTo, slowSeconds);
                Damage(e, amount);
                hit++;
            }
            return hit;
        }

        /// <summary>Fills <paramref name="results"/> with enemies within <paramref name="radius"/> (as of this frame's grid). Check <see cref="Enemy.Alive"/>.</summary>
        public void QueryNear(Vector2 center, float radius, List<Enemy> results) => grid.Query(center, radius, results);

        /// <summary>The nearest living enemy within <paramref name="range"/>, or null; <paramref name="except"/> is skipped.</summary>
        public Enemy FindNearest(Vector2 center, float range, Enemy except = null)
        {
            grid.Query(center, range, neighbours);
            Enemy best = null, bestProp = null;
            float bestSq = range * range, bestPropSq = bestSq;
            for (int i = 0; i < neighbours.Count; i++)
            {
                Enemy e = neighbours[i];
                if (!e.Alive || e == except) continue;
                float sq = (e.Position - center).sqrMagnitude;
                if (e.Definition.IsProp)
                {
                    if (sq < bestPropSq)
                    {
                        bestPropSq = sq;
                        bestProp = e;
                    }
                }
                else if (sq < bestSq)
                {
                    bestSq = sq;
                    best = e;
                }
            }
            // Aim at a monster first; a lantern only when no monster is in range.
            return best ?? bestProp;
        }

        public void Tick(float deltaTime)
        {
            UpdateRing();
            if (session.IsRunning)
            {
                Simulate(deltaTime);
                animClock += deltaTime;
            }
            Render();
        }

        // The ring for this frame's screen shape (a resized window or a 32:9 monitor sees further across).
        private void UpdateRing()
        {
            float reach = view != null ? view.VisibleGroundRadius : 0f;
            Ring = SpawnRing.For(waves.SpawnDistanceMin, waves.SpawnDistanceMax, waves.DespawnDistance, reach, waves.SpawnViewMargin);
        }

        private void Simulate(float deltaTime)
        {
            Vector2 target = player.Position;
            float despawnSq = Ring.Despawn * Ring.Despawn;
            bool hazards = terrain != null && terrain.Map != null;
            Vector2 drift = weather != null ? weather.Drift : Vector2.zero;

            for (int i = 0; i < active.Count; i++)
            {
                Enemy e = active[i];
                EnemyDefinition def = e.Definition;
                if (def.IsProp)
                {
                    // A lantern stands where it was lit (LanternService takes it away when the hero is far).
                    if (e.HitPulse > 0f) e.HitPulse -= deltaTime;
                    continue;
                }
                Vector2 toPlayer = target - e.Position;
                float distSq = toPlayer.sqrMagnitude;
                float dist = Mathf.Sqrt(distSq);
                Vector2 toward = dist > 1e-3f ? toPlayer / dist : Vector2.zero;

                // Stragglers left far behind come back around the player instead of being lost.
                if (distSq > despawnSq && !def.IsBoss)
                {
                    e.Position = target - toward * Ring.Min;
                    e.Velocity = Vector2.zero;
                    continue;
                }

                if (e.HitPulse > 0f) e.HitPulse -= deltaTime;
                if (e.SlowTimer > 0f) e.SlowTimer -= deltaTime;
                float slow = e.SlowTimer > 0f ? e.SlowTo : 1f;
                TerrainKind ground = hazards ? terrain.KindAt(e.Position) : TerrainKind.None;

                Vector2 step;
                if (e.ForcedTimer > 0f)
                {
                    e.ForcedTimer -= deltaTime;
                    step = e.ForcedVelocity;
                }
                else if (e.HoldStill) step = Vector2.zero;
                else
                {
                    // Ground and weather slow the horde together, bosses too, never below the floor (GDD: Weather system).
                    float groundFactor = hazards ? terrain.SpeedFactor(ground) : 1f;
                    float speedFactor = (weather != null ? weather.EnemySpeedOn(groundFactor) : groundFactor) * SpeedMultiplier;
                    step = Steer(e, def, toward, dist, deltaTime) * (def.MoveSpeed * slow * speedFactor);
                }

                if (e.Lunge == LungeState.Dash) step = e.LungeDirection * def.LungeSpeed * slow * SpeedMultiplier;
                // Round cliffs along the flow field, when it is walking toward the hero (not backing off or dashing).
                if (hazards && e.Lunge == LungeState.None && e.ForcedTimer <= 0f && !e.HoldStill && Vector2.Dot(step, toward) > 0f &&
                    terrain.TryPath(e.Position, target, out Vector2 way))
                    step = way * step.magnitude;

                if (waves.Separation > 0f && e.ForcedTimer <= 0f)
                {
                    grid.Query(e.Position, e.Radius + MaxRadius, neighbours);
                    Vector2 push = Vector2.zero;
                    for (int n = 0; n < neighbours.Count; n++)
                    {
                        Enemy other = neighbours[n];
                        if (other == e || !other.Alive) continue;
                        Vector2 away = e.Position - other.Position;
                        float minDist = e.Radius + other.Radius;
                        float sq = away.sqrMagnitude;
                        if (sq >= minDist * minDist || sq < 1e-8f) continue;
                        float d = Mathf.Sqrt(sq);
                        // A boss shoulders the crowd aside; it is not pushed back by it.
                        if (def.IsBoss && !other.Definition.IsBoss) continue;
                        push += away / d * (minDist - d);
                    }
                    step += push * waves.Separation;
                }

                e.Velocity = hazards ? terrain.Steer(e.Velocity, step, ground, deltaTime) : step;
                Vector2 travel = e.Velocity + drift; // the wind's drift rides on top, like the hero's
                e.Position = hazards ? terrain.Move(e.Position, travel * deltaTime, e.Radius) : e.Position + travel * deltaTime;

                float touch = e.Radius + player.Radius;
                if ((target - e.Position).sqrMagnitude <= touch * touch) player.TakeDamage(e.ContactDamage, e.Definition.DisplayName);
            }

            if (hazards) Burn(deltaTime);
            grid.Clear();
            for (int i = 0; i < active.Count; i++) grid.Insert(active[i], active[i].Position);
        }

        /// <summary>The way this monster wants to move this frame (unit length or zero), by its behaviour.</summary>
        private Vector2 Steer(Enemy e, EnemyDefinition def, Vector2 toward, float dist, float deltaTime)
        {
            switch (def.Behaviour)
            {
                case EnemyBehaviour.Ranged:
                    e.ActionTimer -= deltaTime;
                    if (e.ActionTimer <= 0f && dist <= def.PreferredRange * 1.4f && hostile != null)
                    {
                        hostile.Fire(def.Shot, e.Position, toward, def.DisplayName);
                        e.ActionTimer = def.FireInterval;
                    }
                    // Close in, then hold the range: back off a little when the hero comes too near.
                    if (dist > def.PreferredRange) return toward;
                    return dist < def.PreferredRange * 0.6f ? -toward * 0.6f : Vector2.zero;

                case EnemyBehaviour.Lunger:
                    e.ActionTimer -= deltaTime;
                    switch (e.Lunge)
                    {
                        case LungeState.Windup:
                            e.LungeTimer -= deltaTime;
                            if (e.LungeTimer <= 0f)
                            {
                                e.Lunge = LungeState.Dash;
                                e.LungeTimer = def.LungeSeconds;
                            }
                            return Vector2.zero;
                        case LungeState.Dash:
                            e.LungeTimer -= deltaTime;
                            if (e.LungeTimer <= 0f)
                            {
                                e.Lunge = LungeState.None;
                                e.ActionTimer = def.LungeCooldown;
                            }
                            return Vector2.zero;
                        default:
                            if (e.ActionTimer <= 0f && dist <= def.LungeRange)
                            {
                                e.Lunge = LungeState.Windup;
                                e.LungeTimer = def.LungeWindup;
                                e.LungeDirection = toward;
                                return Vector2.zero;
                            }
                            return toward;
                    }

                default:
                    return toward;
            }
        }

        // Monsters standing in ash take its damage. Backwards: a death swaps the last monster into this slot, already done.
        private void Burn(float deltaTime)
        {
            float burn = terrain.Config.AshEnemyDamagePerSecond * deltaTime;
            if (burn <= 0f) return;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                Enemy e = active[i];
                if (!e.Definition.IsProp && terrain.KindAt(e.Position) == TerrainKind.Ash) Damage(e, burn, false, false, Vector2.zero);
            }
        }

        private void Render()
        {
            foreach (SpriteBatch batch in batches.Values) batch.Clear();
            foreach (RigBatch rig in rigs.Values) rig.Clear();
            shadows.Clear();
            auras?.Clear();

            Vector2 playerAt = player.Position;
            float playerX = playerAt.x;
            float propYaw = view != null ? view.Yaw : 0f; // lanterns face the camera
            for (int i = 0; i < active.Count; i++)
            {
                Enemy e = active[i];
                EnemyDefinition def = e.Definition;
                if (e.Elite && auras != null) auras.Add(e.Position, PixelGrid.DecalLayer, auras.Sheet.FrameAt(animClock), false, false, 0f, waves.EliteAuraScale * e.Scale);
                if (rigs.TryGetValue(def, out RigBatch rigBatch))
                {
                    float squash = HitReaction.SquashAt(e.HitPulse, hitSeconds, hitSquash);
                    if (e.Lunge == LungeState.Windup) squash -= LungeCrouch;
                    Vector2 facing = e.Lunge != LungeState.None ? e.LungeDirection : e.ForcedTimer > 0f ? e.ForcedVelocity : playerAt - e.Position;
                    rigBatch.Add(e.Position, def.IsProp ? propYaw : RigPose.YawToward(facing), animClock + e.AnimOffset, 1f,
                        HitReaction.TintAt(e.HitPulse, hitSeconds, hitWhiteShare), squash, def.SpriteScale * e.Scale);
                    continue;
                }
                if (!batches.TryGetValue(def, out SpriteBatch batch) || def.Sprite == null) continue;
                int frame = def.Sprite.FrameAt(animClock + e.AnimOffset);
                bool faceLeft = playerX < e.Position.x;
                batch.Add(e.Position, PixelGrid.ActorLayer, frame, faceLeft, e.HitPulse > 0f, 0f, def.SpriteScale * e.Scale);
                shadows.Add(e.Position, PixelGrid.ShadowLayer, 0, false, false, 0f, def.SpriteScale * e.Scale);
            }

            auras?.Draw();
            shadows.Draw();
            foreach (SpriteBatch batch in batches.Values) batch.Draw();
            foreach (RigBatch rig in rigs.Values) rig.Draw();
        }

        private void Kill(Enemy enemy)
        {
            EnemyDefinition def = enemy.Definition;
            Vector2 at = enemy.Position;
            if (!def.IsProp)
            {
                pickups.DropXp(at, enemy.XpDrop);
                session.AddKill(); // a lantern broken is not a kill
            }
            OnEnemyKilled?.Invoke(enemy);
            Release(enemy);

            // After the parent is gone, so its slot is free for a child.
            for (int s = 0; s < def.SplitCount; s++)
            {
                float angle = 360f * s / def.SplitCount + (float)(session.Random.NextDouble() * 40.0);
                Spawn(def.SplitInto, at + GroundPlane.Direction(angle) * SplitScatter);
            }
            if (def.DeathBlastRadius > 0f && def.DeathBlastDamage > 0f && telegraphs != null)
                telegraphs.Strike(at, def.DeathBlastRadius, def.DeathBlastDelay, def.DeathBlastDamage, def.DeathBlastVfx, null, null, false,
                    def.DisplayName + " blast");
        }

        // The farthest ordinary (not boss, not elite) enemy leaves the field to make room for a forced spawn.
        private bool MakeRoom()
        {
            Enemy farthest = null;
            float best = -1f;
            Vector2 at = player.Position;
            for (int i = 0; i < active.Count; i++)
            {
                Enemy e = active[i];
                if (e.Definition.IsBoss || e.Elite || e.Definition.IsProp) continue;
                float sq = (e.Position - at).sqrMagnitude;
                if (sq > best)
                {
                    best = sq;
                    farthest = e;
                }
            }
            if (farthest == null) return false;
            Release(farthest);
            return true;
        }

        /// <summary>
        /// Takes an enemy off the field with no death: no drop, no kill, no event (a lantern the hero left far behind).
        /// </summary>
        public void Remove(Enemy enemy)
        {
            if (enemy != null && enemy.Alive) Release(enemy);
        }

        // Swap-remove: O(1). Nothing iterates the active list while projectiles hit.
        private void Release(Enemy enemy)
        {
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

        // Dawn (GDD: End of run and endless mode): every monster turns to ash where it stands and leaves its XP, which flies
        // to the hero for the harvest. Not kills: no Break points, no chests. Lanterns stand.
        private void AshAll()
        {
            VfxCue ash = session.Config.Endless != null ? session.Config.Endless.AshVfx : null;
            int ashed = 0;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                Enemy e = active[i];
                if (e.Definition.IsProp) continue;
                pickups.DropXp(e.Position, e.XpDrop);
                vfx?.Play(ash, e.Position, 0f);
                Release(e);
                ashed++;
            }
            pickups.MagnetizeAll();
            Debug.Log($"[Hordebreak] Dawn: {ashed} monsters turned to ash.");
            OnAshed?.Invoke(ashed);
        }

        private void EnsureBatch(EnemyDefinition definition)
        {
            if (definition == null || batches.ContainsKey(definition) || rigs.ContainsKey(definition)) return;
            if (definition.Rig != null) rigs.Add(definition, new RigBatch(definition.Rig, waves.MaxAliveEnemies, silhouette: definition.IsBoss));
            else batches.Add(definition, new SpriteBatch(definition.Sprite, waves.MaxAliveEnemies));
            MaxRadius = Mathf.Max(MaxRadius, definition.Radius * (definition.IsBoss ? 1f : waves.EliteScale));
        }
    }
}
