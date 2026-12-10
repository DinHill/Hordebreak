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

        public WeaponDefinition Weapon;
        public Vector2 Position;
        public Vector2 Velocity;
        public float Damage;
        public float Radius;
        public float LifeLeft;
        /// <summary>Seconds in flight: drives the model's spin.</summary>
        public float Age;
        public int HitsLeft;
        /// <summary>Orbit pattern: degrees round the player now.</summary>
        public float OrbitAngle;
        /// <summary>Seconds until enemies already hit can be hit again (weapons with a rehit interval).</summary>
        public float RehitTimer;
        public readonly List<Enemy> AlreadyHit = new List<Enemy>(MaxTrackedHits);
    }

    /// <summary>
    /// Every projectile in one loop: flies straight, homes on the nearest enemy, or circles the player (orbit); hits
    /// enemies through the enemy grid (each enemy once, or again after the weapon's rehit interval), blasts an area when
    /// the weapon has one, passes through as many as its pierce allows, and expires. Pooled, and drawn as instanced pixel
    /// voxel models turned to their flight direction. Design: design/game-brief.md, "Weapons".
    /// </summary>
    public sealed class ProjectileService : MonoBehaviour, IGameService, ITickService
    {
        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartProjectiles;
        [SerializeField] private int tickPriority = ServicePriorities.TickProjectiles;

        private GameSession session;
        private EnemyService enemies;
        private PlayerService player;
        private int capacity;

        private readonly List<Projectile> active = new List<Projectile>(512);
        private readonly List<Enemy> hits = new List<Enemy>(32);
        private readonly Dictionary<WeaponDefinition, InstancedBatch> batches = new Dictionary<WeaponDefinition, InstancedBatch>();
        private ObjectPool<Projectile> pool;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;
        public int ActiveCount => active.Count;

        /// <summary>Raised for each enemy a projectile hits, before the damage is applied.</summary>
        public event Action<Projectile, Enemy> OnHit;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            enemies = services.Get<EnemyService>();
            player = services.Get<PlayerService>();
            capacity = session.Config.MaxProjectiles;
            pool = new ObjectPool<Projectile>(() => new Projectile(), null, p => { p.Weapon = null; p.AlreadyHit.Clear(); },
                null, false, capacity, capacity);
            PoolPrewarm.Fill(pool, capacity);
        }

        /// <summary>Makes the batch for a weapon's projectiles. Call when a weapon is equipped, not mid-shot.</summary>
        public void Register(WeaponDefinition weapon)
        {
            if (weapon == null || batches.ContainsKey(weapon)) return;
            VoxelModel model = weapon.ProjectileModel;
            batches.Add(weapon, new InstancedBatch(model != null ? model.Mesh : null, model != null ? model.Material : null, capacity,
                model != null && model.CastsShadow));
        }

        /// <summary>Fires one projectile. Returns false when every pooled projectile is in flight.</summary>
        public bool Launch(WeaponDefinition weapon, Vector2 position, Vector2 velocity, float damage, int pierce)
        {
            if (weapon == null || active.Count >= capacity) return false;
            Projectile p = pool.Get();
            p.Weapon = weapon;
            p.Position = position;
            p.Velocity = velocity;
            p.Damage = damage;
            p.Radius = weapon.ProjectileRadius;
            p.LifeLeft = weapon.ProjectileLifetime;
            p.Age = 0f;
            p.HitsLeft = 1 + Mathf.Max(0, pierce);
            p.OrbitAngle = 0f;
            p.RehitTimer = weapon.RehitInterval;
            p.AlreadyHit.Clear();
            active.Add(p);
            return true;
        }

        /// <summary>
        /// Fires one projectile that circles the player, starting <paramref name="angle"/> degrees round, at the weapon's
        /// orbit radius and <paramref name="speed"/> units per second. Returns false when the pool is empty.
        /// </summary>
        public bool LaunchOrbit(WeaponDefinition weapon, float angle, float speed, float damage, int pierce)
        {
            Vector2 at = WeaponMath.OrbitPoint(player.Position, weapon.OrbitRadius, angle);
            if (!Launch(weapon, at, GroundPlane.Direction(angle + 90f) * speed, damage, pierce)) return false;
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
                    float reach = p.Radius + e.Definition.Radius;
                    if ((e.Position - p.Position).sqrMagnitude > reach * reach) continue;
                    // An enemy it cannot remember would be hit every frame: a full list waits for the rehit interval.
                    if (p.AlreadyHit.Count >= Projectile.MaxTrackedHits) break;

                    p.AlreadyHit.Add(e);
                    OnHit?.Invoke(p, e);
                    if (p.Weapon.AreaRadius > 0f)
                    {
                        enemies.DamageInRadius(p.Position, p.Weapon.AreaRadius, p.Damage);
                        p.HitsLeft = 0;
                        break;
                    }
                    enemies.Damage(e, p.Damage);
                    p.HitsLeft--;
                }

                if (p.LifeLeft <= 0f || p.HitsLeft <= 0) Remove(i);
            }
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
            p.Position += p.Velocity * deltaTime;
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
            foreach (InstancedBatch batch in batches.Values) batch.Clear();
            for (int i = 0; i < active.Count; i++)
            {
                Projectile p = active[i];
                if (!batches.TryGetValue(p.Weapon, out InstancedBatch batch)) continue;
                WeaponDefinition w = p.Weapon;
                Quaternion turn = GroundPlane.Facing(p.Velocity) * Quaternion.Euler(0f, p.Age * w.ProjectileSpin, 0f);
                float size = w.ProjectileScale;
                batch.Add(Matrix4x4.TRS(GroundPlane.ToWorld(p.Position, w.ProjectileHeight), turn, new Vector3(size, size, size)));
            }
            foreach (InstancedBatch batch in batches.Values) batch.Draw();
        }
    }
}
