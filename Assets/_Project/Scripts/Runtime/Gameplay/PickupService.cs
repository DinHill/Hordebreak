using System;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// XP gems: dropped by dying enemies, pulled to the player once inside the pickup radius, and
    /// turned into XP on contact. Past the gem cap, new XP merges into an existing gem, so a huge
    /// horde never runs out of room. Each gem is a glowing voxel crystal that turns and bobs, all of
    /// them drawn instanced over a breathing teal-white light pool (0.1 readability: the pool, not the crystal, is what
    /// the eye finds on a busy ground). Design: design/game-brief.md, "XP and level-ups".
    /// </summary>
    public sealed class PickupService : MonoBehaviour, IGameService, ITickService
    {
        /// <summary>Golden-ratio steps spread each new gem's turn and bob over the loop.</summary>
        private const float PhaseStep = 0.618034f;
        private const float FullTurn = 360f;

        private struct Gem
        {
            public Vector2 Position;
            public int Value;
            public bool Magnetized;
            public float Phase;
        }

        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartPickups;
        [SerializeField] private int tickPriority = ServicePriorities.TickPickups;

        private GameSession session;
        private PlayerService player;
        private ProgressionService progression;
        private PickupConfig config;
        private Gem[] gems;
        private int count;
        private int mergeCursor;
        private InstancedBatch batch;
        private SpriteBatch glowBatch;
        private float animClock;
        private float nextPhase;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;
        public int GemCount => count;

        /// <summary>Where gem <paramref name="index"/> (0 to <see cref="GemCount"/> - 1) lies. Example: <c>pickups.GemPosition(0)</c>.</summary>
        public Vector2 GemPosition(int index) => gems[index].Position;

        /// <summary>Raised when the player collects a gem, with where it was and its XP.</summary>
        public event Action<Vector2, int> OnCollected;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            player = services.Get<PlayerService>();
            progression = services.Get<ProgressionService>();
            config = session.Config.Pickups;
            if (config == null) throw new InvalidOperationException("[Hordebreak] The RunConfig has no PickupConfig.");
            gems = new Gem[config.MaxGems];
            count = 0;
            VoxelModel model = config.Model;
            if (model == null) Debug.LogWarning("[Hordebreak] The PickupConfig has no gem model. Run Tools > Hordebreak > Build Survivor Content.");
            batch = new InstancedBatch(model != null ? model.Mesh : null, model != null ? model.Material : null, config.MaxGems,
                model != null && model.CastsShadow);
            glowBatch = config.Glow != null ? new SpriteBatch(config.Glow, config.MaxGems) : null;
            animClock = 0f;
        }

        /// <summary>Drops a gem worth <paramref name="value"/> XP. When full, adds the value to an existing gem.</summary>
        public void DropXp(Vector2 position, int value)
        {
            if (value <= 0) return;
            if (count < gems.Length)
            {
                nextPhase = (nextPhase + PhaseStep) % 1f;
                gems[count++] = new Gem { Position = position, Value = value, Phase = nextPhase };
                return;
            }

            mergeCursor = (mergeCursor + 1) % gems.Length;
            gems[mergeCursor].Value += value;
        }

        /// <summary>
        /// Every gem on the map flies to the hero at once: the Vacuum (GDD: "Planned pickups") and the dawn harvest.
        /// Example: <c>pickups.MagnetizeAll();</c>
        /// </summary>
        public void MagnetizeAll()
        {
            for (int i = 0; i < count; i++) gems[i].Magnetized = true;
        }

        public void Tick(float deltaTime)
        {
            if (session.IsRunning)
            {
                Simulate(deltaTime);
                animClock += deltaTime;
            }
            Render();
        }

        private void Simulate(float deltaTime)
        {
            Vector2 target = player.Position;
            float pickupSq = player.PickupRadius * player.PickupRadius;
            float collectSq = config.CollectRadius * config.CollectRadius;
            float step = config.MagnetSpeed * deltaTime;

            for (int i = count - 1; i >= 0; i--)
            {
                ref Gem gem = ref gems[i];
                Vector2 toPlayer = target - gem.Position;
                float distSq = toPlayer.sqrMagnitude;
                if (!gem.Magnetized && distSq <= pickupSq) gem.Magnetized = true;
                if (!gem.Magnetized) continue;

                if (distSq <= collectSq)
                {
                    int value = gem.Value;
                    Vector2 at = gem.Position;
                    gems[i] = gems[--count];
                    progression.AddXp(value);
                    OnCollected?.Invoke(at, value);
                    continue;
                }
                gem.Position += toPlayer.normalized * Mathf.Min(step, Mathf.Sqrt(distSq));
            }
        }

        private void Render()
        {
            batch.Clear();
            glowBatch?.Clear();
            for (int i = 0; i < count; i++)
            {
                ref Gem gem = ref gems[i];
                batch.Add(GemMatrix(gem.Position, gem.Value, gem.Phase, animClock));
                glowBatch?.Add(gem.Position, PixelGrid.DecalLayer, PickupGlow.Frame(0, animClock, config.GlowRate, gem.Phase));
            }
            glowBatch?.Draw();
            batch.Draw();
        }

        /// <summary>Where a gem draws: hovering and bobbing over its spot, turned by the clock, bigger past the big-gem value.</summary>
        private Matrix4x4 GemMatrix(Vector2 position, int value, float phase, float clock)
        {
            float bob = Mathf.Sin((clock * config.BobRate + phase) * Mathf.PI * 2f) * config.BobHeight;
            float yaw = clock * config.SpinSpeed + phase * FullTurn;
            float scale = value >= config.BigGemValue ? config.BigGemScale : 1f;
            return Matrix4x4.TRS(GroundPlane.ToWorld(position, config.HoverHeight + bob), Quaternion.Euler(0f, yaw, 0f),
                new Vector3(scale, scale, scale));
        }
    }
}
