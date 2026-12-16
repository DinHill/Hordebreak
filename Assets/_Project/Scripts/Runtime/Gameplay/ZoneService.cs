using System.Collections.Generic;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;
using UnityEngine.Pool;

namespace Hordebreak.Gameplay
{
    /// <summary>One damaging area on the ground: plain data run by <see cref="ZoneService"/>.</summary>
    public sealed class Zone
    {
        public WeaponDefinition Weapon;
        public Vector2 Position;
        /// <summary>Moves with the player (an aura) instead of staying where it was left (a cloud).</summary>
        public bool FollowPlayer;
        public float Radius;
        public float Damage;
        public float TickInterval;
        public float TickTimer;
        public float LifeLeft;
        /// <summary>Seconds alive: drives the sprite's animation and the model's turn and swell.</summary>
        public float Age;
    }

    /// <summary>
    /// Every damaging area in one loop: auras that follow the player and clouds left on the ground. Each hurts every
    /// enemy inside it on its tick interval until it expires (an aura lives until the run ends). Pooled, and drawn sized
    /// to the area as a looping pixel art sheet (a rune circle of light on the ground, a billowing cloud over its pool of
    /// gas lying flat, the sheet's <see cref="SpriteSheet.GroundSheet"/>) and, if the
    /// weapon has one, a voxel model turning and swelling with it. Design: design/game-brief.md, "Weapons".
    /// <code>
    /// zones.Spawn(weapon, enemy.Position, false, damage, weapon.ZoneTickInterval, weapon.ZoneDuration);
    /// if (!zones.Refresh(aura, damage, interval)) zones.Spawn(aura, player.Position, true, damage, interval, float.PositiveInfinity);
    /// </code>
    /// </summary>
    public sealed class ZoneService : MonoBehaviour, IGameService, ITickService
    {
        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartZones;
        [SerializeField] private int tickPriority = ServicePriorities.TickZones;

        private GameSession session;
        private EnemyService enemies;
        private PlayerService player;
        private CameraFollow view;
        private int capacity;

        private readonly List<Zone> active = new List<Zone>(64);
        private readonly Dictionary<WeaponDefinition, InstancedBatch> batches = new Dictionary<WeaponDefinition, InstancedBatch>();
        private readonly Dictionary<WeaponDefinition, SpriteBatch> spriteBatches = new Dictionary<WeaponDefinition, SpriteBatch>();
        /// <summary>The floors of standing zone sheets (the poison cloud's pool), lying flat under them.</summary>
        private readonly Dictionary<WeaponDefinition, SpriteBatch> groundBatches = new Dictionary<WeaponDefinition, SpriteBatch>();
        private ObjectPool<Zone> pool;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        /// <summary>Zones alive now.</summary>
        public int ActiveCount => active.Count;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            enemies = services.Get<EnemyService>();
            player = services.Get<PlayerService>();
            services.TryGet(out view);
            capacity = session.Config.MaxZones;
            active.Clear();
            batches.Clear();
            spriteBatches.Clear();
            groundBatches.Clear();
            pool = new ObjectPool<Zone>(() => new Zone(), null, z => z.Weapon = null, null, false, capacity, capacity);
            PoolPrewarm.Fill(pool, capacity);

            // Every zone weapon the run can grant gets its batch now, so equipping one mid-run allocates nothing.
            foreach (WeaponDefinition weapon in RunEnemies.Weapons(session.Config)) Register(weapon);
        }

        /// <summary>
        /// Leaves a zone, <paramref name="radius"/> across (the weapon's area when negative). Returns false when every
        /// pooled zone is in use.
        /// </summary>
        public bool Spawn(WeaponDefinition weapon, Vector2 position, bool followPlayer, float damage, float tickInterval,
            float duration, float radius = -1f)
        {
            if (weapon == null || active.Count >= capacity) return false;
            Zone z = pool.Get();
            z.Weapon = weapon;
            z.Position = position;
            z.FollowPlayer = followPlayer;
            z.Radius = radius >= 0f ? radius : weapon.AreaRadius;
            z.Damage = damage;
            z.TickInterval = tickInterval;
            z.TickTimer = 0f; // Hurts as soon as it lands.
            z.LifeLeft = duration;
            z.Age = 0f;
            active.Add(z);
            return true;
        }

        /// <summary>
        /// Updates the damage and tick interval of the weapon's zone that follows the player (an aura), so upgrades
        /// taken since apply. Returns false if it has none yet.
        /// </summary>
        public bool Refresh(WeaponDefinition weapon, float damage, float tickInterval, float radius = -1f)
        {
            for (int i = 0; i < active.Count; i++)
            {
                Zone z = active[i];
                if (z.Weapon != weapon || !z.FollowPlayer) continue;
                z.Damage = damage;
                z.TickInterval = tickInterval;
                z.Radius = radius >= 0f ? radius : weapon.AreaRadius;
                return true;
            }
            return false;
        }

        public void Tick(float deltaTime)
        {
            if (session.IsRunning) Simulate(deltaTime);
            Render();
        }

