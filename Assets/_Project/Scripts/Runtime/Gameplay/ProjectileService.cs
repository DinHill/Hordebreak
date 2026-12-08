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
        public int HitsLeft;
        public readonly List<Enemy> AlreadyHit = new List<Enemy>(MaxTrackedHits);
    }

    /// <summary>
    /// Every projectile in one loop: flies, hits enemies through the enemy grid (each enemy once),
    /// passes through as many as its pierce allows, and expires. Pooled and drawn with instancing.
    /// </summary>
    public sealed class ProjectileService : MonoBehaviour, IGameService, ITickService
    {
        private const float FlightHeight = 0.6f;

        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartProjectiles;
        [SerializeField] private int tickPriority = ServicePriorities.TickProjectiles;

        private GameSession session;
        private EnemyService enemies;
        private int capacity;

        private readonly List<Projectile> active = new List<Projectile>(512);
        private readonly List<Enemy> hits = new List<Enemy>(32);
        private readonly Dictionary<WeaponDefinition, InstancedBatch> batches = new Dictionary<WeaponDefinition, InstancedBatch>();
        private ObjectPool<Projectile> pool;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;
        public int ActiveCount => active.Count;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            enemies = services.Get<EnemyService>();
            capacity = session.Config.MaxProjectiles;
            pool = new ObjectPool<Projectile>(() => new Projectile(), null, p => { p.Weapon = null; p.AlreadyHit.Clear(); },
                null, false, capacity, capacity);
            PoolPrewarm.Fill(pool, capacity);
        }

        /// <summary>Makes the batch for a weapon's projectiles. Call when a weapon is equipped, not mid-shot.</summary>
        public void Register(WeaponDefinition weapon)
        {
            if (weapon != null && !batches.ContainsKey(weapon))
                batches.Add(weapon, new InstancedBatch(weapon.Mesh, weapon.Material, capacity));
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
            p.HitsLeft = 1 + Mathf.Max(0, pierce);
            p.AlreadyHit.Clear();
            active.Add(p);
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
                p.Position += p.Velocity * deltaTime;

                enemies.QueryNear(p.Position, p.Radius + pad, hits);
                for (int h = 0; h < hits.Count && p.HitsLeft > 0; h++)
                {
                    Enemy e = hits[h];
                    if (!e.Alive || p.AlreadyHit.Contains(e)) continue;
                    float reach = p.Radius + e.Definition.Radius;
                    if ((e.Position - p.Position).sqrMagnitude > reach * reach) continue;

                    if (p.AlreadyHit.Count < Projectile.MaxTrackedHits) p.AlreadyHit.Add(e);
                    enemies.Damage(e, p.Damage);
                    p.HitsLeft--;
                }

                if (p.LifeLeft <= 0f || p.HitsLeft <= 0) Remove(i);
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
            foreach (InstancedBatch batch in batches.Values) batch.Clear();
            for (int i = 0; i < active.Count; i++)
            {
                Projectile p = active[i];
                if (!batches.TryGetValue(p.Weapon, out InstancedBatch batch)) continue;
                batch.Add(Matrix4x4.TRS(GroundPlane.ToWorld(p.Position, FlightHeight), GroundPlane.Facing(p.Velocity), p.Weapon.Scale));
            }
            foreach (InstancedBatch batch in batches.Values) batch.Draw();
        }
    }
}
