using System;
using System.Collections.Generic;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>Where the run's keeper stands, as <see cref="KeeperService.State"/> gives it.</summary>
    public enum KeeperState
    {
        /// <summary>No keeper up.</summary>
        None,
        /// <summary>Rising out of the ground; its wait has started.</summary>
        Rising,
        /// <summary>Up, waiting for the hero.</summary>
        Waiting,
        /// <summary>The deal panel is open (<see cref="RunPhase.Deal"/>).</summary>
        Offering,
        /// <summary>A deal was taken: the trial runs.</summary>
        Trial,
        /// <summary>Sinking back: refused, ignored or paid.</summary>
        Sinking,
        /// <summary>Crumbling: its trial broke.</summary>
        Crumbling
    }

    /// <summary>
    /// Graveyard keepers (GDD: "Graveyard keepers"; numbers: balance sheet, Keepers tab). Three times a stage run a hooded
    /// keeper rises at a grave altar 15 to 25 units from the hero, at a time rolled from the run seed
    /// (<see cref="KeeperSchedule"/>), and waits 45 s. Reaching it freezes the world (<see cref="RunPhase.Deal"/>) and
    /// offers a light and a heavy deal (<see cref="KeeperRules.Draw"/>) or Refuse. A deal is a trial
    /// (<see cref="KeeperTrial"/>): its curse holds while the hero keeps inside the ring round the altar; passing pays the
    /// reward (and a bonus item when a weather event or a boss overlapped it), leaving the ring past the grace breaks it.
    /// The curses reach the other services through their keeper hooks (speed, toughness, spawn rate, damage taken,
    /// healing, pickup radius, the Break seal, the silence), all set back to neutral when the trial ends. Off in a run with
    /// no <see cref="RunConfig.Keepers"/> (the lobby).
    /// <code>
    /// if (keepers.State == KeeperState.Trial) timer.text = Mathf.CeilToInt(keepers.Trial.Remaining).ToString();
    /// keepers.Take(1); // the heavy deal
    /// </code>
    /// </summary>
    public sealed class KeeperService : MonoBehaviour, IGameService, ITickService
    {
        private const float ArenaMargin = 2f;
        private const float AltarRadius = 1.2f;
        private const int DealCount = 2;

        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartKeepers;
        [SerializeField] private int tickPriority = ServicePriorities.TickKeepers;

        private GameSession session;
        private PlayerService player;
        private EnemyService enemies;
        private EnemySpawner spawner;
        private WeaponService weapons;
        private ProgressionService progression;
        private ChestService chests;
        private BreakService breakService;
        private WeatherService weather;
        private TerrainService terrain;
        private AudioService audioService;
        private VfxService vfx;
        private CameraFollow view;
        private KeeperConfig config;
        private KeeperTimings timings;
        private KeeperSchedule schedule;
        private System.Random random;
        private readonly KeeperDeal[] deals = new KeeperDeal[DealCount];
        private readonly List<UpgradeOffer> scratch = new List<UpgradeOffer>(32);
        private readonly List<UpgradeOffer> paid = new List<UpgradeOffer>(4);
        private int next, takenCurses, dealGold;
        private float goneAt, stateAge, openedAt, tickWait, clock;
        private bool fromSchedule;

        private RigBatch keeperBatch;
        private InstancedBatch altarBatch;
        private SpriteBatch ringBatch;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        /// <summary>False in a run with no KeeperConfig (the lobby).</summary>
        public bool Enabled => config != null;

        public KeeperState State { get; private set; }

        /// <summary>Where the altar stands (valid while <see cref="State"/> is not None).</summary>
        public Vector2 Altar { get; private set; }

        /// <summary>The keeper is up and waiting to be reached: the HUD points an arrow at it.</summary>
        public bool IsCalling => State == KeeperState.Rising || State == KeeperState.Waiting;

        /// <summary>Seconds the keeper waits on, while it is calling.</summary>
        public float WaitLeft => IsCalling && config != null ? Mathf.Max(0f, config.WaitTime - stateAge) : 0f;

        /// <summary>The deals on the panel: 0 light, 1 heavy (valid while <see cref="State"/> is Offering).</summary>
        public KeeperDeal DealAt(int index) => deals[index];

        /// <summary>The keeper's gold now, for the panel's gold reward.</summary>
        public int DealGold => dealGold;

        /// <summary>The panel takes input (after its short delay, so a held key does not take a deal).</summary>
        public bool CanChoose => State == KeeperState.Offering && Time.unscaledTime - openedAt >= config.ChoiceInputDelay;

        /// <summary>The running trial; null outside one.</summary>
        public KeeperTrial Trial { get; private set; }

        /// <summary>A trial's length for <paramref name="tier"/>, for the panel.</summary>
        public float TrialTime(DealTier tier) => timings.TrialTime(tier);

        /// <summary>Raised when a keeper starts rising.</summary>
        public event Action OnRose;

        /// <summary>Raised when the deal panel opens (the deals are ready in <see cref="DealAt"/>).</summary>
        public event Action OnOffered;

        /// <summary>Raised when a deal is taken: its trial starts.</summary>
        public event Action<KeeperDeal> OnTrialStarted;

        /// <summary>Raised when a trial ends: true passed, false broken.</summary>
        public event Action<bool> OnTrialEnded;

        /// <summary>Raised with a short line when a pass pays nothing that shows in the chest panel (gold, charges, Break).</summary>
        public event Action<string> OnPaidNews;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            config = session.Config != null ? session.Config.Keepers : null;
            State = KeeperState.None;
            Trial = null;
            if (config == null) return;

            player = services.Get<PlayerService>();
            enemies = services.Get<EnemyService>();
            progression = services.Get<ProgressionService>();
            services.TryGet(out spawner);
            services.TryGet(out weapons);
            services.TryGet(out chests);
            services.TryGet(out breakService);
            services.TryGet(out weather);
            services.TryGet(out terrain);
            services.TryGet(out audioService);
            services.TryGet(out vfx);
            services.TryGet(out view);

            timings = config.Timings;
            // With endless mode, one more keeper per loop before the Sexton, rolled now so a seeded run meets the same keepers.
            schedule = session.Config.Endless != null
                ? KeeperSchedule.Roll(session.Random, timings, session.EndlessTimings)
                : KeeperSchedule.Roll(session.Random, timings);
            // The keepers keep their own generator, seeded once from the run's, so their spots and deals never shift the rest.
            random = new System.Random(session.Random.Next());
            next = takenCurses = 0;
            goneAt = stateAge = clock = 0f;
            if (keeperBatch == null && config.KeeperRig != null) keeperBatch = new RigBatch(config.KeeperRig, 1);
            if (altarBatch == null && config.AltarModel != null)
                altarBatch = new InstancedBatch(config.AltarModel.Mesh, config.AltarModel.Material, 1, config.AltarModel.CastsShadow);
            if (ringBatch == null && config.RingSheet != null) ringBatch = new SpriteBatch(config.RingSheet, 1);
            Debug.Log("[Hordebreak] Keepers rise at " + DescribeSchedule());
        }

        public void Tick(float deltaTime)
        {
            if (config == null) return;
            clock += deltaTime;
            if (session.Phase == RunPhase.Deal) TickOffer();
            else if (RunPhaseRules.IsOver(session.Phase))
            {
                if (Trial != null) EndTrialQuietly();
            }
            else if (session.IsRunning) Simulate(deltaTime);
            Render();
        }

        // ---------------- The deal panel ----------------

        /// <summary>Takes deal <paramref name="index"/> (0 light, 1 heavy): its trial starts and play resumes. Ignored outside the panel.</summary>
        public void Take(int index)
        {
            if (State != KeeperState.Offering || index < 0 || index >= DealCount || !deals[index].IsValid) return;
            KeeperDeal deal = deals[index];
            if (!session.SetPhase(RunPhase.Playing)) return;
            takenCurses = KeeperRules.Mark(takenCurses, deal.Curse.Curse);
            Trial = new KeeperTrial(deal, timings.TrialTime(deal.Tier), timings.RingRadius, timings.GraceTime);
            State = KeeperState.Trial;
            tickWait = 0f;
            ApplyCurse(deal.Curse);
            audioService?.Play(config.DealSfx);
            Debug.Log($"[Hordebreak] Keeper: took the {deal.Tier} deal, {deal.Curse.Curse} for {deal.Reward.Reward}.");
            OnTrialStarted?.Invoke(deal);
        }

        /// <summary>Refuses both deals: the keeper sinks, nothing is lost. Ignored outside the panel.</summary>
        public void Refuse()
        {
            if (State != KeeperState.Offering || !session.SetPhase(RunPhase.Playing)) return;
            StartLeaving(KeeperState.Sinking);
        }

        private void TickOffer()
        {
            if (!CanChoose) return;
            if (GameInput.SkipPressed) Refuse();
            else if (GameInput.ChoicePressed(0)) Take(0);
            else if (GameInput.ChoicePressed(1)) Take(1);
        }

        // ---------------- The keeper's life ----------------

        private void Simulate(float deltaTime)
        {
            switch (State)
            {
                case KeeperState.None:
                    if (next < schedule.Count && session.Elapsed >= schedule.RiseTime(next, goneAt))
                    {
                        next++;
                        Rise(true);
                    }
                    break;
                case KeeperState.Rising:
                case KeeperState.Waiting:
                    stateAge += deltaTime;
                    if (State == KeeperState.Rising && stateAge >= config.RiseTime) State = KeeperState.Waiting;
                    if (stateAge >= config.WaitTime) StartLeaving(KeeperState.Sinking); // ignored: it sinks, nothing lost
                    else if (State == KeeperState.Waiting && Reached()) Offer();
                    break;
                case KeeperState.Trial:
                    TickTrial(deltaTime);
                    break;
                case KeeperState.Sinking:
                case KeeperState.Crumbling:
                    stateAge += deltaTime;
                    if (stateAge >= config.RiseTime)
                    {
                        State = KeeperState.None;
                        goneAt = session.Elapsed;
                    }
                    break;
            }
        }

        private void Rise(bool scheduled)
        {
            Altar = FindSpot();
            State = KeeperState.Rising;
            stateAge = 0f;
            fromSchedule = scheduled;
            audioService?.Play(config.RiseSfx);
            vfx?.Play(config.RiseVfx, Altar, 0f);
            Debug.Log($"[Hordebreak] Keeper rises at {Altar} ({session.Elapsed:0.0} s).");
            OnRose?.Invoke();
        }

        // 15 to 25 units from the hero in a random direction, on open ground inside the arena; the last open try wins, and
        // with none open the last try, pulled inside the arena.
        private Vector2 FindSpot()
        {
            float half = session.Config.ArenaHalfSize - ArenaMargin;
            Vector2 last = player.Position;
            for (int i = 0; i < config.SpotTries; i++)
            {
                float angle = (float)(random.NextDouble() * 360.0);
                float distance = Mathf.Lerp(config.SpotMinDistance, config.SpotMaxDistance, (float)random.NextDouble());
                Vector2 spot = player.Position + GroundPlane.Direction(angle) * distance;
                last = new Vector2(Mathf.Clamp(spot.x, -half, half), Mathf.Clamp(spot.y, -half, half));
                bool inside = Mathf.Abs(spot.x) <= half && Mathf.Abs(spot.y) <= half;
                if (inside && (terrain == null || terrain.IsOpen(spot, AltarRadius))) return spot;
            }
            return last;
        }

        private bool Reached()
        {
            float reach = config.ReachRadius + player.Radius;
            return (player.Position - Altar).sqrMagnitude <= reach * reach;
        }

        private void Offer()
        {
            KeeperContext context = KeeperRules.ContextOf(progression.Build, breakService != null && breakService.Enabled,
                session.Config.Chests != null, scratch);
            deals[0] = KeeperRules.Draw(DealTier.Light, config.Curses, config.Rewards, context, takenCurses, random);
            deals[1] = KeeperRules.Draw(DealTier.Heavy, config.Curses, config.Rewards, context, takenCurses, random);
            if (!deals[0].IsValid && !deals[1].IsValid)
            {
                StartLeaving(KeeperState.Sinking);
                return;
            }
            dealGold = KeeperRules.Gold(config.GoldBase, config.GoldPerMinute, session.Elapsed);
            if (!session.SetPhase(RunPhase.Deal)) return;
            State = KeeperState.Offering;
            openedAt = Time.unscaledTime;
            OnOffered?.Invoke();
        }

        private void StartLeaving(KeeperState state)
        {
            State = state;
            stateAge = 0f;
        }

        // ---------------- The trial ----------------

        private void TickTrial(float deltaTime)
        {
            bool overlap = session.BossesAlive > 0 || (weather != null && weather.Enabled && weather.Now.Phase == WeatherPhase.Active);
            TrialState state = Trial.Tick(deltaTime, Vector2.Distance(player.Position, Altar), overlap);
            if (state == TrialState.Passed) Pass();
            else if (state == TrialState.Broken) BreakTrial();
            else if (Trial.IsOutside)
            {
                tickWait -= deltaTime;
                if (tickWait <= 0f)
                {
                    audioService?.Play(config.OutsideSfx);
                    tickWait = config.OutsideTickGap;
                }
            }
            else tickWait = 0f;
        }

        private void Pass()
        {
            KeeperDeal deal = Trial.Deal;
            bool bonus = Trial.Bonus;
            LiftCurse();
            Trial = null;
            StartLeaving(KeeperState.Sinking);
            audioService?.Play(config.PassSfx);
            Debug.Log($"[Hordebreak] Keeper: trial passed, pays {deal.Reward.Reward}{(bonus ? " and the bonus" : "")}.");
            OnTrialEnded?.Invoke(true);
            PayOut(deal.Reward, bonus);
        }

        private void BreakTrial()
        {
            LiftCurse();
            Trial = null;
            StartLeaving(KeeperState.Crumbling);
            audioService?.Play(config.BreakSfx);
            vfx?.Play(config.BreakVfx, Altar, 0f);
            Debug.Log("[Hordebreak] Keeper: the trial broke, nothing paid.");
            OnTrialEnded?.Invoke(false);
        }

        private void EndTrialQuietly()
        {
            LiftCurse();
            Trial = null;
            State = KeeperState.None;
        }

        private void ApplyCurse(in KeeperCurseEntry curse)
        {
            KeeperCurseEffects e = KeeperRules.Effects(curse);
            SetEffects(e);
            if (e.Silence) weapons?.SilenceStrongest();
            int followers = KeeperRules.Followers(curse);
            if (curse.Curse == KeeperCurse.Hounds && spawner != null)
            {
                // The pack comes at the ring's edge, on the far side of the altar from the hero.
                Vector2 away = Altar - player.Position;
                if (away.sqrMagnitude < 1e-4f) away = Vector2.up;
                spawner.SpawnPack(Altar + away.normalized * (timings.RingRadius + 1f), followers);
            }
        }

        private void LiftCurse()
        {
            SetEffects(KeeperCurseEffects.Neutral);
            weapons?.Unsilence();
        }

        private void SetEffects(in KeeperCurseEffects e)
        {
            player.DamageTakenMultiplier = e.DamageTaken;
            player.HealingMultiplier = e.Healing;
            player.PickupRadiusMultiplier = e.PickupRadius;
            enemies.SpeedMultiplier = e.EnemySpeed;
            enemies.Toughness = e.EnemyToughness;
            if (spawner != null) spawner.RateMultiplier = e.SpawnRate;
            if (breakService != null) breakService.Sealed = e.BreakSealed;
        }

        // ---------------- The pay ----------------

        private void PayOut(in KeeperRewardEntry reward, bool bonus)
        {
            RunBuild build = progression.Build;
            paid.Clear();
            int gold = 0;
            float heal = 0f;
            string news = null;
            switch (reward.Reward)
            {
                case KeeperReward.WeaponLevel:
                case KeeperReward.PassiveStack:
                case KeeperReward.EarlyEvolution:
                    if (!KeeperRules.PayItem(build, reward.Reward, random, scratch, paid))
                    {
                        gold += config.UnpayableGold;
                        heal += config.UnpayableHeal;
                    }
                    break;
                case KeeperReward.Gold:
                    gold += KeeperRules.Gold(config.GoldBase, config.GoldPerMinute, session.Elapsed);
                    break;
                case KeeperReward.Charge:
                    var kind = (ChargeKind)random.Next(3);
                    progression.Charges.Add(kind, 1);
                    news = $"THE KEEPER PAYS: +1 {kind.ToString().ToUpperInvariant()}";
                    break;
                case KeeperReward.FreePicks:
                    int picks = Mathf.Max(1, reward.Amount);
                    progression.GrantLevelUps(picks);
                    news = $"THE KEEPER PAYS: {picks} FREE PICKS";
                    break;
                case KeeperReward.FullBreak:
                    breakService?.FillUp();
                    progression.Charges.Add(ChargeKind.Reroll, 1);
                    progression.Charges.Add(ChargeKind.Skip, 1);
                    progression.Charges.Add(ChargeKind.Banish, 1);
                    news = "THE KEEPER PAYS: FULL BREAK, +1 OF EACH CHARGE";
                    break;
            }
            if (bonus && !KeeperRules.PayBonus(build, random, scratch, paid)) gold += config.BonusFallbackGold;

            for (int i = 0; i < paid.Count; i++) progression.ApplyEffect(paid[i]);
            if (gold > 0) session.AddGold(gold);
            if (heal > 0f) player.Heal(heal);
            progression.NotifyBuildChanged();

            bool shown = reward.Reward == KeeperReward.BossChest && chests != null && chests.OpenForKeeper(ChestKind.Boss, paid, gold);
            if (!shown && paid.Count > 0 && chests != null) shown = chests.ShowKeeperPay(paid, gold, heal);
            if (shown)
            {
                if (news != null) OnPaidNews?.Invoke(news);
                return;
            }
            if (news == null && gold > 0) news = $"THE KEEPER PAYS: +{gold} GOLD";
            else if (gold > 0) news += $", +{gold} GOLD";
            if (news != null) OnPaidNews?.Invoke(news);
        }

        // ---------------- Look ----------------

        private void Render()
        {
            keeperBatch?.Clear();
            altarBatch?.Clear();
            ringBatch?.Clear();
            if (State == KeeperState.None) return;

            float depth = config.SinkDepth;
            float t = Mathf.Clamp01(stateAge / Mathf.Max(0.01f, config.RiseTime));
            float lift = State switch
            {
                KeeperState.Rising => -depth * (1f - t) * (1f - t),
                KeeperState.Sinking => -depth * t * t,
                KeeperState.Crumbling => -depth * t,
                _ => 0f
            };

            Camera cam = view != null ? view.View : null;
            float yaw = cam != null ? CameraRig.GroundYaw(cam.transform.right) : 0f;
            Vector2 behind = cam != null ? GroundPlane.FromWorld(cam.transform.forward) : Vector2.up;
            behind = behind.sqrMagnitude > 1e-4f ? behind.normalized : Vector2.up;

            // GroundYaw counts counter-clockwise seen from above, Unity's yaw clockwise: -yaw lines the altar's long side up
            // with the screen, its front toward the camera.
            altarBatch?.Add(Matrix4x4.TRS(GroundPlane.ToWorld(Altar, lift), Quaternion.Euler(0f, -yaw, 0f), Vector3.one));
            keeperBatch?.Add(Altar + behind * config.KeeperBehind, view != null ? view.Yaw : 0f, clock, 0f,
                State == KeeperState.Crumbling && Mathf.Repeat(clock, 0.16f) < 0.08f, 1f, lift);

            if (Trial != null && ringBatch != null)
            {
                SpriteSheet sheet = ringBatch.Sheet;
                int frame = Mathf.Clamp(Mathf.RoundToInt(Trial.Progress * (sheet.FrameCount - 1)), 0, sheet.FrameCount - 1);
                bool flash = Trial.IsOutside && Mathf.Repeat(Time.unscaledTime, config.RingFlashSeconds * 2f) < config.RingFlashSeconds;
                float scale = WeaponMath.ScaleToRadius(timings.RingRadius, sheet.WorldWidth);
                ringBatch.Add(Altar, PixelGrid.LightLayer, frame, false, flash, 0f, scale);
            }

            altarBatch?.Draw();
            keeperBatch?.Draw();
            ringBatch?.Draw();
        }

        // ---------------- Testing (the cheat panel) ----------------

        /// <summary>Testing only: a keeper rises now (an extra one: the schedule is kept). Ignored while one is up.</summary>
        public void CheatRiseNow()
        {
            if (config != null && State == KeeperState.None && session.IsRunning) Rise(false);
        }

        /// <summary>Testing only: the running trial passes now.</summary>
        public void CheatPass()
        {
            if (Trial == null || !session.IsRunning) return;
            Trial.Pass();
            Pass();
        }

        /// <summary>Testing only: the running trial breaks now.</summary>
        public void CheatBreak()
        {
            if (Trial == null || !session.IsRunning) return;
            Trial.Break();
            BreakTrial();
        }

        private string DescribeSchedule()
        {
            var parts = new string[schedule.Count];
            for (int k = 0; k < schedule.Count; k++) parts[k] = $"{schedule.TimeOf(k):0} s";
            return string.Join(", ", parts);
        }
    }
}
