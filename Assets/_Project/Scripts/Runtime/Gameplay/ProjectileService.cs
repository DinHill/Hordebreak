using System;
using System.Collections.Generic;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;
using UnityEngine.Pool;

namespace Hordebreak.Gameplay
{
    /// <summary>One projectile in flight: plain data moved by <see cref="ProjectileService"/>.</summary>
    public sealed class Projectile
    {
        public const int MaxTrackedHits = 16;
        /// <summary>Path samples kept for the trail, one every <see cref="PathInterval"/> seconds: about a second back.</summary>
        public const int PathCapacity = 48;
        public const float PathInterval = 0.02f;

        public WeaponDefinition Weapon;
        public Vector2 Position;
        public Vector2 Velocity;
        public float Damage;
        public float Radius;
        /// <summary>Blast radius on the first hit (0: no blast): the weapon's area times its level's.</summary>
        public float Area;
        public float LifeLeft;
        /// <summary>Seconds in flight: drives the sprite's animation and the model's spin.</summary>
        public float Age;
        public int HitsLeft;
        /// <summary>Orbit pattern: degrees round the player now.</summary>
        public float OrbitAngle;
        /// <summary>Seconds until enemies already hit can be hit again (weapons with a rehit interval).</summary>
        public float RehitTimer;
        /// <summary>Its own number: its trail's scatter and its frame phase differ from its neighbours'.</summary>
        public int Seed;
        public readonly List<Enemy> AlreadyHit = new List<Enemy>(MaxTrackedHits);
        /// <summary>Where it has been, for its trail.</summary>
        public readonly PathHistory Path = new PathHistory(PathCapacity, PathInterval);
    }

    /// <summary>
    /// Every projectile in one loop: flies straight, homes on the nearest enemy, or circles the player (orbit); hits
    /// enemies through the enemy grid (each enemy once, or again after the weapon's rehit interval), blasts an area when
    /// the weapon has one, passes through as many as its pierce allows, and expires. Pooled, and drawn instanced in two
    /// media (0.0.4 hybrid look): the energy as a pixel art sheet standing up to the camera, rolled to where it flies on
    /// screen (<see cref="CameraRig.ScreenAngle"/>); the solid body, if any, as a voxel model turned to the flight direction,
    /// cycling its frames, swelling and rolling; then the trail layers dropped along the path (<see cref="TrailMath"/>).
    /// One batch per sheet and per voxel model. Design: design/game-brief.md, "Weapons".
    /// </summary>
    public sealed class ProjectileService : MonoBehaviour, IGameService, ITickService
    {
        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartProjectiles;
        [SerializeField] private int tickPriority = ServicePriorities.TickProjectiles;

        private GameSession session;
        private EnemyService enemies;
        private PlayerService player;
        private CameraFollow view;
        private WeatherService weather;
        private int capacity;

        private readonly List<Projectile> active = new List<Projectile>(512);
        private readonly List<Enemy> hits = new List<Enemy>(32);
        private readonly Dictionary<VoxelModel, InstancedBatch> batches = new Dictionary<VoxelModel, InstancedBatch>();
        private readonly List<InstancedBatch> batchList = new List<InstancedBatch>(16);
        private readonly HashSet<WeaponDefinition> registered = new HashSet<WeaponDefinition>();
        private readonly Dictionary<SpriteSheet, SpriteBatch> spriteBatches = new Dictionary<SpriteSheet, SpriteBatch>();
        private readonly List<SpriteBatch> spriteList = new List<SpriteBatch>(8);
        // The camera's axes this frame: a sprite's roll on screen comes from them. Straight down until a camera is found.
        private Vector3 cameraRight = Vector3.right;
        private Vector3 cameraUp = Vector3.forward;
        private ObjectPool<Projectile> pool;
        private int nextSeed;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;
        public int ActiveCount => active.Count;

        /// <summary>Raised for each enemy a projectile hits, before the damage is applied.</summary>
        public event Action<Projectile, Enemy> OnHit;

        /// <summary>Raised when a projectile runs out of time before its hits are used up, just before it is released.</summary>
        public event Action<Projectile> OnExpired;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            enemies = services.Get<EnemyService>();
            player = services.Get<PlayerService>();
            services.TryGet(out view);
            services.TryGet(out weather);
            capacity = session.Config.MaxProjectiles;
            pool = new ObjectPool<Projectile>(() => new Projectile(), null, p => { p.Weapon = null; p.AlreadyHit.Clear(); },
                null, false, capacity, capacity);
            PoolPrewarm.Fill(pool, capacity);
        }

        /// <summary>Makes the batches for a weapon's projectile sprite, frames and trail. Call when a weapon is equipped, not mid-shot.</summary>
        public void Register(WeaponDefinition weapon)
        {
            if (weapon == null || !registered.Add(weapon)) return;
            SpriteSheet sheet = weapon.ProjectileSprite;
            if (sheet != null && !spriteBatches.ContainsKey(sheet))
            {
                var sprites = new SpriteBatch(sheet, capacity);
                sprites.MarkAsEffect(); // the player's shots: the effect opacity option fades them
                spriteBatches.Add(sheet, sprites);
                spriteList.Add(sprites);
            }
            for (int f = 0; f < weapon.ProjectileFrameCount; f++) AddBatch(weapon.ProjectileFrame(f), capacity);
            foreach (TrailLayer layer in weapon.Trail)
            {
                if (layer != null) AddBatch(layer.Model, capacity * Mathf.Max(1, TrailMath.PieceCount(layer.Motion)));
            }
        }

