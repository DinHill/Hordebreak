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
        private const float GemHeight = 0.4f;
        private const float SpinDegreesPerSecond = 90f;

        private struct Gem
        {
            public Vector2 Position;
            public int Value;
            public bool Magnetized;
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

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;
        public int GemCount => count;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            player = services.Get<PlayerService>();
            progression = services.Get<ProgressionService>();
            config = session.Config.Pickups;
            if (config == null) throw new System.InvalidOperationException("[Hordebreak] The RunConfig has no PickupConfig.");
            gems = new Gem[config.MaxGems];
            count = 0;
            batch = new InstancedBatch(config.Mesh, config.Material, config.MaxGems);
        }

        /// <summary>Drops a gem worth <paramref name="value"/> XP. When full, adds the value to an existing gem.</summary>
        public void DropXp(Vector2 position, int value)
        {
            if (value <= 0) return;
            if (count < gems.Length)
            {
                gems[count++] = new Gem { Position = position, Value = value };
                return;
            }

            mergeCursor = (mergeCursor + 1) % gems.Length;
            gems[mergeCursor].Value += value;
        }

        public void Tick(float deltaTime)
        {
            if (session.IsRunning) Simulate(deltaTime);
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
                    gems[i] = gems[--count];
                    progression.AddXp(value);
                    continue;
                }
                gem.Position += toPlayer.normalized * Mathf.Min(step, Mathf.Sqrt(distSq));
            }
        }

        private void Render()
        {
            batch.Clear();
            Quaternion spin = Quaternion.Euler(45f, Time.unscaledTime * SpinDegreesPerSecond % 360f, 45f);
            for (int i = 0; i < count; i++)
            {
                batch.Add(Matrix4x4.TRS(GroundPlane.ToWorld(gems[i].Position, GemHeight), spin, config.Scale));
            }
            batch.Draw();
        }
    }
}
