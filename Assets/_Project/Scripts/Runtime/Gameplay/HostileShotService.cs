using System;
using System.Collections.Generic;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// Shots fired at the hero by ranged monsters and bosses (<see cref="HostileShot"/>): they fly straight, hurt and may
    /// slow the hero on touch, and vanish when they run out of time. Drawn instanced, their pixel art energy rolled on
    /// screen to where they fly, with an optional voxel body. A fixed pool, filled before play; past it, shots are skipped.
    /// Design: GDD, "Stages" (ranged enemies need their own pool) and "Elites and bosses".
    /// <code>hostile.Fire(definition.Shot, enemy.Position, toHero, definition.DisplayName);</code>
    /// </summary>
    public sealed class HostileShotService : MonoBehaviour, IGameService, ITickService
    {
        private const int Capacity = 256;

        private struct Shot
        {
            public HostileShot Data;
            /// <summary>What fired it, for the run log.</summary>
            public string Source;
            public Vector2 Position;
            public Vector2 Velocity;
            public float Age;
        }

        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartHostileShots;
        [SerializeField] private int tickPriority = ServicePriorities.TickHostileShots;

        private GameSession session;
        private PlayerService player;
        private CameraFollow view;
        private WeatherService weather;
        private readonly Shot[] shots = new Shot[Capacity];
        private int count;
        private readonly Dictionary<SpriteSheet, SpriteBatch> sprites = new Dictionary<SpriteSheet, SpriteBatch>();
        private readonly Dictionary<VoxelModel, InstancedBatch> models = new Dictionary<VoxelModel, InstancedBatch>();
        private readonly List<SpriteBatch> spriteList = new List<SpriteBatch>();
        private readonly List<InstancedBatch> modelList = new List<InstancedBatch>();
        private Vector3 cameraRight = Vector3.right, cameraUp = Vector3.up;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;
        public int ActiveCount => count;

        /// <summary>Raised when a volley is fired, with the shot and where from: sounds.</summary>
        public event Action<HostileShot, Vector2> OnFired;

        /// <summary>Testing only (the Editor autopilot): how many shots are in the air.</summary>
        public int ShotCount => count;

        /// <summary>Testing only: shot <paramref name="index"/>'s position (x, y) and radius (z). Example: <c>Vector3 s = hostile.ShotAt(0);</c></summary>
        public Vector3 ShotAt(int index) => new Vector3(shots[index].Position.x, shots[index].Position.y, shots[index].Data.Radius);

        /// <summary>Raised when a shot hits the hero.</summary>
        public event Action<HostileShot, Vector2> OnHitPlayer;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            player = services.Get<PlayerService>();
            services.TryGet(out view);
            services.TryGet(out weather);
            count = 0;
            foreach (EnemyDefinition enemy in RunEnemies.All(session.Config))
            {
                Register(enemy.Shot);
                foreach (BossAttack attack in enemy.Attacks) Register(attack?.Shot);
            }
        }

        /// <summary>
        /// Fires <paramref name="shot"/>'s volley from <paramref name="from"/> toward <paramref name="direction"/>, fanned
        /// across its spread (a full ring at 360). Returns how many shots flew.
        /// </summary>
        public int Fire(HostileShot shot, Vector2 from, Vector2 direction, string source = null)
        {
            if (shot == null || !shot.IsSet || direction.sqrMagnitude < 1e-8f) return 0;
            float baseAngle = GroundPlane.Angle(direction);
            int n = shot.Count;
            bool ring = shot.Spread >= 360f;
            int fired = 0;
            for (int i = 0; i < n && count < Capacity; i++)
            {
                float angle = baseAngle + (ring ? 360f * i / n : WeaponMath.FanOffset(i, n, shot.Spread));
                shots[count++] = new Shot { Data = shot, Source = source, Position = from, Velocity = GroundPlane.Direction(angle) * shot.Speed, Age = 0f };
                fired++;
            }
            if (fired > 0) OnFired?.Invoke(shot, from);
            return fired;
        }

        /// <summary>Removes every shot (a boss dies and its volley with it, the run ends).</summary>
        public void Clear() => count = 0;

        public void Tick(float deltaTime)
        {
            if (session.IsRunning) Simulate(deltaTime);
            Render();
        }

        private void Simulate(float deltaTime)
        {
            Vector2 hero = player.Position;
            Vector2 push = weather != null ? weather.ShotPush : Vector2.zero; // the wind takes the horde's shots too
            for (int i = count - 1; i >= 0; i--)
            {
                ref Shot s = ref shots[i];
                s.Age += deltaTime;
                s.Position += (s.Velocity + push) * deltaTime;
                float reach = s.Data.Radius + player.Radius;
                bool hit = (s.Position - hero).sqrMagnitude <= reach * reach;
                if (hit)
                {
                    player.TakeDamage(s.Data.Damage, s.Source);
                    if (s.Data.SlowTo < 1f) player.Slow(s.Data.SlowTo, s.Data.SlowSeconds);
                    OnHitPlayer?.Invoke(s.Data, s.Position);
                }
                if (hit || s.Age >= s.Data.Lifetime) shots[i] = shots[--count];
            }
        }

        private void Render()
        {
            if (view != null && view.View != null)
            {
                Transform eye = view.View.transform;
                cameraRight = eye.right;
                cameraUp = eye.up;
            }
            for (int i = 0; i < spriteList.Count; i++) spriteList[i].Clear();
            for (int i = 0; i < modelList.Count; i++) modelList[i].Clear();
            for (int i = 0; i < count; i++)
            {
                ref Shot s = ref shots[i];
                HostileShot d = s.Data;
                if (d.Sprite != null && sprites.TryGetValue(d.Sprite, out SpriteBatch batch))
                    batch.Add(s.Position, d.Height, d.Sprite.FrameAt(s.Age), false, false,
                        CameraRig.ScreenAngle(s.Velocity, cameraRight, cameraUp), d.SpriteScale);
                if (d.Model != null && models.TryGetValue(d.Model, out InstancedBatch body))
                    body.Add(Matrix4x4.TRS(GroundPlane.ToWorld(s.Position, d.Height), GroundPlane.Facing(s.Velocity), Vector3.one));
            }
            for (int i = 0; i < spriteList.Count; i++) spriteList[i].Draw();
            for (int i = 0; i < modelList.Count; i++) modelList[i].Draw();
        }

        private void Register(HostileShot shot)
        {
            if (shot == null) return;
            if (shot.Sprite != null && !sprites.ContainsKey(shot.Sprite))
            {
                var batch = new SpriteBatch(shot.Sprite, Capacity);
                batch.MarkAsThreat();
                sprites.Add(shot.Sprite, batch);
                spriteList.Add(batch);
            }
            if (shot.Model != null && !models.ContainsKey(shot.Model))
            {
                var batch = new InstancedBatch(shot.Model.Mesh, shot.Model.Material, Capacity, shot.Model.CastsShadow);
                batch.MarkAsThreat();
                models.Add(shot.Model, batch);
                modelList.Add(batch);
            }
        }
    }
}