        private void AddBatch(VoxelModel model, int size)
        {
            if (model == null || batches.ContainsKey(model)) return;
            var batch = new InstancedBatch(model.Mesh, model.Material, size, model.CastsShadow);
            batch.MarkAsEffect();
            batches.Add(model, batch);
            batchList.Add(batch);
        }

        /// <summary>
        /// Fires one projectile. <paramref name="area"/> and <paramref name="lifetime"/> override the weapon's blast radius
        /// and flight time when not negative (weapon levels grow them). Returns false when every pooled projectile is in flight.
        /// </summary>
        public bool Launch(WeaponDefinition weapon, Vector2 position, Vector2 velocity, float damage, int pierce,
            float area = -1f, float lifetime = -1f)
        {
            if (weapon == null || active.Count >= capacity) return false;
            Projectile p = pool.Get();
            p.Weapon = weapon;
            p.Position = position;
            p.Velocity = velocity;
            p.Damage = damage;
            p.Radius = weapon.ProjectileRadius;
            p.Area = area >= 0f ? area : weapon.AreaRadius;
            p.LifeLeft = lifetime >= 0f ? lifetime : weapon.ProjectileLifetime;
            p.Age = 0f;
            p.HitsLeft = 1 + Mathf.Max(0, pierce);
            p.OrbitAngle = 0f;
            p.RehitTimer = weapon.RehitInterval;
            p.Seed = nextSeed = unchecked(nextSeed + 0x3C6EF35F);
            p.AlreadyHit.Clear();
            p.Path.Reset(position);
            active.Add(p);
            return true;
        }

        /// <summary>
        /// Fires one projectile that circles the player, starting <paramref name="angle"/> degrees round, at the weapon's
        /// orbit radius and <paramref name="speed"/> units per second. Returns false when the pool is empty.
        /// </summary>
        public bool LaunchOrbit(WeaponDefinition weapon, float angle, float speed, float damage, int pierce, float lifetime = -1f)
        {
            Vector2 at = WeaponMath.OrbitPoint(player.Position, weapon.OrbitRadius, angle);
            if (!Launch(weapon, at, GroundPlane.Direction(angle + 90f) * speed, damage, pierce, -1f, lifetime)) return false;
            active[active.Count - 1].OrbitAngle = angle;
            return true;
        }

        public void Tick(float deltaTime)
        {
            if (session.IsRunning) Simulate(deltaTime);
            Render();
        }

