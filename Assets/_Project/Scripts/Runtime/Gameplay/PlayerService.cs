using System;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// The player: moves with <see cref="GameInput.Move"/> on the ground plane (relative to the screen, through the
    /// camera's turn), owns health and stats,
    /// takes hits with a short invulnerability window, and ends the run on death. Drawn as the 3D voxel hero when the
    /// config has a rig (turning to face where it moves, blending from standing to running), else as the pixel hero
    /// (idle or running, mirrored to the way they last moved sideways); either blinks white while invulnerable.
    /// The stage's ground (<see cref="TerrainService"/>) slows the player in water, slides them on ice, stops them at
    /// cliffs and burns them in ash. The run starts from PlayerConfig's base stats, then the chosen hero's bonus and rig
    /// (<see cref="SaveService.Hero"/>), then the shop's bonuses (<see cref="SaveService.Bonuses"/>): armour takes damage
    /// off every hit (never below 1) and Second wind brings the hero back once per charge instead of losing the run.
    /// Design: design/game-brief.md, "Player"; GDD "Characters" and "Meta-progression".
    /// </summary>
    public sealed class PlayerService : MonoBehaviour, IGameService, ITickService
    {
        /// <summary>The run log's names for the hits that have no enemy.</summary>
        public const string AshSource = "Ash ground", SextonSource = "The Sexton";

        /// <summary>Seconds per on/off step of the invulnerability blink.</summary>
        private const float BlinkSeconds = 0.06f;
        /// <summary>Seconds the hero's rig reacts to a hit: white, then flushed red (as a monster's does).</summary>
        private const float HurtSeconds = 0.3f;
        /// <summary>The share of <see cref="HurtSeconds"/> drawn white before the red.</summary>
        private const float HurtWhiteShare = 0.25f;

        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartPlayer;
        [SerializeField] private int tickPriority = ServicePriorities.TickPlayer;

        [Header("Scene")]
        [Tooltip("The player's transform, moved every frame (the sprite is drawn at its position). Defaults to this object's.")]
        [SerializeField] private Transform body;

        private GameSession session;
        private TerrainService terrain;
        private WeatherService weather;
        private CameraFollow view;
        private PlayerConfig config;
        private float arenaHalfSize;
        // How high the stage's floor stands (StageDefinition.FloorHeight): the ring and the shadow lie on it, not under it.
        private float floorHeight;
        private float invulnerableFor;
        private float hurtFor;
        private SpriteBatch idleBatch, runBatch, shadowBatch, ringBatch;
        private bool moving, faceLeft;
        private Vector2 velocity;
        private float animClock;
        private RigBatch rigBatch;
        private float rigClock, gait, yaw;
        private float slowTimer, slowTo = 1f;
        private int revives;
        private SaveService save;
        private HeroDefinition swapTo;
        private float swapLeft;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        public PlayerStats Stats { get; private set; }
        public Health Health { get; private set; }

        /// <summary>Position on the ground plane.</summary>
        public Vector2 Position { get; private set; }

        /// <summary>The last direction the player moved in (unit length).</summary>
        public Vector2 Facing { get; private set; } = Vector2.up;

        /// <summary>How fast and which way the hero moves on the ground, units per second (the wind's drift not counted).</summary>
        public Vector2 Velocity => velocity;

        public float Radius => config.Radius;
        public bool IsInvulnerable => invulnerableFor > 0f;

        /// <summary>Testing only (the cheat panel): ignores every hit.</summary>
        public bool GodMode { get; set; }

        /// <summary>Set by BreakService during a Break's slow time: the hero takes no damage (GDD: Break the horde).</summary>
        public bool BreakGuard { get; set; }

        /// <summary>
        /// Set by KeeperService while a curse runs (GDD: Graveyard keepers): hits are multiplied by this before Armour
        /// (Frail flesh). 1 outside a trial.
        /// </summary>
        public float DamageTakenMultiplier { get; set; } = 1f;

        /// <summary>Set by KeeperService while a curse runs: every heal is multiplied by this (0 under Bloodless). 1 outside a trial.</summary>
        public float HealingMultiplier { get; set; } = 1f;

        /// <summary>Set by KeeperService while a curse runs: the pickup radius is multiplied by this (Dim lantern). 1 outside a trial.</summary>
        public float PickupRadiusMultiplier { get; set; } = 1f;

        /// <summary>The pickup radius now: the stat, times any curse on it.</summary>
        public float PickupRadius => Stats.PickupRadius * PickupRadiusMultiplier;

        /// <summary>Raised with the damage taken, after it is applied.</summary>
        public event Action<float> OnDamaged;

        /// <summary>
        /// Testing only (the Editor autopilot, Tools > Hordebreak > Autopilot): a ground-plane move that replaces the
        /// player's input while set. Null (the default) for the player's own input.
        /// </summary>
        public Vector2? SteerOverride { get; set; }

        /// <summary>What dealt the last hit (an enemy's name, "Ash ground", "The Sexton"), for the run log's cause of death.</summary>
        public string LastDamageSource { get; private set; } = "";

        /// <summary>Raised when Second wind brings the hero back.</summary>
        public event Action OnRevived;

        /// <summary>The hero playing this run (null: the PlayerConfig's own look and the run's starting weapon).</summary>
        public HeroDefinition Hero { get; private set; }

        /// <summary>Second wind charges left this run.</summary>
        public int RevivesLeft => revives;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            services.TryGet(out terrain);
            services.TryGet(out weather);
            services.TryGet(out view);
            floorHeight = services.TryGet(out StageService stages) && stages.Stage != null ? stages.Stage.FloorHeight : 0f;
            RunConfig run = session.Config;
            if (run == null || run.Player == null)
                throw new InvalidOperationException("[Hordebreak] GameSession needs a RunConfig with a PlayerConfig. Run Tools > Hordebreak > Build Survivor Content.");

            config = run.Player;
            arenaHalfSize = run.ArenaHalfSize;
            if (body == null) body = transform;
            Stats = new PlayerStats(config.MoveSpeed, config.PickupRadius, config.Regeneration);
            Health = new Health(config.MaxHealth);
            Position = GroundPlane.FromWorld(body.position);
            invulnerableFor = 0f;
            velocity = Vector2.zero;
            idleBatch = new SpriteBatch(config.IdleSprite, 1);
            ringBatch = config.HeroRing != null ? new SpriteBatch(config.HeroRing, 1) : null;
            runBatch = new SpriteBatch(config.RunSprite, 1);
            shadowBatch = new SpriteBatch(run.Shadow, 1);
            animClock = 0f;
            moving = false;
            faceLeft = false;
            services.TryGet(out save);
            Hero = save != null ? save.Hero : null;
            ApplyHeroAndShop(save != null ? save.Bonuses : null);
            rigBatch = NewRig();
            swapTo = null;
            swapLeft = 0f;
            // Both live and die with the scene, so the handler needs no removing.
            if (save != null) save.OnHeroSelected += OnHeroSelected;
            rigClock = 0f;
            gait = 0f;
            yaw = view != null ? view.Yaw : 0f; // facing the camera
            slowTimer = 0f;
            slowTo = 1f;
            DamageTakenMultiplier = HealingMultiplier = PickupRadiusMultiplier = 1f;
        }

        private RigBatch NewRig()
        {
            VoxelRig rig = Hero != null && Hero.Rig != null ? Hero.Rig : config.Rig;
            return rig != null ? new RigBatch(rig, 1, silhouette: true) : null;
        }

        // 0.1: another hero picked in the lobby changes on the spot (HeroSwap: shrink, flash, spring back) instead of
        // reloading the scene, so the hero stays where they stand.
        private void OnHeroSelected(HeroDefinition hero)
        {
            if (hero == null || hero == Hero && swapTo == null) return;
            swapTo = hero;
            swapLeft = config.HeroSwapSeconds;
            if (swapLeft <= 0f || rigBatch == null) BecomeHero();
        }

        // The new hero's stats and look, as if the scene had started with them.
        private void BecomeHero()
        {
            Hero = swapTo;
            swapTo = null;
            Stats = new PlayerStats(config.MoveSpeed, config.PickupRadius, config.Regeneration);
            Health = new Health(config.MaxHealth);
            ApplyHeroAndShop(save != null ? save.Bonuses : null);
            rigBatch = NewRig();
        }

        // The hero's bonus, then the shop's, on top of the base stats.
        private void ApplyHeroAndShop(MetaBonuses shop)
        {
            if (Hero != null)
            {
                if (Hero.MaxHealthBonus > 0f) Health.IncreaseMax(Hero.MaxHealthBonus);
                if (!Mathf.Approximately(Hero.MoveSpeedPercent, 0f)) Stats.Apply(UpgradeKind.MoveSpeed, Hero.MoveSpeedPercent);
                if (Hero.RegenerationBonus > 0f) Stats.Apply(UpgradeKind.Regeneration, Hero.RegenerationBonus);
                if (!Mathf.Approximately(Hero.AreaPercent, 0f)) Stats.Apply(UpgradeKind.Area, Hero.AreaPercent);
            }
            revives = 0;
            if (shop == null) return;
            if (shop.MaxHealth > 0f) Health.IncreaseMax(shop.MaxHealth);
            if (shop.DamagePercent > 0f) Stats.Apply(UpgradeKind.Damage, shop.DamagePercent);
            if (shop.SpeedPercent > 0f) Stats.Apply(UpgradeKind.MoveSpeed, shop.SpeedPercent);
            if (shop.MagnetPercent > 0f) Stats.Apply(UpgradeKind.PickupRadius, shop.MagnetPercent);
            if (shop.XpPercent > 0f) Stats.Apply(UpgradeKind.XpGain, shop.XpPercent);
            if (shop.Regeneration > 0f) Stats.Apply(UpgradeKind.Regeneration, shop.Regeneration);
            Stats.AddArmour(shop.Armour);
            revives = shop.Revives;
        }

        /// <summary>Slows the player to <paramref name="speedShare"/> of their speed for <paramref name="seconds"/> (an icy shot).</summary>
        public void Slow(float speedShare, float seconds)
        {
            if (seconds <= 0f || speedShare >= 1f) return;
            if (slowTimer <= 0f || speedShare < slowTo) slowTo = Mathf.Clamp(speedShare, 0.1f, 1f);
            slowTimer = Mathf.Max(slowTimer, seconds);
        }

        /// <summary>Heals the player (a vampiric aura, a chest's empty item), times any curse on healing. Ignored once dead.</summary>
        public void Heal(float amount)
        {
            amount *= HealingMultiplier;
            if (amount > 0f && !Health.IsDead) Health.Heal(amount);
        }

        public void Tick(float deltaTime)
        {
            if (session.IsRunning) Simulate(deltaTime);
            if (swapLeft > 0f)
            {
                swapLeft = Mathf.Max(0f, swapLeft - deltaTime);
                if (swapTo != null && HeroSwap.IsSwapped(swapLeft, config.HeroSwapSeconds)) BecomeHero();
            }
            if (rigBatch != null) AnimateRig(session.IsRunning ? deltaTime / session.BreakSlow : 0f);
            Render();
        }

        private void Simulate(float deltaTime)
        {
            // During a Break's slow time the world runs slow but the hero moves at full speed (GDD: Break the horde).
            float moveDelta = deltaTime / session.BreakSlow;
            Vector2 move = SteerOverride ?? (view != null ? view.ScreenToGround(GameInput.Move) : GameInput.Move);
            bool wasMoving = moving;
            moving = move.sqrMagnitude > 0.0001f;
            if (moving != wasMoving) animClock = 0f;
            animClock += moveDelta;
            if (moving)
            {
                Facing = move.normalized;
                if (Mathf.Abs(move.x) > 0.01f) faceLeft = move.x < 0f;
            }

            bool hazards = terrain != null && terrain.Map != null;
            TerrainKind ground = hazards ? terrain.KindAt(Position) : TerrainKind.None;
            if (slowTimer > 0f) slowTimer -= deltaTime;
            float slow = slowTimer > 0f ? slowTo : 1f;
            // Ground and weather slow the hero together, never below the weather's floor (GDD: Weather system, Stacking).
            float groundFactor = hazards ? terrain.SpeedFactor(ground) : 1f;
            float speedFactor = weather != null ? weather.HeroSpeedOn(groundFactor) : groundFactor;
            Vector2 desired = moving ? move * (Stats.MoveSpeed * slow * speedFactor) : Vector2.zero;
            velocity = hazards ? terrain.Steer(velocity, desired, ground, moveDelta) : desired;
            // The wind's drift is added to the step, not the velocity, so ice keeps its own slide.
            Vector2 travel = velocity + (weather != null ? weather.Drift : Vector2.zero);
            if (travel.sqrMagnitude > 1e-8f)
            {
                Vector2 next = hazards ? terrain.Move(Position, travel * moveDelta, config.Radius) : Position + travel * moveDelta;
                next.x = Mathf.Clamp(next.x, -arenaHalfSize, arenaHalfSize);
                next.y = Mathf.Clamp(next.y, -arenaHalfSize, arenaHalfSize);
                Position = next;
            }
            if (ground == TerrainKind.Ash) TakeDamage(terrain.Config.AshPlayerDamage, AshSource); // the invulnerability after a hit spaces the burns

            if (invulnerableFor > 0f) invulnerableFor -= deltaTime;
            if (hurtFor > 0f) hurtFor -= deltaTime;
            if (Stats.Regeneration > 0f && HealingMultiplier > 0f) Health.Heal(Stats.Regeneration * HealingMultiplier * deltaTime);

            body.position = GroundPlane.ToWorld(Position, body.position.y);
        }

        /// <summary>The 3D hero turns toward where it moves and eases between standing and running.</summary>
        private void AnimateRig(float deltaTime)
        {
            rigClock += deltaTime;
            gait = Mathf.MoveTowards(gait, moving ? 1f : 0f, config.GaitBlendSpeed * deltaTime);
            if (moving) yaw = Mathf.MoveTowardsAngle(yaw, RigPose.YawToward(Facing), config.TurnSpeed * deltaTime);
        }

        private void Render()
        {
            // 0.1 readability: a ring on the ground under the hero, under the hero's own shadow and every body.
            if (ringBatch != null)
            {
                float swap = swapLeft > 0f ? HeroSwap.ScaleAt(swapLeft, config.HeroSwapSeconds) : 1f;
                ringBatch.Clear();
                ringBatch.Add(Position, floorHeight + PixelGrid.DecalLayer, 0, false, false, 0f, config.HeroRingScale * swap);
                ringBatch.Draw();
            }
            bool blink = invulnerableFor > 0f && Mathf.FloorToInt(invulnerableFor / BlinkSeconds) % 2 == 0;
            if (rigBatch != null)
            {
                // A hit: white, then red, then the invulnerability blink for the rest of it.
                HitTint tint = HitReaction.TintAt(hurtFor, HurtSeconds, HurtWhiteShare);
                if (tint == HitTint.None && blink) tint = HitTint.White;
                if (HeroSwap.IsWhite(swapLeft, config.HeroSwapSeconds)) tint = HitTint.White;
                float scale = swapLeft > 0f ? HeroSwap.ScaleAt(swapLeft, config.HeroSwapSeconds) : 1f;
                rigBatch.Clear();
                rigBatch.Add(Position, yaw, rigClock, gait, tint, 0f, scale);
                rigBatch.Draw();
                return;
            }

            SpriteBatch batch = moving ? runBatch : idleBatch;
            batch.Clear();
            shadowBatch.Clear();
            if (batch.Sheet == null) return;
            batch.Add(Position, PixelGrid.ActorLayer, batch.Sheet.FrameAt(animClock), faceLeft, blink);
            shadowBatch.Add(Position, floorHeight + PixelGrid.ShadowLayer, 0);
            shadowBatch.Draw();
            batch.Draw();
        }

        /// <summary>The hero's speed before any upgrade, hero kit or shop bonus: the Sexton's speed is set against it.</summary>
        public float BaseMoveSpeed => config.MoveSpeed;

        /// <summary>
        /// The Sexton's touch (GDD: End of run and endless mode): the run ends at once, whatever health or Second wind is
        /// left. Only the cheat panel's god mode stops it. Example: <c>player.Fall();</c>
        /// </summary>
        public void Fall()
        {
            if (GodMode || Health.IsDead || !session.IsRunning) return;
            Health.TakeDamage(Health.Current + Health.Max);
            LastDamageSource = SextonSource;
            OnDamaged?.Invoke(Health.Max);
            session.EndRun(false);
        }

        /// <summary>
        /// Applies a hit unless the player is invulnerable, dead, harvesting at dawn, or the run is not running.
        /// <paramref name="source"/> names what hit, for the run log. Example: <c>player.TakeDamage(6f, "Shambler");</c>
        /// </summary>
        public void TakeDamage(float amount, string source = null)
        {
            if (amount <= 0f || GodMode || BreakGuard || invulnerableFor > 0f || Health.IsDead || !session.IsRunning || session.IsHarvest) return;

            amount = DamageTakenMultiplier == 1f ? Stats.Mitigate(amount) : KeeperRules.CursedHit(amount, DamageTakenMultiplier, Stats.Armour);
            bool died = Health.TakeDamage(amount);
            invulnerableFor = config.InvulnerabilitySeconds;
            hurtFor = HurtSeconds;
            LastDamageSource = string.IsNullOrEmpty(source) ? "Unknown" : source;
            OnDamaged?.Invoke(amount);
            if (!died) return;
            if (revives > 0)
            {
                revives--;
                Health.Revive(config.ReviveHealthShare);
                invulnerableFor = Mathf.Max(invulnerableFor, config.ReviveInvulnerability);
                OnRevived?.Invoke();
                return;
            }
            session.EndRun(false);
        }

        /// <summary>Applies a health or stat upgrade. Returns false for kinds the player does not own (NewWeapon).</summary>
        public bool ApplyUpgrade(UpgradeKind kind, float amount)
        {
            switch (kind)
            {
                // Bloodless (GDD: Graveyard keepers) stops healing in any way, the heal in a max-health raise included.
                case UpgradeKind.MaxHealth: Health.IncreaseMax(amount, HealingMultiplier); return true;
                case UpgradeKind.Heal: Heal(amount); return true;
                case UpgradeKind.Gold: session.AddGold(Mathf.RoundToInt(amount)); return true;
                default: return Stats.Apply(kind, amount);
            }
        }

        /// <summary>
        /// Testing (the cheat panel): takes back one passive stack applied by <see cref="ApplyUpgrade"/>. Max health
        /// falls and current health is trimmed to it. False for kinds that are not passives (Heal, Gold).
        /// </summary>
        public bool RemoveUpgrade(UpgradeKind kind, float amount)
        {
            if (kind == UpgradeKind.MaxHealth)
            {
                Health.DecreaseMax(amount);
                return true;
            }
            return Stats.Remove(kind, amount);
        }
    }
}
