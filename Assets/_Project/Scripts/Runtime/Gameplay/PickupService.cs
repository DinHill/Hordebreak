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
    /// horde never runs out of room. Design: design/game-brief.md, "XP and level-ups".
    /// </summary>
    public sealed class PickupService : MonoBehaviour, IGameService, ITickService
    {
        /// <summary>Golden-ratio steps spread each new gem's sparkle over the loop.</summary>
        private const float PhaseStep = 0.618034f;
        private const float BigGemScale = 2f;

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
        private SpriteBatch batch;
        private float animClock;
        private float nextPhase;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;
        public int GemCount => count;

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
            batch = new SpriteBatch(config.Sprite, config.MaxGems);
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
            float pickupSq = player.Stats.PickupRadius * player.Stats.PickupRadius;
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
            SpriteSheet sheet = batch.Sheet;
            if (sheet == null) return;
            float loop = Mathf.Max(0.01f, sheet.Duration);
            for (int i = 0; i < count; i++)
            {
                ref Gem gem = ref gems[i];
                int frame = sheet.FrameAt(animClock + gem.Phase * loop);
                float scale = gem.Value >= config.BigGemValue ? BigGemScale : 1f;
                batch.Add(gem.Position, PixelGrid.SortHeight(PixelGrid.ActorLayer, gem.Position.y), frame, false, false, 0f, scale);
            }
            batch.Draw();
        }
    }
}