        private void Simulate(float deltaTime)
        {
            float pad = enemies.MaxRadius;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                Projectile p = active[i];
                p.LifeLeft -= deltaTime;
                p.Age += deltaTime;
                Move(p, deltaTime);
                p.Path.Record(p.Age, p.Position);

                if (p.Weapon.RehitInterval > 0f)
                {
                    p.RehitTimer -= deltaTime;
                    if (p.RehitTimer <= 0f)
                    {
                        p.AlreadyHit.Clear();
                        p.RehitTimer += p.Weapon.RehitInterval;
                    }
                }

                enemies.QueryNear(p.Position, p.Radius + pad, hits);
                for (int h = 0; h < hits.Count && p.HitsLeft > 0; h++)
                {
                    Enemy e = hits[h];
                    if (!e.Alive || p.AlreadyHit.Contains(e)) continue;
                    float reach = p.Radius + e.Radius;
                    if ((e.Position - p.Position).sqrMagnitude > reach * reach) continue;
                    // An enemy it cannot remember would be hit every frame: a full list waits for the rehit interval.
                    if (p.AlreadyHit.Count >= Projectile.MaxTrackedHits) break;

                    p.AlreadyHit.Add(e);
                    OnHit?.Invoke(p, e);
                    WeaponDefinition w = p.Weapon;
                    if (w.HealPerHit > 0f) player.Heal(w.HealPerHit);
                    if (p.Area > 0f)
                    {
                        enemies.DamageInRadius(p.Position, p.Area, p.Damage, w.SlowTo, w.SlowSeconds);
                        p.HitsLeft = 0;
                        break;
                    }
                    if (w.Slows) enemies.Slow(e, w.SlowTo, w.SlowSeconds);
                    enemies.Damage(e, p.Damage, p.Position - p.Velocity.normalized);
                    if (w.ChainShare > 0f) Chain(p, e);
                    p.HitsLeft--;
                }

                if (p.HitsLeft <= 0) Remove(i);
                else if (p.LifeLeft <= 0f)
                {
                    OnExpired?.Invoke(p);
                    Remove(i);
                }
            }
        }

        // An evolved lance arcs on from what it hit to the nearest other monster, for a share of its damage.
        private void Chain(Projectile p, Enemy from)
        {
            Enemy next = enemies.FindNearest(from.Position, p.Weapon.TargetRange, from);
            if (next == null) return;
            OnHit?.Invoke(p, next);
            enemies.Damage(next, p.Damage * p.Weapon.ChainShare, from.Position);
        }

        private void Move(Projectile p, float deltaTime)
        {
            WeaponDefinition w = p.Weapon;
            if (w.Pattern == WeaponPattern.Orbit)
            {
                float speed = p.Velocity.magnitude;
                p.OrbitAngle += WeaponMath.OrbitDegreesPerSecond(speed, w.OrbitRadius) * deltaTime;
                p.Position = WeaponMath.OrbitPoint(player.Position, w.OrbitRadius, p.OrbitAngle);
                p.Velocity = GroundPlane.Direction(p.OrbitAngle + 90f) * speed;
                return;
            }
            if (w.HomingTurnDegrees > 0f)
            {
                Enemy target = enemies.FindNearest(p.Position, w.TargetRange);
                if (target != null) p.Velocity = WeaponMath.Steer(p.Velocity, target.Position - p.Position, w.HomingTurnDegrees * deltaTime);
            }
            // The wind pushes flying shots off line; a homing one steers back (GDD: Weather system, Wind). Orbits ride the hero.
            p.Position += (p.Velocity + (weather != null ? weather.ShotPush : Vector2.zero)) * deltaTime;
        }

        /// <summary>Removes every projectile of <paramref name="weapon"/> in flight (a weapon taken out by the cheat panel).</summary>
        public void RemoveAll(WeaponDefinition weapon)
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                if (active[i].Weapon == weapon) Remove(i);
            }
        }

        private void Remove(int index)
        {
            Projectile p = active[index];
            int last = active.Count - 1;
            active[index] = active[last];
            active.RemoveAt(last);
            pool.Release(p);
        }

        private void Render()
        {
            if (view != null && view.View != null)
            {
                Transform eye = view.View.transform;
                cameraRight = eye.right;
                cameraUp = eye.up;
            }
            for (int i = 0; i < batchList.Count; i++) batchList[i].Clear();
            for (int i = 0; i < spriteList.Count; i++) spriteList[i].Clear();
            for (int i = 0; i < active.Count; i++) AddProjectile(active[i]);
            for (int i = 0; i < batchList.Count; i++) batchList[i].Draw();
            for (int i = 0; i < spriteList.Count; i++) spriteList[i].Draw();
        }

        // The projectile's sprite, its body's current frame, swelling and rolling, then its trail pieces. Indexed loops:
        // no enumerators.
        private void AddProjectile(Projectile p)
        {
            WeaponDefinition w = p.Weapon;
            float phase = (p.Seed & 0xFFFF) / 65536f;              // so a volley's projectiles don't swell and flicker in step
            SpriteSheet sheet = w.ProjectileSprite;
            if (sheet != null && spriteBatches.TryGetValue(sheet, out SpriteBatch sprites))
            {
                float roll = CameraRig.ScreenAngle(p.Velocity, cameraRight, cameraUp);
                sprites.Add(p.Position, w.ProjectileHeight, sheet.FrameAt(p.Age + phase * sheet.Duration), false, false, roll,
                    w.ProjectileSpriteScale);
            }

            int frame = Mathf.FloorToInt(p.Age * w.ProjectileFrameRate + phase * w.ProjectileFrameCount);
            VoxelModel model = w.ProjectileFrame(frame);
            if (model != null && batches.TryGetValue(model, out InstancedBatch batch))
            {
                Quaternion turn = GroundPlane.Facing(p.Velocity) * Quaternion.Euler(0f, p.Age * w.ProjectileSpin, p.Age * w.ProjectileRoll);
                float size = w.ProjectileScale * (1f + w.ProjectilePulse * Mathf.Sin((p.Age * w.ProjectilePulseRate + phase) * Mathf.PI * 2f));
                // a model stands on its base: lowered by half its height, its middle flies level with the sprite (0.1)
                float lift = w.ProjectileHeight - model.Height * 0.5f * size;
                batch.Add(Matrix4x4.TRS(GroundPlane.ToWorld(p.Position, lift), turn, new Vector3(size, size, size)));
            }

            IReadOnlyList<TrailLayer> trail = w.Trail;
            for (int l = 0; l < trail.Count; l++)
            {
                TrailLayer layer = trail[l];
                if (layer?.Model == null || !batches.TryGetValue(layer.Model, out InstancedBatch pieces)) continue;
                TrailMotion motion = layer.Motion;
                int count = TrailMath.PieceCount(motion);
                int seed = p.Seed + l * 7919;
                for (int k = 0; k < count; k++)
                {
                    TrailPose pose = TrailMath.Pose(motion, k, p.Age, seed);
                    if (!pose.Visible || pose.Size <= 0f) continue;
                    Vector3 at = GroundPlane.ToWorld(p.Path.Sample(pose.DropAge), 0f) + pose.Offset;
                    pieces.Add(Matrix4x4.TRS(at, pose.Rotation, new Vector3(pose.Size, pose.Size, pose.Size)));
                }
            }
        }
    }
}
