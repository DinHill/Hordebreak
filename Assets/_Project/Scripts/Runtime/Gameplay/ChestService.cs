using System;
using System.Collections.Generic;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>A chest on the ground: plain data run by <see cref="ChestService"/>.</summary>
    public struct Chest
    {
        public Vector2 Position;
        public ChestKind Kind;
        public bool Opened;
        /// <summary>Seconds on the ground: drives its light pool's glint.</summary>
        public float Age;
        /// <summary>Seconds since it was opened: it lingers open for <see cref="ChestConfig.OpenLinger"/>, then goes.</summary>
        public float OpenAge;
    }

    /// <summary>
    /// Chests: an elite drops an elite chest and a boss a boss chest where it dies, marked by a
    /// gold light pool that glints (0.1 readability; it was a pillar of light). Walking onto
    /// one opens it: the world freezes (<see cref="RunPhase.Chest"/>) while its items show. The items are rolled by
    /// <see cref="ChestRoll"/> and applied to the build at once: a boss chest gives every ready evolution first; an item
    /// with nothing left to upgrade pays out gold and a heal. The reveal closes by <see cref="Collect"/> (the HUD's button
    /// or the confirm key) once it has shown for <see cref="ChestConfig.RevealSeconds"/>. Models drawn instanced; pooled
    /// in a fixed array. Design: GDD "Chests and rewards".
    /// </summary>
    public sealed class ChestService : MonoBehaviour, IGameService, ITickService
    {
        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartChests;
        [SerializeField] private int tickPriority = ServicePriorities.TickChests;

        private GameSession session;
        private PlayerService player;
        private EnemyService enemies;
        private ProgressionService progression;
        private VfxService vfx;
        private CameraFollow view;
        private ChestConfig config;
        private Chest[] chests = Array.Empty<Chest>();
        private int count;
        private readonly List<UpgradeOffer> scratch = new List<UpgradeOffer>(32);
        private readonly List<UpgradeOffer> items = new List<UpgradeOffer>(8);
        private InstancedBatch eliteBatch, eliteOpenBatch, bossBatch, bossOpenBatch;
        private SpriteBatch glows;
        private float revealTimer;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        /// <summary>Chests on the ground now, opened ones still lingering included. Read with <see cref="ChestAt"/>.</summary>
        public int Count => count;

        /// <summary>The <paramref name="index"/>-th chest on the ground (0..<see cref="Count"/>-1).</summary>
        public Chest ChestAt(int index) => chests[index];

        /// <summary>The open chest's items, in the order they show; valid while the phase is <see cref="RunPhase.Chest"/>.</summary>
        public IReadOnlyList<UpgradeOffer> RevealItems => items;

        /// <summary>The open chest's kind.</summary>
        public ChestKind RevealKind { get; private set; }

        /// <summary>Gold the open chest paid out, its empty items' included.</summary>
        public int RevealGold { get; private set; }

        /// <summary>Health the open chest's empty items healed.</summary>
        public float RevealHeal { get; private set; }

        /// <summary>Reroll charges the open chest gave (a boss chest's, GDD "Reroll, skip and banish").</summary>
        public int RevealRerolls { get; private set; }

        /// <summary>The reveal shows a graveyard keeper's pay, not a chest's (the HUD titles it so).</summary>
        public bool RevealFromKeeper { get; private set; }

        /// <summary>True once the reveal has shown long enough to be closed.</summary>
        public bool CanCollect => session.Phase == RunPhase.Chest && revealTimer >= (config != null ? config.RevealSeconds : 0f);

        /// <summary>Raised when a chest drops, with its kind and where.</summary>
        public event Action<ChestKind, Vector2> OnChestDropped;

        /// <summary>Raised when a chest opens, its items already rolled and applied (<see cref="RevealItems"/>).</summary>
        public event Action<ChestKind> OnChestOpened;

        /// <summary>Raised when the reveal closes and play resumes.</summary>
        public event Action OnChestCollected;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            player = services.Get<PlayerService>();
            enemies = services.Get<EnemyService>();
            progression = services.Get<ProgressionService>();
            services.TryGet(out vfx);
            services.TryGet(out view);
            config = session.Config.Chests;
            count = 0;
            items.Clear();
            if (config == null) return; // No chests on this stage (the lobby).

            int capacity = Mathf.Max(1, config.MaxChests);
            chests = new Chest[capacity];
            eliteBatch = Batch(config.EliteModel, capacity);
            eliteOpenBatch = Batch(config.EliteOpenModel, capacity);
            bossBatch = Batch(config.BossModel, capacity);
            bossOpenBatch = Batch(config.BossOpenModel, capacity);
            if (config.Glow != null) glows = new SpriteBatch(config.Glow, capacity);
            enemies.OnEnemyKilled += OnEnemyKilled;
        }

        private static InstancedBatch Batch(VoxelModel model, int capacity) =>
            model != null ? new InstancedBatch(model.Mesh, model.Material, capacity, model.CastsShadow) : null;

        /// <summary>Drops a chest at <paramref name="position"/>. False when the stage has no chests or every slot is used.</summary>
        public bool Drop(ChestKind kind, Vector2 position)
        {
            if (config == null || count >= chests.Length) return false;
            chests[count++] = new Chest { Position = position, Kind = kind };
            OnChestDropped?.Invoke(kind, position);
            return true;
        }

        /// <summary>
        /// Opens a chest of <paramref name="kind"/> at once, at the hero, as a graveyard keeper's pay: its items, gold and
        /// charges as for a chest found on the ground, then <paramref name="extra"/> (items already paid into the build,
        /// such as the trial's bonus) shown after them, and <paramref name="extraGold"/> (gold the caller has already paid,
        /// such as the bonus's fallback gold) added to the gold shown. False when the stage has no chests.
        /// </summary>
        public bool OpenForKeeper(ChestKind kind, IReadOnlyList<UpgradeOffer> extra, int extraGold = 0)
        {
            if (config == null || !session.IsRunning) return false;
            Open(kind, player.Position, extra, true);
            RevealGold += Mathf.Max(0, extraGold);
            return true;
        }

        /// <summary>
        /// Shows a graveyard keeper's pay in the reveal panel: <paramref name="paid"/> (items already applied to the build
        /// and the weapons), and the <paramref name="gold"/> and <paramref name="heal"/> the caller has already paid. The
        /// world freezes as for a chest until <see cref="Collect"/>. False when the stage has no chests (no panel).
        /// </summary>
        public bool ShowKeeperPay(IReadOnlyList<UpgradeOffer> paid, int gold, float heal)
        {
            if (config == null || !session.IsRunning) return false;
            items.Clear();
            if (paid != null) for (int i = 0; i < paid.Count; i++) items.Add(paid[i]);
            RevealKind = ChestKind.Elite;
            RevealGold = gold;
            RevealHeal = heal;
            RevealRerolls = 0;
            RevealFromKeeper = true;
            progression.NotifyBuildChanged();
            revealTimer = 0f;
            session.SetPhase(RunPhase.Chest);
            OnChestOpened?.Invoke(ChestKind.Elite);
            return true;
        }

        /// <summary>Closes the reveal and resumes play. Ignored until <see cref="CanCollect"/>.</summary>
        public void Collect()
        {
            if (!CanCollect) return;
            items.Clear();
            session.SetPhase(RunPhase.Playing);
            OnChestCollected?.Invoke();
        }

        private void OnEnemyKilled(Enemy enemy)
        {
            if (enemy.Definition.IsBoss) Drop(ChestKind.Boss, enemy.Position);
            else if (enemy.Elite) Drop(ChestKind.Elite, enemy.Position);
        }

        public void Tick(float deltaTime)
        {
            if (config == null) return;
            if (session.Phase == RunPhase.Chest)
            {
                revealTimer += Time.unscaledDeltaTime; // The world is frozen (time scale 0); the reveal still counts.
                if (GameInput.ConfirmPressed) Collect();
            }
            else if (session.IsRunning) Simulate(deltaTime);
            Render();
        }

        private void Simulate(float deltaTime)
        {
            float reachSq = config.OpenRadius * config.OpenRadius;
            for (int i = count - 1; i >= 0; i--)
            {
                ref Chest c = ref chests[i];
                c.Age += deltaTime;
                if (c.Opened)
                {
                    c.OpenAge += deltaTime;
                    if (c.OpenAge >= config.OpenLinger) chests[i] = chests[--count];
                    continue;
                }
                if ((c.Position - player.Position).sqrMagnitude > reachSq) continue;
                c.Opened = true;
                Open(c.Kind, c.Position, null, false);
                return; // One reveal at a time: the next chest opens after this one closes.
            }
        }

        private void Open(ChestKind kind, Vector2 at, IReadOnlyList<UpgradeOffer> extra, bool fromKeeper)
        {
            System.Random random = session.Random;
            int itemCount = ChestRoll.ItemCount(kind, random.NextDouble(), config.EliteThreeChance, config.BossFiveChance);
            int gold = ChestRoll.Gold(kind, random.NextDouble(), config.EliteGoldMin, config.EliteGoldMax, config.BossGold);
            ChestRoll.Roll(progression.Build, kind, itemCount, random, scratch, items);

            int empty = 0;
            bool evolved = false;
            for (int i = 0; i < items.Count; i++)
            {
                UpgradeOffer item = items[i];
                if (item.Kind == OfferKind.Fallback && item.Upgrade == null)
                {
                    empty++;
                    continue;
                }
                progression.ApplyEffect(item);
                evolved |= item.Kind == OfferKind.Evolution;
            }
            if (extra != null) for (int i = 0; i < extra.Count; i++) items.Add(extra[i]);
            RevealKind = kind;
            RevealFromKeeper = fromKeeper;
            RevealGold = gold + empty * config.EmptyItemGold;
            RevealHeal = empty * config.EmptyItemHeal;
            if (RevealGold > 0) session.AddGold(RevealGold);
            if (RevealHeal > 0f) player.Heal(RevealHeal);
            RevealRerolls = kind == ChestKind.Boss ? config.BossRerolls : 0;
            if (RevealRerolls > 0) progression.Charges.Add(ChargeKind.Reroll, RevealRerolls);
            progression.NotifyBuildChanged();

            if (vfx != null)
            {
                vfx.Play(config.OpenVfx, at, 0f);
                if (evolved) vfx.Play(config.EvolveVfx, player.Position, 0f);
            }
            revealTimer = 0f;
            session.SetPhase(RunPhase.Chest);
            OnChestOpened?.Invoke(kind);
        }

        private void Render()
        {
            eliteBatch?.Clear();
            eliteOpenBatch?.Clear();
            bossBatch?.Clear();
            bossOpenBatch?.Clear();
            glows?.Clear();
            // Chests face the camera, so their lids and locks read. GroundYaw counts counter-clockwise seen from above,
            // Unity's yaw clockwise: -yaw lines a chest's width up with the screen, its lock toward the camera.
            float yaw = 0f;
            if (view != null && view.View != null) yaw = CameraRig.GroundYaw(view.View.transform.right);
            Quaternion facing = Quaternion.Euler(0f, -yaw, 0f);
            for (int i = 0; i < count; i++)
            {
                Chest c = chests[i];
                bool boss = c.Kind == ChestKind.Boss;
                InstancedBatch batch = c.Opened ? (boss ? bossOpenBatch : eliteOpenBatch) : (boss ? bossBatch : eliteBatch);
                batch?.Add(Matrix4x4.TRS(GroundPlane.ToWorld(c.Position, 0f), facing, Vector3.one));
                // ChestGlow's runs: an elite chest's pool, then a boss chest's wider one; the glint starts as it lands.
                if (!c.Opened) glows?.Add(c.Position, PixelGrid.DecalLayer, PickupGlow.Frame(boss ? 1 : 0, c.Age, config.GlowRate, 0f));
            }
            glows?.Draw();
            eliteBatch?.Draw();
            eliteOpenBatch?.Draw();
            bossBatch?.Draw();
            bossOpenBatch?.Draw();
        }
    }
}
