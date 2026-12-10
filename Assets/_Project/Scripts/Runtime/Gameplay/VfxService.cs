using System.Collections.Generic;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// Every one-shot effect in the run: hit sparks, death puffs, casts, gem pickups, level-ups, the hurt burst and boss
    /// entrances, all made of voxels (<see cref="VoxelEffect"/>). It only listens: gameplay raises events (a kill, a hit, a
    /// shot) and this plays the <see cref="VfxCue"/> the data attaches to them, so no gameplay code knows effects exist.
    /// Effects live in a fixed array filled before play; each frame every piece is placed by <see cref="EffectMath"/> from
    /// its effect's seed and drawn instanced, one batch per voxel model. Past the budgets, new effects or pieces are
    /// skipped. Design: design/game-brief.md, "Look and references".
    /// </summary>
    public sealed class VfxService : MonoBehaviour, IGameService, ITickService
    {
        /// <summary>Golden-ratio steps give each effect its own seed, so two sparks bursting together still differ.</summary>
        private const int SeedStep = unchecked((int)0x9E3779B9);

        private struct Effect
        {
            public VfxCue Cue;
            public float Duration;
            public Vector2 Position;
            public float Angle;
            public float Age;
            public int Seed;
        }

        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartVfx;
        [SerializeField] private int tickPriority = ServicePriorities.TickVfx;

        private GameSession session;
        private PlayerService player;
        private CameraFollow cameraFollow;
        private VfxConfig config;
        private Effect[] effects = new Effect[0];
        private int count;
        private float clock;
        private float unscaledClock;
        private int nextSeed;

        private readonly Dictionary<VoxelModel, InstancedBatch> batches = new Dictionary<VoxelModel, InstancedBatch>();
        private readonly List<InstancedBatch> batchList = new List<InstancedBatch>(32);
        private readonly Dictionary<VoxelEffect, float> durations = new Dictionary<VoxelEffect, float>();
        private readonly Dictionary<VfxCue, float> lastPlayed = new Dictionary<VfxCue, float>();

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        /// <summary>Effects playing now.</summary>
        public int ActiveCount => count;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            player = services.Get<PlayerService>();
            services.TryGet(out cameraFollow);
            config = session.Config.Vfx;
            count = 0;
            clock = 0f;
            unscaledClock = 0f;
            batches.Clear();
            batchList.Clear();
            durations.Clear();
            lastPlayed.Clear();
            if (config == null)
            {
                Debug.LogWarning("[Hordebreak] The RunConfig has no VfxConfig: no effects this run.");
                return;
            }
            effects = new Effect[config.MaxEffects];

            // Every cue the run can play gets its batch and its interval slot now, so playing one allocates nothing.
            Register(config.LevelUp);
            Register(config.PlayerHurt);
            Register(config.GemCollected);
            RunConfig run = session.Config;
            RegisterWeapon(run.StartingWeapon);
            foreach (UpgradeDefinition upgrade in run.Upgrades)
            {
                if (upgrade != null) RegisterWeapon(upgrade.Weapon);
            }
            if (run.Waves != null)
            {
                foreach (SpawnWave wave in run.Waves.Waves)
                {
                    if (wave?.Enemy == null) continue;
                    Register(wave.Enemy.SpawnVfx);
                    Register(wave.Enemy.DeathVfx);
                }
            }

            var enemies = services.Get<EnemyService>();
            enemies.OnEnemyKilled += OnEnemyKilled;
            enemies.OnEnemySpawned += OnEnemySpawned;
            services.Get<ProjectileService>().OnHit += OnProjectileHit;
            var weapons = services.Get<WeaponService>();
            weapons.OnFired += OnWeaponFired;
            weapons.OnStrike += OnStrike;
            services.Get<PickupService>().OnCollected += OnGemCollected;
            services.Get<ProgressionService>().OnChoicesOffered += _ => Play(config.LevelUp, player.Position, 0f);
            player.OnDamaged += OnPlayerDamaged;
        }

        /// <summary>
        /// Plays <paramref name="cue"/> at <paramref name="position"/>, turned to <paramref name="angleDegrees"/> if the cue
        /// aligns. Returns false if the cue is empty, played too recently, or the budget is full.
        /// </summary>
        public bool Play(VfxCue cue, Vector2 position, float angleDegrees)
        {
            if (cue == null || cue.IsEmpty || count >= effects.Length) return false;
            if (!durations.TryGetValue(cue.Effect, out float duration)) return false; // not registered: would allocate
            float now = cue.UnscaledTime ? unscaledClock : clock;
            if (cue.MinInterval > 0f)
            {
                if (lastPlayed.TryGetValue(cue, out float last) && now - last < cue.MinInterval) return false;
                lastPlayed[cue] = now;
            }

            nextSeed = unchecked(nextSeed + SeedStep);
            effects[count++] = new Effect
            {
                Cue = cue, Duration = duration, Position = position, Angle = angleDegrees, Age = 0f, Seed = nextSeed
            };
            return true;
        }

        public void Tick(float deltaTime)
        {
            float unscaled = Time.unscaledDeltaTime;
            clock += deltaTime;
            unscaledClock += unscaled;

            for (int i = count - 1; i >= 0; i--)
            {
                ref Effect e = ref effects[i];
                e.Age += e.Cue.UnscaledTime ? unscaled : deltaTime;
                if (e.Age > e.Duration) effects[i] = effects[--count];
            }

            for (int i = 0; i < batchList.Count; i++) batchList[i].Clear();
            Vector2 playerAt = player.Position;
            for (int i = 0; i < count; i++) AddPieces(in effects[i], playerAt);
            for (int i = 0; i < batchList.Count; i++) batchList[i].Draw();
        }

        // Every visible piece of one effect into its model's batch. Indexed loops: no enumerators in the frame loop.
        private void AddPieces(in Effect e, Vector2 playerAt)
        {
            VfxCue cue = e.Cue;
            Vector3 centre = GroundPlane.ToWorld(cue.FollowPlayer ? playerAt : e.Position, 0f);
            float angle = cue.AlignToDirection ? e.Angle : 0f;
            float scale = cue.Scale;
            IReadOnlyList<VoxelEffectLayer> layers = cue.Effect.Layers;
            for (int l = 0; l < layers.Count; l++)
            {
                VoxelEffectLayer layer = layers[l];
                if (layer.Model == null || !batches.TryGetValue(layer.Model, out InstancedBatch batch)) continue;
                EffectMotion motion = layer.Motion;
                for (int p = 0; p < motion.Count; p++)
                {
                    EffectPose pose = EffectMath.Pose(motion, p, e.Seed + l, e.Age, angle);
                    if (pose.Visible) batch.Add(Matrix4x4.TRS(centre + pose.Offset * scale, pose.Rotation, pose.Scale * scale));
                }
            }
        }

        private void Register(VfxCue cue)
        {
            if (cue == null || cue.IsEmpty) return;
            if (!durations.ContainsKey(cue.Effect)) durations.Add(cue.Effect, cue.Effect.Duration);
            foreach (VoxelEffectLayer layer in cue.Effect.Layers)
            {
                VoxelModel model = layer.Model;
                if (model == null || batches.ContainsKey(model)) continue;
                var batch = new InstancedBatch(model.Mesh, model.Material, config.MaxPiecesPerModel, model.CastsShadow);
                batches.Add(model, batch);
                batchList.Add(batch);
            }
            if (cue.MinInterval > 0f && !lastPlayed.ContainsKey(cue)) lastPlayed.Add(cue, float.NegativeInfinity);
        }

        private void RegisterWeapon(WeaponDefinition weapon)
        {
            if (weapon == null) return;
            Register(weapon.CastVfx);
            Register(weapon.ImpactVfx);
        }

        private void OnEnemyKilled(Enemy enemy)
        {
            EnemyDefinition def = enemy.Definition;
            Play(def.DeathVfx, enemy.Position, 0f);
            if (def.IsBoss && cameraFollow != null) cameraFollow.Shake(config.BossShake);
        }

        private void OnEnemySpawned(Enemy enemy)
        {
            EnemyDefinition def = enemy.Definition;
            if (!def.IsBoss) return;
            Play(def.SpawnVfx, enemy.Position, 0f);
            if (cameraFollow != null) cameraFollow.Shake(config.BossShake);
        }

        private void OnProjectileHit(Projectile projectile, Enemy enemy) =>
            Play(projectile.Weapon.ImpactVfx, enemy.Position, GroundPlane.Angle(projectile.Velocity));

        private void OnWeaponFired(WeaponDefinition weapon, Vector2 origin, float angle) => Play(weapon.CastVfx, origin, angle);

        private void OnStrike(WeaponDefinition weapon, Vector2 at) => Play(weapon.ImpactVfx, at, 0f);

        private void OnGemCollected(Vector2 position, int value) => Play(config.GemCollected, player.Position, 0f);

        private void OnPlayerDamaged(float amount)
        {
            Play(config.PlayerHurt, player.Position, 0f);
            if (cameraFollow != null) cameraFollow.Shake(config.HurtShake);
        }
    }
}
