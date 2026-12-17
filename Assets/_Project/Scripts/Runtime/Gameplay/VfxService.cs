using System.Collections.Generic;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// Every one-shot effect in the run: hit sparks, death puffs, casts, gem pickups, level-ups, the hurt burst and boss
    /// entrances. Each is a pixel art sheet for the energy (a flash, a blast, a bolt from the sky), standing up to the
    /// camera or lying on the ground, plus voxel pieces for the solid bits flying in 3D (<see cref="VoxelEffect"/>): the
    /// 0.0.4 hybrid look. It only listens: gameplay raises events (a kill, a hit, a shot) and this plays the
    /// <see cref="VfxCue"/> the data attaches to them, so no gameplay code knows effects exist. Effects live in a fixed
    /// array filled before play; each frame the sheet shows its frame and every piece is placed by <see cref="EffectMath"/>
    /// from its effect's seed, drawn instanced, one batch per sheet and per voxel model. Past the budgets, new effects or
    /// pieces are skipped. Design: design/game-brief.md, "Look and references".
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
        private readonly Dictionary<SpriteSheet, SpriteBatch> spriteBatches = new Dictionary<SpriteSheet, SpriteBatch>();
        private readonly List<SpriteBatch> spriteList = new List<SpriteBatch>(32);
        private readonly Dictionary<VfxCue, float> durations = new Dictionary<VfxCue, float>();
        // The camera's axes this frame: an upright sheet aligned to a direction rolls to it on screen.
        private Vector3 cameraRight = Vector3.right;
        private Vector3 cameraUp = Vector3.forward;
        private float groundYaw;
        private float viewStretch = 1f;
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
            spriteBatches.Clear();
            spriteList.Clear();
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
            foreach (WeaponDefinition weapon in RunEnemies.Weapons(run)) RegisterWeapon(weapon);
            foreach (EnemyDefinition enemy in RunEnemies.All(run))
            {
                Register(enemy.SpawnVfx);
                Register(enemy.DeathVfx);
                Register(enemy.DeathBlastVfx);
                foreach (BossAttack attack in enemy.Attacks) Register(attack?.LandVfx);
            }
            if (run.Waves != null) Register(run.Waves.EliteDeathVfx);
            if (run.Chests != null)
            {
                Register(run.Chests.OpenVfx);
                Register(run.Chests.EvolveVfx);
            }
            Register(run.Terrain != null ? run.Terrain.BoneFall?.LandVfx : null);
            if (run.Terrain != null) // the ground's own life (TerrainFxService)
            {
                Register(run.Terrain.WadeVfx);
                Register(run.Terrain.RainRingVfx);
                Register(run.Terrain.IceSlideVfx);
                Register(run.Terrain.AshBurnVfx);
                Register(run.Terrain.AshEmberVfx);
            }
            if (run.Break != null) Register(run.Break.BurstVfx);
            if (run.Weather != null) Register(run.Weather.EmberLandVfx); // the ash storm's ember landing
            if (run.Endless != null)
            {
                Register(run.Endless.AshVfx);
                Register(run.Endless.SextonArriveVfx);
            }
            if (run.Lanterns != null) Register(run.Lanterns.VacuumVfx);

            var enemies = services.Get<EnemyService>();
            enemies.OnEnemyKilled += OnEnemyKilled;
            enemies.OnEnemySpawned += OnEnemySpawned;
            var projectiles = services.Get<ProjectileService>();
            projectiles.OnHit += OnProjectileHit;
            projectiles.OnExpired += OnProjectileExpired;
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
            if (!durations.TryGetValue(cue, out float duration)) return false; // not registered: would allocate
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

            if (cameraFollow != null && cameraFollow.View != null)
            {
                Transform eye = cameraFollow.View.transform;
                cameraRight = eye.right;
                cameraUp = eye.up;
                groundYaw = CameraRig.GroundYaw(eye.right);
                viewStretch = CameraRig.ViewStretch(eye.forward);
            }
            for (int i = 0; i < batchList.Count; i++) batchList[i].Clear();
            for (int i = 0; i < spriteList.Count; i++) spriteList[i].Clear();
            Vector2 playerAt = player.Position;
            for (int i = 0; i < count; i++)
            {
                AddSheet(in effects[i], playerAt);
                AddPieces(in effects[i], playerAt);
            }
            for (int i = 0; i < batchList.Count; i++) batchList[i].Draw();
            for (int i = 0; i < spriteList.Count; i++) spriteList[i].Draw();
        }

        // The effect's sheet on its current frame, until it has played once. Upright sheets stand a little above the
        // ground and roll on screen to the effect's direction; flat ones lie on the ground and turn there. A standing
        // sheet's ground sheet (its floor, drawn top-down) lies flat under it on the same clock.
        private void AddSheet(in Effect e, Vector2 playerAt)
        {
            VfxCue cue = e.Cue;
            SpriteSheet sheet = cue.Sheet;
            if (sheet == null) return;
            Vector2 at = cue.FollowPlayer ? playerAt : e.Position;
            SpriteSheet ground = sheet.GroundSheet;
            if (ground != null && !ground.IsFinished(e.Age) && spriteBatches.TryGetValue(ground, out SpriteBatch floor))
                floor.Add(at, PixelGrid.LightLayer, ground.FrameAt(e.Age), false, false, 0f, cue.SheetScale, 1f);
            if (sheet.IsFinished(e.Age) || !spriteBatches.TryGetValue(sheet, out SpriteBatch sprites)) return;
            float angle = 0f;
            if (cue.AlignToDirection)
                angle = sprites.Upright ? CameraRig.ScreenAngle(GroundPlane.Direction(e.Angle), cameraRight, cameraUp) : e.Angle;
            float height = sprites.Upright ? PixelGrid.VfxLayer : PixelGrid.LightLayer;
            float stretch = 1f;
            if (!sprites.Upright && sheet.DrawnInPerspective)
            {
                angle = groundYaw;   // drawn for the screen: turned to it, and stretched along the view to look as drawn
                stretch = viewStretch;
            }
            sprites.Add(at, height, sheet.FrameAt(e.Age), false, false, angle, cue.SheetScale, stretch);
        }

        // Every visible piece of one effect into its model's batch. Indexed loops: no enumerators in the frame loop.
        private void AddPieces(in Effect e, Vector2 playerAt)
        {
            VfxCue cue = e.Cue;
            if (cue.Effect == null) return;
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

        /// <summary>Makes a cue's batch and interval slot. Services with cues of their own register them in Initialize.</summary>
        public void Register(VfxCue cue)
        {
            if (cue == null || cue.IsEmpty) return;
            if (!durations.ContainsKey(cue)) durations.Add(cue, cue.Duration);
            SpriteSheet sheet = cue.Sheet;
            if (sheet != null && !spriteBatches.ContainsKey(sheet))
            {
                var sprites = new SpriteBatch(sheet, effects.Length);
                sprites.MarkAsEffect();
                spriteBatches.Add(sheet, sprites);
                spriteList.Add(sprites);
            }
            SpriteSheet ground = sheet != null ? sheet.GroundSheet : null;
            if (ground != null && !spriteBatches.ContainsKey(ground))
            {
                var floor = new SpriteBatch(ground, effects.Length);
                floor.MarkAsEffect();
                spriteBatches.Add(ground, floor);
                spriteList.Insert(0, floor);   // drawn first: the floor under the standing sheets
            }
            if (cue.Effect != null)
            {
                foreach (VoxelEffectLayer layer in cue.Effect.Layers)
                {
                    VoxelModel model = layer.Model;
                    if (model == null || batches.ContainsKey(model)) continue;
                    var batch = new InstancedBatch(model.Mesh, model.Material, config.MaxPiecesPerModel, model.CastsShadow);
                    batch.MarkAsEffect();
                    batches.Add(model, batch);
                    batchList.Add(batch);
                }
            }
            if (cue.MinInterval > 0f && !lastPlayed.ContainsKey(cue)) lastPlayed.Add(cue, float.NegativeInfinity);
        }

        private void RegisterWeapon(WeaponDefinition weapon)
        {
            if (weapon == null) return;
            Register(weapon.CastVfx);
            Register(weapon.ImpactVfx);
            Register(weapon.ExpireVfx);
        }

        private void OnEnemyKilled(Enemy enemy)
        {
            EnemyDefinition def = enemy.Definition;
            Play(def.DeathVfx, enemy.Position, 0f);
            if (enemy.Elite && session.Config.Waves != null) Play(session.Config.Waves.EliteDeathVfx, enemy.Position, 0f);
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

        private void OnProjectileExpired(Projectile projectile) =>
            Play(projectile.Weapon.ExpireVfx, projectile.Position, GroundPlane.Angle(projectile.Velocity));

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
