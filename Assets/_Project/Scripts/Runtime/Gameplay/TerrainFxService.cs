using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// The stage's ground, alive (Version_0.1 map polish): plays the run's <see cref="TerrainConfig"/> effects through
    /// <see cref="VfxService"/>. The hero leaves ripples wading through water, sprays ice chips sliding on ice and burns
    /// with small flames standing in ash; a few monsters each frame do the same; embers rise off the ash fields round the
    /// hero, and drops ring the water while it rains. Look only: nothing here changes what the ground does (TerrainService).
    /// It keeps its own random numbers, so effects never shift the run's. A stage of plain ground plays nothing.
    /// </summary>
    public sealed class TerrainFxService : MonoBehaviour, IGameService, ITickService
    {
        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartTerrainFx;
        [SerializeField] private int tickPriority = ServicePriorities.TickTerrainFx;

        [Header("Horde")]
        [Tooltip("Monsters looked at each frame, in turn through the horde: how fast their wades and burns come round.")]
        [SerializeField, Min(0)] private int monstersPerFrame = 6;
        [Tooltip("A body moving slower than this (units per second) leaves no ripple and sprays no ice.")]
        [SerializeField, Min(0f)] private float movingSpeed = 0.6f;
        [Tooltip("Rain must be at least this strong (0 to 1) for drops to ring the water.")]
        [SerializeField, Range(0f, 1f)] private float rainRingFloor = 0.2f;

        private GameSession session;
        private TerrainService terrain;
        private PlayerService player;
        private EnemyService enemies;
        private WeatherService weather;
        private VfxService vfx;
        private TerrainConfig config;
        private float stepTimer;
        private float ambientTimer;
        private int nextMonster;
        private uint randomState;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            services.TryGet(out terrain);
            services.TryGet(out player);
            services.TryGet(out enemies);
            services.TryGet(out weather);
            services.TryGet(out vfx);
            config = terrain != null ? terrain.Config : null;
            stepTimer = 0f;
            ambientTimer = 0f;
            nextMonster = 0;
            randomState = 0x9e3779b9u;
        }

        public void Tick(float deltaTime)
        {
            if (config == null || terrain.Map == null || vfx == null || player == null || !session.IsRunning) return;

            stepTimer -= deltaTime;
            if (stepTimer <= 0f)
            {
                stepTimer = config.StepInterval;
                Touch(player.Position, player.Velocity);
            }

            if (enemies != null) TouchHorde();

            ambientTimer -= deltaTime;
            while (ambientTimer <= 0f)
            {
                ambientTimer += config.AmbientInterval;
                Ambient();
            }
        }

        /// <summary>A body at <paramref name="at"/> moving at <paramref name="velocity"/> touches the ground under it.</summary>
        private void Touch(Vector2 at, Vector2 velocity)
        {
            bool moving = velocity.sqrMagnitude > movingSpeed * movingSpeed;
            switch (terrain.KindAt(at))
            {
                case TerrainKind.Water:
                    if (moving) vfx.Play(config.WadeVfx, at, 0f);
                    break;
                case TerrainKind.Ice:
                    if (moving) vfx.Play(config.IceSlideVfx, at, GroundPlane.Angle(-velocity));
                    break;
                case TerrainKind.Ash:
                    vfx.Play(config.AshBurnVfx, at, 0f);
                    break;
            }
        }

        // A few monsters a frame, in turn; each cue's own minimum interval keeps a big horde from flooding the effects.
        private void TouchHorde()
        {
            var active = enemies.Active;
            int count = active.Count;
            if (count == 0) return;
            for (int i = 0; i < monstersPerFrame && i < count; i++)
            {
                nextMonster = (nextMonster + 1) % count;
                Enemy e = active[nextMonster];
                if (e.Alive && !e.Definition.IsProp) Touch(e.Position, e.Velocity);
            }
        }

        // One try a beat at a spot round the hero: an ember if it is ash, a rain ring if it is water in the rain.
        private void Ambient()
        {
            float angle = NextUnit() * Mathf.PI * 2f;
            float reach = Mathf.Sqrt(NextUnit()) * config.AmbientRadius; // even over the disc, not bunched at the hero
            Vector2 at = player.Position + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * reach;
            switch (terrain.KindAt(at))
            {
                case TerrainKind.Ash:
                    vfx.Play(config.AshEmberVfx, at, 0f);
                    break;
                case TerrainKind.Water:
                    if (Raining) vfx.Play(config.RainRingVfx, at, 0f);
                    break;
            }
        }

        private bool Raining => weather != null && weather.Kind == WeatherKind.Rain && weather.Now.Intensity >= rainRingFloor;

        // xorshift32, 0..1: the effects' own numbers, apart from the run's.
        private float NextUnit()
        {
            randomState ^= randomState << 13;
            randomState ^= randomState >> 17;
            randomState ^= randomState << 5;
            return (randomState & 0xffffff) / (float)0x1000000;
        }
    }
}