        /// <summary>Removes every zone of <paramref name="weapon"/> (a weapon evolved into another).</summary>
        public void RemoveAll(WeaponDefinition weapon)
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                if (active[i].Weapon == weapon) Remove(i);
            }
        }

        /// <summary>Makes a zone weapon's batches. Initialize registers every weapon the run can grant.</summary>
        public void Register(WeaponDefinition weapon)
        {
            if (weapon == null || !weapon.UsesZones || batches.ContainsKey(weapon) || spriteBatches.ContainsKey(weapon)) return;
            VoxelModel model = weapon.ZoneModel;
            // The player's zones: the effect opacity option fades them.
            if (model != null)
            {
                var batch = new InstancedBatch(model.Mesh, model.Material, capacity, model.CastsShadow);
                batch.MarkAsEffect();
                batches.Add(weapon, batch);
            }
            if (weapon.ZoneSprite != null)
            {
                var sprites = new SpriteBatch(weapon.ZoneSprite, capacity);
                sprites.MarkAsEffect();
                spriteBatches.Add(weapon, sprites);
                // A standing sheet's floor (drawn top-down) lies flat under it, as VfxService draws a cue's.
                if (weapon.ZoneSprite.GroundSheet != null)
                {
                    var floor = new SpriteBatch(weapon.ZoneSprite.GroundSheet, capacity);
                    floor.MarkAsEffect();
                    groundBatches.Add(weapon, floor);
                }
            }
        }

        private void Simulate(float deltaTime)
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                Zone z = active[i];
                if (z.FollowPlayer) z.Position = player.Position;
                z.Age += deltaTime;
                z.LifeLeft -= deltaTime;

                int ticks = WeaponMath.TicksDue(ref z.TickTimer, deltaTime, z.TickInterval);
                WeaponDefinition w = z.Weapon;
                for (int t = 0; t < ticks; t++)
                {
                    int hit = enemies.DamageInRadius(z.Position, z.Radius, z.Damage, w.SlowTo, w.SlowSeconds);
                    if (hit > 0 && w.HealPerHit > 0f) player.Heal(hit * w.HealPerHit);
                }

                if (z.LifeLeft <= 0f) Remove(i);
            }
        }

        private void Remove(int index)
        {
            Zone z = active[index];
            int last = active.Count - 1;
            active[index] = active[last];
            active.RemoveAt(last);
            pool.Release(z);
        }

        private void Render()
        {
            foreach (InstancedBatch batch in batches.Values) batch.Clear();
            foreach (SpriteBatch sprites in spriteBatches.Values) sprites.Clear();
            foreach (SpriteBatch floor in groundBatches.Values) floor.Clear();
            // A flat sheet drawn in perspective (the holy rune circle) lies turned to the screen, stretched along the view.
            float yaw = 0f, stretch = 1f;
            if (view != null && view.View != null)
            {
                Transform eye = view.View.transform;
                yaw = CameraRig.GroundYaw(eye.right);
                stretch = CameraRig.ViewStretch(eye.forward);
            }
            for (int i = 0; i < active.Count; i++)
            {
                Zone z = active[i];
                WeaponDefinition w = z.Weapon;
                if (spriteBatches.TryGetValue(w, out SpriteBatch sprites))
                {
                    // Ground light: under every body and shadow, over the decals; the sheet spans the zone's diameter.
                    // With a floor, the floor spans it, and the standing sheet keeps the floor's pixel scale on top.
                    SpriteSheet sheet = sprites.Sheet;
                    float scale = WeaponMath.ScaleToRadius(z.Radius, sheet.WorldWidth);
                    if (groundBatches.TryGetValue(w, out SpriteBatch floor))
                    {
                        SpriteSheet ground = floor.Sheet;
                        scale = WeaponMath.ScaleToRadius(z.Radius, ground.WorldWidth);
                        floor.Add(z.Position, PixelGrid.LightLayer, ground.FrameAt(z.Age), false, false, 0f, scale, 1f);
                    }
                    bool turned = !sprites.Upright && sheet.DrawnInPerspective;
                    sprites.Add(z.Position, PixelGrid.LightLayer, sheet.FrameAt(z.Age), false, false, turned ? yaw : 0f,
                        scale, turned ? stretch : 1f);
                }
                if (!batches.TryGetValue(w, out InstancedBatch batch)) continue;
                // The model is one unit across its radius: scale it to the zone's, swelling a little.
                float size = z.Radius * (1f + w.ZonePulse * Mathf.Sin(z.Age * w.ZonePulseRate * Mathf.PI * 2f));
                batch.Add(Matrix4x4.TRS(GroundPlane.ToWorld(z.Position, 0f), Quaternion.Euler(0f, z.Age * w.ZoneSpin, 0f),
                    new Vector3(size, size, size)));
            }
            foreach (InstancedBatch batch in batches.Values) batch.Draw();
            foreach (SpriteBatch floor in groundBatches.Values) floor.Draw();   // the floors first, under the standing sheets
            foreach (SpriteBatch sprites in spriteBatches.Values) sprites.Draw();
        }
    }
}
