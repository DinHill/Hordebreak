using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// The stage's ground, alive (Version_0.1 map polish): plays the run's <see cref="TerrainConfig"/> effects through
    /// <see cref="VfxService"/>. The hero leaves ripples wading through water, sprays ice chips sliding on ice and burns
    /// with small flames standing in ash, at once on stepping onto it and then every step; monsters near the hero do the
    /// same, a few looked at each frame, the whole horde sharing one effect per ground kind every
    /// <c>hordeInterval</c> (<see cref="HordeFxGate"/>), so the hero's own effects are never crowded out (0.1 fix:
    /// the horde used up the effect's throttle and flooded the water with rings). Embers rise off the ash fields round the
    /// hero, and drops ring the water while it rains. Look only: nothing here changes what the ground does
    /// (TerrainService). It keeps its own random numbers, so effects never shift the run's. A stage of plain ground plays
    /// nothing.
    /// </summary>
    public sealed class TerrainFxService : MonoBehaviour, IGameService, ITickService
    {
        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartTerrainFx;
        [SerializeField] private int tickPriority = ServicePriorities.TickTerrainFx;

        [Header("Horde")]
        [Tooltip("Monsters looked at each frame, in turn through the horde: how fast their wades and burns come round.")]
        [SerializeField, Min(0)] private int monstersPerFrame = 6;
        [Tooltip("Seconds between two of the horde's effects on one ground kind, the whole horde together.")]
        [SerializeField, Min(0f)] private float hordeInterval = 0.3f;
        [Tooltip("Only monsters this close to the hero (units) wade, slide or burn: the ones on screen.")]
        [SerializeField, Min(1f)] private float hordeReach = 12f;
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
        private TerrainKind heroGround;
        private HordeFxGate hordeGate;
        private float clock;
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
            heroGround = TerrainKind.None;
            hordeGate = new HordeFxGate(hordeInterval);
            clock = 0f;
            ambientTimer = 0f;
            nextMonster = 0;
            randomState = 0x9e3779b9u;
        }

        public void Tick(float deltaTime)
        {
            if (config == null || terrain.Map == null || vfx == null || player == null || !session.IsRunning) return;

            clock += deltaTime;
            // The hero: at once on stepping onto new ground, then every step while on it.
            TerrainKind ground = terrain.KindAt(player.Position);
            stepTimer -= deltaTime;
            if (stepTimer <= 0f || ground != heroGround)
            {
                if (TouchHero(player.Position, player.Velocity, ground != heroGround)) stepTimer = config.StepInterval;
                else if (stepTimer <= 0f) stepTimer = config.StepInterval;
                heroGround = ground;
            }

            if (enemies != null) TouchHorde();

            ambientTimer -= deltaTime;
            while (ambientTimer <= 0f)
            {
                ambientTimer += config.AmbientInterval;
                Ambient();
            }
        }

        /// <summary>
        /// The hero touches the ground under it; true if an effect started. <paramref name="entering"/>: it has just stepped
        /// onto this ground, so it ripples even from a standstill, the first splash of walking in.
        /// </summary>
        private bool TouchHero(Vector2 at, Vector2 velocity, bool entering)
        {
            TerrainKind kind = terrain.KindAt(at);
            return Play(kind, at, velocity, entering || Moving(velocity));
        }

        /// <summary>A monster touches the ground under it, if the horde's share for that ground is free.</summary>
        private bool TouchMonster(Vector2 at, Vector2 velocity)
        {
            TerrainKind kind = terrain.KindAt(at);
            if (kind == TerrainKind.None || kind == TerrainKind.Cliff) return false;
            if (!Moving(velocity) && kind != TerrainKind.Ash) return false;
            if (!hordeGate.TryPass(kind, clock)) return false;
            return Play(kind, at, velocity, true);
        }

        private bool Moving(Vector2 velocity) => velocity.sqrMagnitude > movingSpeed * movingSpeed;

        private bool Play(TerrainKind kind, Vector2 at, Vector2 velocity, bool moving)
        {
            switch (kind)
            {
                case TerrainKind.Water:
                    return moving && vfx.Play(config.WadeVfx, at, 0f);
                case TerrainKind.Ice:
                    return moving && vfx.Play(config.IceSlideVfx, at, GroundPlane.Angle(velocity.sqrMagnitude > 0f ? -velocity : Vector2.down));
                case TerrainKind.Ash:
                    return vfx.Play(config.AshBurnVfx, at, 0f);
                default:
                    return false;
            }
        }

        // A few monsters a frame, in turn, only those near the hero; the horde gate keeps a big horde from flooding.
        private void TouchHorde()
        {
            var active = enemies.Active;
            int count = active.Count;
            if (count == 0) return;
            float reachSq = hordeReach * hordeReach;
            for (int i = 0; i < monstersPerFrame && i < count; i++)
            {
                nextMonster = (nextMonster + 1) % count;
                Enemy e = active[nextMonster];
                if (!e.Alive || e.Definition.IsProp || (e.Position - player.Position).sqrMagnitude > reachSq) continue;
                TouchMonster(e.Position, e.Velocity);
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
