using System.Collections.Generic;
using System.Text;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using Hordebreak.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hordebreak.UI
{
    /// <summary>
    /// The in-run HUD (UI Toolkit, Hud.uxml): XP bar, level, weapon and passive slots with level pips, run clock, boss
    /// health bar and arrival banner, kills and gold, health, floating damage numbers and arrows to off-screen chests;
    /// and the level-up cards, chest reveal, pause options and end-of-run overlays. It only reads gameplay state and
    /// asks services to act (choose, collect, resume, restart); gameplay never calls it.
    /// The document is bound on the first tick, after the UIDocument has built its tree.
    /// Design: GDD, "HUD and screens".
    /// </summary>
    public sealed class HudView : MonoBehaviour, IGameService, ITickService
    {
        private const int MaxChoiceButtons = 4;
        private const int MaxPips = 8;
        // A boss chest holds up to 5 items, and a graveyard keeper's boss chest adds the trial's bonus item: 6.
        private const int MaxChestItems = 6;
        private const int MaxArrows = 4;
        private const int CachedNumbers = 1000;
        // The HUD's top plates handed to the voxel shader (SH_Env_Voxel HUD_PLATE_MAX): the three top columns and the banner.
        private const int MaxHudPlates = 4;
        // Panel pixels added round each plate, so a monster's edge does not peek out solid beside the text.
        private const float HudPlatePadding = 6f;
        private static readonly int HudPlatesId = Shader.PropertyToID("_HordebreakHudPlates");
        private static readonly int HudPlateCountId = Shader.PropertyToID("_HordebreakHudPlateCount");

        private sealed class Slot
        {
            public VisualElement Root, Icon;
            public readonly VisualElement[] Pips = new VisualElement[MaxPips];
        }

        private sealed class DealCard
        {
            public Button Root;
            public Label Tag, Curse, CurseText, Reward, RewardText;
        }

        private sealed class Card
        {
            public Button Root;
            public Label Tag, Title, Text;
            public VisualElement Icon;
            public readonly VisualElement[] Pips = new VisualElement[MaxPips];
        }

        private struct Floater
        {
            public Label Label;
            public Vector3 World;
            public float Age;
            public bool Active;
        }

        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartHud;
        [SerializeField] private int tickPriority = ServicePriorities.TickHud;

        [Header("Scene")]
        [SerializeField] private UIDocument document;

        [Header("Damage numbers")]
        [SerializeField, Min(0)] private int damageNumbers = 48;
        [Tooltip("Seconds a damage number stays on screen.")]
        [SerializeField, Min(0.1f)] private float damageLife = 0.7f;
        [Tooltip("World units a damage number rises over its life.")]
        [SerializeField] private float damageRise = 0.9f;
        [Tooltip("Height above the ground a damage number starts at, per unit of enemy scale.")]
        [SerializeField] private float damageHeight = 1.3f;
        [Tooltip("Hits at or above this much damage show in the large gold style.")]
        [SerializeField] private float bigHit = 40f;

        [Header("Banner and arrows")]
        [SerializeField, Min(0.1f)] private float bannerSeconds = 3f;
        [Tooltip("Distance from the screen edge of the arrows to off-screen chests, in panel pixels.")]
        [SerializeField] private float arrowMargin = 40f;

        [Header("Break meter")]
        [Tooltip("Seconds per on or off step of the full Break meter's glow.")]
        [SerializeField, Min(0.05f)] private float breakPulseSeconds = 0.3f;

        private GameSession session;
        private PlayerService player;
        private ProgressionService progression;
        private StageService stages;
        private SaveService save;
        private ChestService chests;
        private BossService bosses;
        private EnemyService enemies;
        private CameraFollow view;
        private AudioService audioService;
        private BreakService breakService;
        private WeatherService weather;
        private KeeperService keepers;
        private SextonService sexton;
        private LanternService lanterns;
        private VisualElement dawnPanel;
        private Label loopLabel, dawnText, dawnGold;
        // What the loop label shows: the harvest's seconds left (0 none) and the loop (0 before the night).
        private int shownHarvest = -1, shownLoop = -1;
        private VisualElement dealPanel, dealsRoot, keeperBox, keeperFill;
        private Label dealHint, keeperLabel;
        private Button refuseButton;
        private readonly List<DealCard> dealCards = new List<DealCard>(2);
        // What the trial box shows: -1 not drawn, 0 hidden, 1 inside the ring, 2 outside it; and the seconds shown.
        private int shownTrial = -1, shownTrialSeconds = -1;
        private VisualElement weatherBox, weatherIcon;
        private Label weatherLabel;
        private int shownWeather = -1, shownWeatherSeconds = -1;
        private bool weatherPulse;
        private VisualElement breakBar, breakFill;
        private Label breakLabel;
        // What the Break meter shows: -1 not drawn yet, 0 hidden, 1 filling, 2 ready, 3 slow time.
        private int shownBreak = -1;
        private bool breakPulse;

        private VisualElement root, hudRoot, xpFill, healthFill, levelUpPanel, pausePanel, endPanel, chestPanel, choicesRoot;
        private VisualElement bossBox, bossFill, chestItemsRoot, damageLayer, arrowLayer, impactFlash, impactLines;
        private float impactLeft;
        private VisualElement topLeft, topCenter, topRight;
        private readonly Vector4[] hudPlates = new Vector4[MaxHudPlates];
        private Label levelLabel, timeLabel, killsLabel, goldLabel, healthLabel, endTitle, endStats, endRecord;
        private Label bossName, bossBanner, chestTitle, chestReward, levelUpHint, endGold;
        private Button collectButton, rerollButton, skipButton, banishButton;
        private VisualElement chargeRow;
        private readonly List<Slot> weaponSlots = new List<Slot>(5);
        private readonly List<Slot> passiveSlots = new List<Slot>(5);
        private readonly List<Card> cards = new List<Card>(MaxChoiceButtons);
        private readonly List<VisualElement> chestItems = new List<VisualElement>(MaxChestItems);
        private readonly VisualElement[] arrows = new VisualElement[MaxArrows];
        private Floater[] floaters = new Floater[0];
        private int nextFloater;
        private readonly string[] numbers = new string[CachedNumbers];
        private readonly StringBuilder text = new StringBuilder(128);
        private bool bound, buildDirty = true, choicesDirty;
        private OptionsPanel options;
        private float bannerTimer;
        private Enemy shownBoss;
        private float shownBossFraction = -1f;

        // Last values shown, so labels are rebuilt only when they change.
        private int shownLevel = -1, shownSeconds = -1, shownKills = -1, shownGold = -1, shownHealth = -1, shownMaxHealth = -1;
        private RunPhase shownPhase = RunPhase.Playing;
        private bool shownPaused;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            player = services.Get<PlayerService>();
            progression = services.Get<ProgressionService>();
            services.TryGet(out stages);
            services.TryGet(out save);
            services.TryGet(out chests);
            services.TryGet(out bosses);
            services.TryGet(out enemies);
            services.TryGet(out view);
            services.TryGet(out audioService);
            services.TryGet(out breakService);
            services.TryGet(out weather);
            services.TryGet(out keepers);
            services.TryGet(out sexton);
            services.TryGet(out lanterns);
            if (document == null) document = GetComponent<UIDocument>();

            progression.OnChoicesOffered += _ => choicesDirty = true;
            progression.OnBuildChanged += () => buildDirty = true;
            progression.OnChoicesChanged += MarkChoicesDirty;
            player.OnRevived += OnRevived;
            if (save != null) save.OnHeroUnlocked += OnHeroUnlocked;
            if (bosses != null) bosses.OnBossWarning += OnBossWarning;
            if (enemies != null) enemies.OnEnemyDamaged += OnEnemyDamaged;
            if (weather != null) weather.OnPhaseChanged += OnWeatherPhase;
            if (keepers != null)
            {
                keepers.OnRose += OnKeeperRose;
                keepers.OnTrialEnded += OnTrialEnded;
                keepers.OnPaidNews += OnKeeperNews;
            }
            session.OnDawn += OnDawn;
            session.OnLoopStarted += OnLoopStarted;
            if (sexton != null) sexton.OnArrived += OnSextonArrived;
            if (lanterns != null) lanterns.OnPickedUp += OnLanternPickedUp;
            if (breakService != null) breakService.OnBurstStarted += OnBurstStarted;
        }

        public void Tick(float deltaTime)
        {
            // A live-reloaded stylesheet or layout replaces the tree: bind again to the new one.
            if (bound && hudRoot.panel == null) Unbind();
            if (!bound && !TryBind()) return;

            xpFill.style.width = Length.Percent(progression.XpFraction * 100f);
            healthFill.style.width = Length.Percent(player.Health.Fraction * 100f);
            TickBreak();
            TickImpact();
            TickWeather();
            TickTrial();
            TickLoop();

            SetIfChanged(ref shownLevel, progression.Level, levelLabel, "LV ");
            SetIfChanged(ref shownKills, session.Kills, killsLabel, "");
            SetIfChanged(ref shownGold, session.Gold, goldLabel, "");

            int seconds = Mathf.FloorToInt(session.Elapsed);
            if (seconds != shownSeconds)
            {
                shownSeconds = seconds;
                timeLabel.text = FormatTime(seconds);
            }

            int health = Mathf.CeilToInt(player.Health.Current);
            int maxHealth = Mathf.CeilToInt(player.Health.Max);
            if (health != shownHealth || maxHealth != shownMaxHealth)
            {
                shownHealth = health;
                shownMaxHealth = maxHealth;
                text.Clear().Append(health).Append(" / ").Append(maxHealth);
                healthLabel.text = text.ToString();
            }

            if (buildDirty) RefreshSlots();
            if (session.Phase != shownPhase || session.IsPaused != shownPaused || choicesDirty) RefreshOverlays();
            if (session.Phase == RunPhase.Chest) collectButton.SetEnabled(chests != null && chests.CanCollect);

            TickBoss();
            TickFloaters(deltaTime);
            TickArrows();
            TickHudPlates();
        }

        // ---- Binding ----

        private bool TryBind()
        {
            VisualElement r = document != null ? document.rootVisualElement : null;
            if (r == null || r.Q("hud-root") == null) return false;
            root = r;
            hudRoot = r.Q("hud-root");

            xpFill = r.Q("xp-fill");
            healthFill = r.Q("health-fill");
            levelUpPanel = r.Q("levelup-panel");
            pausePanel = r.Q("pause-panel");
            endPanel = r.Q("end-panel");
            chestPanel = r.Q("chest-panel");
            choicesRoot = r.Q("choices");
            bossBox = r.Q("boss-box");
            topLeft = r.Q(className: "top-left");
            topCenter = r.Q(className: "top-center");
            topRight = r.Q(className: "top-right");
            bossFill = r.Q("boss-fill");
            chestItemsRoot = r.Q("chest-items");
            damageLayer = r.Q("damage-layer");
            arrowLayer = r.Q("arrow-layer");
            impactFlash = r.Q("impact-flash");
            impactLines = r.Q("impact-lines");
            levelLabel = r.Q<Label>("level-label");
            timeLabel = r.Q<Label>("time-label");
            killsLabel = r.Q<Label>("kills-label");
            goldLabel = r.Q<Label>("gold-label");
            healthLabel = r.Q<Label>("health-label");
            breakBar = r.Q("break-bar");
            breakFill = r.Q("break-fill");
            breakLabel = r.Q<Label>("break-label");
            weatherBox = r.Q("weather-box");
            weatherIcon = r.Q("weather-icon");
            weatherLabel = r.Q<Label>("weather-label");
            keeperBox = r.Q("keeper-box");
            keeperFill = r.Q("keeper-fill");
            keeperLabel = r.Q<Label>("keeper-label");
            dealPanel = r.Q("deal-panel");
            dawnPanel = r.Q("dawn-panel");
            dawnText = r.Q<Label>("dawn-text");
            dawnGold = r.Q<Label>("dawn-gold");
            loopLabel = r.Q<Label>("loop-label");
            Wire(r.Q<Button>("leave-button"), session.Leave);
            Wire(r.Q<Button>("stay-button"), session.Stay);
            dealsRoot = r.Q("deals");
            dealHint = r.Q<Label>("deal-hint");
            refuseButton = r.Q<Button>("refuse-button");
            Wire(refuseButton, () => { if (keepers != null && keepers.CanChoose) keepers.Refuse(); });
            endTitle = r.Q<Label>("end-title");
            endStats = r.Q<Label>("end-stats");
            endRecord = r.Q<Label>("end-record");
            bossName = r.Q<Label>("boss-name");
            bossBanner = r.Q<Label>("boss-banner");
            chestTitle = r.Q<Label>("chest-title");
            chestReward = r.Q<Label>("chest-reward");
            collectButton = r.Q<Button>("collect-button");
            levelUpHint = r.Q<Label>("levelup-hint");
            endGold = r.Q<Label>("end-gold");
            chargeRow = r.Q("charge-row");
            rerollButton = r.Q<Button>("reroll-button");
            skipButton = r.Q<Button>("skip-button");
            banishButton = r.Q<Button>("banish-button");
            Wire(rerollButton, () => progression.Reroll());
            Wire(skipButton, () => progression.Skip());
            Wire(banishButton, progression.ToggleBanish);

            Wire(r.Q<Button>("restart-button"), session.Restart);
            Button lobbyButton = r.Q<Button>("lobby-button");
            bool hasLobby = stages != null && stages.Catalog != null;
            lobbyButton.EnableInClassList("hidden", !hasLobby);
            if (hasLobby) Wire(lobbyButton, stages.ReturnToLobby);
            Wire(collectButton, () => { if (chests != null && chests.CanCollect) chests.Collect(); });

            BuildSlots(r.Q("weapon-slots"), weaponSlots, progression.Build != null ? progression.Build.WeaponSlots : 5);
            BuildSlots(r.Q("passive-slots"), passiveSlots, progression.Build != null ? progression.Build.PassiveSlots : 5);
            BuildCards();
            BuildChestItems();
            BuildDealCards();
            BuildFloaters();
            for (int i = 0; i < MaxArrows; i++)
            {
                arrows[i] = new VisualElement { pickingMode = PickingMode.Ignore };
                arrows[i].AddToClassList("chest-arrow");
                arrows[i].style.display = DisplayStyle.None;
                arrowLayer.Add(arrows[i]);
            }

            BindPauseMenu(r);
            bound = true;
            RefreshOverlays();
            return true;
        }

        private void Unbind()
        {
            bound = false;
            buildDirty = true;
            weaponSlots.Clear();
            passiveSlots.Clear();
            cards.Clear();
            chestItems.Clear();
            dealCards.Clear();
            shownTrial = shownTrialSeconds = -1;
            shownLevel = shownSeconds = shownKills = shownGold = shownHealth = shownMaxHealth = -1;
            shownBoss = null;
            shownBreak = -1;
            shownWeather = shownWeatherSeconds = -1;
            shownHarvest = shownLoop = -1;
        }

        // ---- Dawn and endless mode (GDD: End of run and endless mode, HUD) ----

        // Under the timer: dawn's harvest counting down, then the night's loop.
        private void TickLoop()
        {
            if (loopLabel == null) return;
            int harvest = session.IsHarvest ? Mathf.CeilToInt(session.HarvestLeft) : 0;
            int loop = session.Loop;
            if (harvest == shownHarvest && loop == shownLoop) return;
            shownHarvest = harvest;
            shownLoop = loop;
            loopLabel.EnableInClassList("hidden", harvest <= 0 && loop <= 0);
            loopLabel.EnableInClassList("loop-label--harvest", harvest > 0);
            loopLabel.text = harvest > 0 ? "HARVEST " + harvest : "LOOP " + loop;
        }

        private void FillDawn()
        {
            dawnText.text = "The horde is ash. Leave with the win, or stay the night: the waves come round again, tougher " +
                            "and richer each loop, until the Sexton comes for you.";
            bool banks = save != null && stages != null && !stages.IsLobby;
            Show(dawnGold, banks);
            if (banks) dawnGold.text = $"The win banks +{save.WinGoldNow()} gold either way";
        }

        private void OnDawn()
        {
            if (bound) ShowBanner("DAWN BREAKS", true);
        }

        private void OnLoopStarted(int loop)
        {
            if (bound && loop > 1) ShowBanner("LOOP " + loop + ": THE DEAD GROW STRONGER", false);
        }

        private void OnSextonArrived()
        {
            if (bound) ShowBanner("THE SEXTON COMES", false, sextonNews: true);
        }

        private void OnLanternPickedUp(LanternDrop drop)
        {
            if (bound && drop == LanternDrop.Vacuum) ShowBanner("THE VACUUM!", true);
        }

        // The weather under the timer (GDD: Weather system, HUD): during the warning its icon and a countdown, pulsing
        // unless Reduce flashing is on; while it blows its name; nothing when the sky is clear.
        private void TickWeather()
        {
            if (weatherBox == null) return;
            WeatherPhase phase = weather != null && weather.Enabled ? weather.Now.Phase : WeatherPhase.Clear;
            int state = (int)phase + 3 * (int)(weather != null ? weather.Kind : WeatherKind.None); // a new kind (the cheat) redraws too
            if (state != shownWeather)
            {
                shownWeather = state;
                shownWeatherSeconds = -1;
                weatherBox.EnableInClassList("hidden", phase == WeatherPhase.Clear);
                weatherBox.EnableInClassList("weather-box--warning", phase == WeatherPhase.Warning);
                if (phase == WeatherPhase.Clear) return;
                Texture2D icon = weather.Settings.Icon;
                weatherIcon.style.backgroundImage = icon != null ? new StyleBackground(icon) : new StyleBackground(StyleKeyword.None);
                if (phase == WeatherPhase.Active) weatherLabel.text = weather.Settings.DisplayName.ToUpperInvariant();
            }
            if (phase != WeatherPhase.Warning)
            {
                SetWeatherPulse(false);
                return;
            }
            int seconds = Mathf.CeilToInt(weather.Now.SecondsToNext);
            if (seconds != shownWeatherSeconds)
            {
                shownWeatherSeconds = seconds;
                text.Clear().Append(weather.Settings.DisplayName.ToUpperInvariant()).Append(" IN ").Append(seconds);
                weatherLabel.text = text.ToString();
            }
            bool steady = save != null && save.Settings.flashes < 0.5f;
            SetWeatherPulse(!steady && Mathf.Repeat(Time.unscaledTime, breakPulseSeconds * 2f) < breakPulseSeconds);
        }

        private void SetWeatherPulse(bool pulse)
        {
            if (pulse == weatherPulse) return;
            weatherPulse = pulse;
            weatherBox.EnableInClassList("weather-box--pulse", pulse);
        }

        private void OnWeatherPhase(WeatherPhase phase)
        {
            if (!bound || phase != WeatherPhase.Active || weather.Settings == null) return;
            ShowBanner(weather.Settings.DisplayName.ToUpperInvariant(), false, true);
        }

        // The Break meter above the health bar (GDD: Break the horde): it fills, then glows and names the key when full.
        // The glow pulses unless Reduce flashing is on.
        private void TickBreak()
        {
            if (breakBar == null) return;
            int state = breakService == null || !breakService.Enabled ? 0 : breakService.IsSlowing ? 3 : breakService.IsReady ? 2 : 1;
            if (state != shownBreak)
            {
                shownBreak = state;
                breakBar.EnableInClassList("hidden", state == 0);
                breakBar.EnableInClassList("break-bar--ready", state == 2);
                if (breakLabel != null)
                    breakLabel.text = state == 2 ? GameInput.KeyName(GameAction.Break).ToUpperInvariant() + "  BREAK THE HORDE" : "BREAK";
            }
            if (state == 0) return;
            breakFill.style.width = Length.Percent(state == 2 ? 100f : breakService.Fill * 100f);
            bool steady = save != null && save.Settings.flashes < 0.5f;
            bool pulse = state == 2 && !steady && Mathf.Repeat(Time.unscaledTime, breakPulseSeconds * 2f) < breakPulseSeconds;
            if (pulse == breakPulse) return;
            breakPulse = pulse;
            breakBar.EnableInClassList("break-bar--pulse", pulse);
        }

        private void OnBurstStarted()
        {
            BreakConfig config = breakService != null ? breakService.Config : null;
            impactLeft = config != null ? config.ImpactSeconds : 0f;
        }

        // The Break's impact frame (0.1): white speed lines round the screen's edge for a third of a second of real time,
        // and a white flash over its first half only. Reduce flashing scales the flash down to nothing and halves the lines.
        private void TickImpact()
        {
            if (impactFlash == null || impactLines == null) return;
            BreakConfig config = breakService != null ? breakService.Config : null;
            if (impactLeft <= 0f || config == null || config.ImpactSeconds <= 0f)
            {
                impactFlash.style.display = DisplayStyle.None;
                impactLines.style.display = DisplayStyle.None;
                return;
            }
            impactLeft -= Time.unscaledDeltaTime;
            float left = Mathf.Clamp01(impactLeft / config.ImpactSeconds);
            float flashes = save != null ? save.Settings.flashes : 1f;
            impactFlash.style.display = DisplayStyle.Flex;
            impactLines.style.display = DisplayStyle.Flex;
            float flash = Mathf.Clamp01(left * 2f - 1f);
            impactFlash.style.opacity = config.ImpactFlash * flashes * flash * flash;
            impactLines.style.opacity = Mathf.Lerp(0.5f, 1f, flashes) * left;
            float grow = 1f + 0.12f * (1f - left);
            impactLines.style.scale = new Scale(new Vector2(grow, grow));
        }

        private void Wire(Button button, System.Action action)
        {
            if (button == null) return;
            button.clicked += () =>
            {
                PlayUi(audioService != null && audioService.Config != null ? audioService.Config.UiClick : null);
                action();
            };
            button.RegisterCallback<PointerEnterEvent>(_ =>
                PlayUi(audioService != null && audioService.Config != null ? audioService.Config.UiHover : null));
        }

        private void PlayUi(SfxCue cue)
        {
            if (audioService != null && cue != null) audioService.Play(cue);
        }

        private static Slot NewSlot()
        {
            var slot = new Slot { Root = new VisualElement { pickingMode = PickingMode.Ignore } };
            slot.Root.AddToClassList("slot");
            slot.Icon = new VisualElement { pickingMode = PickingMode.Ignore };
            slot.Icon.AddToClassList("slot-icon");
            slot.Root.Add(slot.Icon);
            var pips = new VisualElement { pickingMode = PickingMode.Ignore };
            pips.AddToClassList("pips");
            for (int p = 0; p < MaxPips; p++)
            {
                slot.Pips[p] = new VisualElement { pickingMode = PickingMode.Ignore };
                slot.Pips[p].AddToClassList("pip");
                pips.Add(slot.Pips[p]);
            }
            slot.Root.Add(pips);
            return slot;
        }

        private static void BuildSlots(VisualElement row, List<Slot> slots, int count)
        {
            for (int i = 0; i < count; i++)
            {
                Slot slot = NewSlot();
                row.Add(slot.Root);
                slots.Add(slot);
            }
        }

        private void BuildCards()
        {
            for (int i = 0; i < MaxChoiceButtons; i++)
            {
                int index = i;
                var card = new Card { Root = new Button() };
                card.Root.AddToClassList("choice");
                card.Root.AddToClassList("choice--card");
                card.Root.style.display = DisplayStyle.None;
                Wire(card.Root, () => progression.Choose(index));

                card.Tag = new Label { pickingMode = PickingMode.Ignore };
                card.Tag.AddToClassList("card-tag");
                card.Icon = new VisualElement { pickingMode = PickingMode.Ignore };
                card.Icon.AddToClassList("card-icon");
                card.Title = new Label { pickingMode = PickingMode.Ignore };
                card.Title.AddToClassList("card-title");
                card.Text = new Label { pickingMode = PickingMode.Ignore };
                card.Text.AddToClassList("card-text");
                var pips = new VisualElement { pickingMode = PickingMode.Ignore };
                pips.AddToClassList("card-pips");
                for (int p = 0; p < MaxPips; p++)
                {
                    card.Pips[p] = new VisualElement { pickingMode = PickingMode.Ignore };
                    card.Pips[p].AddToClassList("pip");
                    pips.Add(card.Pips[p]);
                }

                card.Root.Add(card.Tag);
                card.Root.Add(card.Icon);
                card.Root.Add(card.Title);
                card.Root.Add(card.Text);
                card.Root.Add(pips);
                choicesRoot.Add(card.Root);
                cards.Add(card);
            }
        }

        private void BuildChestItems()
        {
            for (int i = 0; i < MaxChestItems; i++)
            {
                var item = new VisualElement { pickingMode = PickingMode.Ignore };
                item.AddToClassList("chest-item");
                Slot slot = NewSlot();
                item.Add(slot.Root);
                var name = new Label { pickingMode = PickingMode.Ignore };
                name.AddToClassList("chest-item-name");
                var level = new Label { pickingMode = PickingMode.Ignore };
                level.AddToClassList("chest-item-level");
                item.Add(name);
                item.Add(level);
                item.userData = slot;
                item.style.display = DisplayStyle.None;
                chestItemsRoot.Add(item);
                chestItems.Add(item);
            }
        }

        private void BuildFloaters()
        {
            for (int i = 0; i < CachedNumbers; i++) numbers[i] = i.ToString();
            floaters = new Floater[damageNumbers];
            for (int i = 0; i < floaters.Length; i++)
            {
                var label = new Label { pickingMode = PickingMode.Ignore };
                label.AddToClassList("damage-number");
                label.style.display = DisplayStyle.None;
                damageLayer.Add(label);
                floaters[i].Label = label;
            }
        }

        // ---- Slots ----

        private void RefreshSlots()
        {
            buildDirty = false;
            RunBuild build = progression.Build;
            if (build == null) return;

            for (int i = 0; i < weaponSlots.Count; i++)
            {
                WeaponDefinition weapon = i < build.Weapons.Count ? build.Weapons[i] : null;
                int max = RunBuild.MaxLevelOf(weapon);
                ShowSlot(weaponSlots[i], weapon != null ? weapon.Icon : null, build.LevelOf(weapon), max, -1);
                weaponSlots[i].Root.EnableInClassList("slot--evolved", weapon != null && weapon.IsEvolution);
            }
            for (int i = 0; i < passiveSlots.Count; i++)
            {
                UpgradeDefinition passive = i < build.Passives.Count ? build.Passives[i] : null;
                ShowSlot(passiveSlots[i], passive != null ? passive.Icon : null, build.StacksOf(passive), build.PassiveCap(passive), -1);
            }
        }

        private static void ShowSlot(Slot slot, Texture2D icon, int level, int max, int newPip)
        {
            slot.Root.EnableInClassList("slot--empty", icon == null);
            slot.Icon.style.backgroundImage = icon != null ? new StyleBackground(icon) : new StyleBackground(StyleKeyword.None);
            ShowPips(slot.Pips, icon != null ? level : 0, icon != null ? max : 0, newPip);
        }

        private static void ShowPips(VisualElement[] pips, int level, int max, int newPip)
        {
            for (int p = 0; p < pips.Length; p++)
            {
                bool used = p < max;
                pips[p].style.display = used ? DisplayStyle.Flex : DisplayStyle.None;
                pips[p].EnableInClassList("pip--lit", p < level && p != newPip);
                pips[p].EnableInClassList("pip--new", p == newPip);
            }
        }

        // ---- Overlays ----

        private void RefreshOverlays()
        {
            // The options are written once, when the pause screen closes.
            bool wasPaused = shownPhase == RunPhase.Playing && shownPaused;
            bool isPaused = session.Phase == RunPhase.Playing && session.IsPaused;
            if (wasPaused && !isPaused) options?.Commit();
            if (!wasPaused && isPaused) options?.Open();

            shownPhase = session.Phase;
            shownPaused = session.IsPaused;
            choicesDirty = false;

            ShowPopup(levelUpPanel, session.Phase == RunPhase.LevelUp);
            ShowPopup(chestPanel, session.Phase == RunPhase.Chest);
            if (dealPanel != null) ShowPopup(dealPanel, session.Phase == RunPhase.Deal);
            if (dawnPanel != null) ShowPopup(dawnPanel, session.Phase == RunPhase.Dawn);
            ShowPopup(pausePanel, isPaused);
            ShowPopup(endPanel, RunPhaseRules.IsOver(session.Phase));
            // Under an open overlay the timer, trial, weather and boss bar step aside (Hud.uss .hud-root--menu): seen
            // through the dim backdrop they collided with the overlay's own title.
            hudRoot?.EnableInClassList("hud-root--menu", isPaused || session.Phase == RunPhase.LevelUp
                || session.Phase == RunPhase.Chest || session.Phase == RunPhase.Deal || session.Phase == RunPhase.Dawn
                || RunPhaseRules.IsOver(session.Phase));

            if (session.Phase == RunPhase.LevelUp) FillChoices();
            if (session.Phase == RunPhase.Chest || session.Phase == RunPhase.Deal || session.Phase == RunPhase.Dawn)
            {
                // These panels carry their own titles: a banner still fading (a keeper rising, a trial passed) would show
                // through them.
                bannerTimer = 0f;
                bossBanner.AddToClassList("hidden");
            }
            if (session.Phase == RunPhase.Chest) FillChest();
            if (session.Phase == RunPhase.Deal) FillDeals();
            if (session.Phase == RunPhase.Dawn && dawnPanel != null) FillDawn();
            if (RunPhaseRules.IsOver(session.Phase)) FillEnd();
        }

        private void FillChoices()
        {
            IReadOnlyList<UpgradeOffer> choices = progression.Choices;
            for (int i = 0; i < cards.Count; i++)
            {
                Card card = cards[i];
                bool used = i < choices.Count;
                card.Root.style.display = used ? DisplayStyle.Flex : DisplayStyle.None;
                if (!used) continue;

                UpgradeOffer offer = choices[i];
                card.Tag.text = $"{i + 1}  ·  {KindLabel(offer.Kind)}";
                card.Title.text = offer.Title;
                card.Text.text = offer.Description;
                Texture2D icon = offer.Icon;
                card.Icon.style.backgroundImage = icon != null ? new StyleBackground(icon) : new StyleBackground(StyleKeyword.None);
                bool levelled = offer.Kind != OfferKind.Fallback && offer.Kind != OfferKind.Evolution;
                ShowPips(card.Pips, levelled ? offer.Level : 0, levelled ? offer.MaxLevel : 0, levelled ? offer.Level - 1 : -1);
                card.Root.EnableInClassList("card--evolution", offer.Kind == OfferKind.Evolution);
                bool banishable = RunBuild.CanBanish(offer);
                card.Root.EnableInClassList("card--banish", progression.BanishMode && banishable);
                card.Root.EnableInClassList("card--nobanish", progression.BanishMode && !banishable);
            }
            FillCharges();
        }

        // Reroll, Skip and Banish under the cards, each with its key and the charges left; a button with none hides.
        private void FillCharges()
        {
            RunCharges charges = progression.Charges;
            int rerolls = charges.Count(ChargeKind.Reroll);
            int skips = charges.Count(ChargeKind.Skip);
            int banishes = charges.Count(ChargeKind.Banish);
            ShowCharge(rerollButton, "Reroll", GameAction.Reroll, rerolls);
            ShowCharge(skipButton, "Skip", GameAction.Skip, skips);
            ShowCharge(banishButton, progression.BanishMode ? "Cancel" : "Banish", GameAction.Banish, banishes);
            banishButton.EnableInClassList("charge-button--on", progression.BanishMode);
            Show(chargeRow, rerolls + skips + banishes > 0);

            bool banishing = progression.BanishMode;
            levelUpHint.EnableInClassList("overlay-hint--warn", banishing);
            levelUpHint.text = banishing
                ? $"BANISH: pick a card to remove it from this run.   {GameInput.KeyName(GameAction.Banish)} to cancel"
                : $"Choose an upgrade: click, or press {GameInput.KeyName(GameAction.Card1)}, {GameInput.KeyName(GameAction.Card2)}, {GameInput.KeyName(GameAction.Card3)}";
        }

        private static void ShowCharge(Button button, string name, GameAction action, int count)
        {
            Show(button, count > 0);
            if (count > 0) button.text = $"{name} ({GameInput.KeyName(action)})  x{count}";
        }

        private void MarkChoicesDirty() => choicesDirty = true;

        private static string KindLabel(OfferKind kind)
        {
            switch (kind)
            {
                case OfferKind.NewWeapon: return "NEW WEAPON";
                case OfferKind.WeaponLevel: return "WEAPON LEVEL";
                case OfferKind.NewPassive: return "NEW PASSIVE";
                case OfferKind.PassiveLevel: return "PASSIVE LEVEL";
                case OfferKind.Evolution: return "EVOLUTION";
                default: return "BONUS";
            }
        }

        private void FillChest()
        {
            if (chests == null) return;
            chestTitle.text = chests.RevealFromKeeper ? "THE KEEPER PAYS"
                : chests.RevealKind == ChestKind.Boss ? "BOSS CHEST" : "ELITE CHEST";
            IReadOnlyList<UpgradeOffer> items = chests.RevealItems;
            for (int i = 0; i < chestItems.Count; i++)
            {
                VisualElement item = chestItems[i];
                bool used = i < items.Count;
                item.style.display = used ? DisplayStyle.Flex : DisplayStyle.None;
                if (!used) continue;

                UpgradeOffer offer = items[i];
                var slot = (Slot)item.userData;
                bool levelled = offer.Kind != OfferKind.Fallback && offer.Kind != OfferKind.Evolution;
                ShowSlot(slot, offer.Icon, levelled ? offer.Level : 0, levelled ? offer.MaxLevel : 0, levelled ? offer.Level - 1 : -1);
                slot.Root.EnableInClassList("slot--evolved", offer.Kind == OfferKind.Evolution);
                item.Q<Label>(className: "chest-item-name").text = offer.Title;
                item.Q<Label>(className: "chest-item-level").text = offer.Kind == OfferKind.Evolution ? "EVOLVED!"
                    : levelled ? $"Lv {offer.Level}" : KindLabel(offer.Kind);
            }

            text.Clear();
            if (chests.RevealGold > 0) text.Append('+').Append(chests.RevealGold).Append(" gold");
            if (chests.RevealHeal > 0f)
            {
                if (text.Length > 0) text.Append("   ·   ");
                text.Append('+').Append(Mathf.RoundToInt(chests.RevealHeal)).Append(" health");
            }
            if (chests.RevealRerolls > 0)
            {
                if (text.Length > 0) text.Append("   ·   ");
                text.Append('+').Append(chests.RevealRerolls).Append(chests.RevealRerolls == 1 ? " reroll" : " rerolls");
            }
            chestReward.text = text.ToString();
            collectButton.SetEnabled(chests.CanCollect);
        }

        private void FillEnd()
        {
            bool won = session.Phase == RunPhase.Won;
            bool night = session.Endless;
            endTitle.text = night ? "THE NIGHT IS OVER" : won ? "YOU SURVIVED" : "YOU FELL";
            bool onStage = stages != null && stages.Stage != null && !stages.IsLobby;
            if (onStage) endTitle.text += "\n<size=26>" + stages.Stage.DisplayName + "</size>";
            endStats.text = night
                ? $"Time {FormatTime(Mathf.FloorToInt(session.Elapsed))}   ·   Loop {session.Loop}   ·   Level {progression.Level}   ·   Kills {session.Kills}"
                : $"Time {FormatTime(Mathf.FloorToInt(session.Elapsed))}   ·   Level {progression.Level}   ·   Kills {session.Kills}   ·   Gold {session.Gold}";

            bool hasRecord = onStage && save != null;
            endRecord.EnableInClassList("hidden", !hasRecord);
            endRecord.EnableInClassList("end-record--new", hasRecord && save.NewBest);
            if (hasRecord && night)
            {
                endRecord.text = save.NewBest ? "NEW LONGEST NIGHT!" : $"Longest night {FormatTime(Mathf.FloorToInt(save.LongestNight(stages.Stage)))}";
            }
            else if (hasRecord)
            {
                endRecord.text = save.NewBest ? "NEW BEST TIME!" : $"Best {FormatTime(Mathf.FloorToInt(save.BestSeconds(stages.Stage)))}";
            }

            // Gold banked for the shop: what was picked up, plus the run's kills and time (SaveService.LastRunBonus).
            bool banked = onStage && save != null && save.LastRunGold > 0;
            Show(endGold, banked);
            if (banked && night)
            {
                endGold.text = $"+{save.LastRunGold} gold banked for the night  (the win's was banked at dawn)";
            }
            else if (banked)
            {
                endGold.text = save.LastRunBonus > 0
                    ? $"+{save.LastRunGold} gold banked for the shop  ({save.LastRunBonus} for the run)"
                    : $"+{save.LastRunGold} gold banked for the shop";
            }
        }

        // ---- Graveyard keepers (GDD: Graveyard keepers, HUD) ----

        private void BuildDealCards()
        {
            if (dealsRoot == null) return;
            for (int i = 0; i < 2; i++)
            {
                int index = i;
                var card = new DealCard { Root = new Button() };
                card.Root.AddToClassList("choice");
                card.Root.AddToClassList("choice--deal");
                Wire(card.Root, () => { if (keepers != null && keepers.CanChoose) keepers.Take(index); });
                card.Tag = DealLabel("deal-tag");
                card.Curse = DealLabel("deal-curse");
                card.CurseText = DealLabel("deal-text");
                card.Reward = DealLabel("deal-reward");
                card.RewardText = DealLabel("deal-text");
                Label curseHeading = DealLabel("deal-heading");
                curseHeading.text = "THE CURSE";
                Label rewardHeading = DealLabel("deal-heading");
                rewardHeading.text = "THE REWARD";
                card.Root.Add(card.Tag);
                card.Root.Add(curseHeading);
                card.Root.Add(card.Curse);
                card.Root.Add(card.CurseText);
                card.Root.Add(rewardHeading);
                card.Root.Add(card.Reward);
                card.Root.Add(card.RewardText);
                dealsRoot.Add(card.Root);
                dealCards.Add(card);
            }
        }

        private static Label DealLabel(string className)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList(className);
            return label;
        }

        private void FillDeals()
        {
            if (keepers == null) return;
            for (int i = 0; i < dealCards.Count; i++)
            {
                DealCard card = dealCards[i];
                KeeperDeal deal = keepers.DealAt(i);
                Show(card.Root, deal.IsValid);
                if (!deal.IsValid) continue;
                string key = GameInput.KeyName(i == 0 ? GameAction.Card1 : GameAction.Card2);
                card.Tag.text = $"{key}  ·  {(deal.Tier == DealTier.Heavy ? "HEAVY" : "LIGHT")} DEAL  ·  {Mathf.RoundToInt(keepers.TrialTime(deal.Tier))} s";
                card.Curse.text = KeeperRules.NameOf(deal.Curse.Curse);
                card.CurseText.text = KeeperRules.Describe(deal.Curse);
                card.Reward.text = KeeperRules.NameOf(deal.Reward.Reward);
                card.RewardText.text = KeeperRules.Describe(deal.Reward, keepers.DealGold);
            }
            if (dealHint != null)
                dealHint.text = $"Take a deal, then hold the ring round the altar until the trial ends.\n" +
                                $"Click, or press {GameInput.KeyName(GameAction.Card1)} or {GameInput.KeyName(GameAction.Card2)}.   " +
                                $"Refuse: {GameInput.KeyName(GameAction.Skip)}";
            if (refuseButton != null) refuseButton.text = $"Refuse ({GameInput.KeyName(GameAction.Skip)})";
        }

        // The trial under the timer: the curse's name and the seconds left over a draining bar; red while the hero is
        // outside the ring.
        private void TickTrial()
        {
            if (keeperBox == null) return;
            KeeperTrial trial = keepers != null ? keepers.Trial : null;
            int state = trial == null ? 0 : trial.IsOutside ? 2 : 1;
            int seconds = trial != null ? Mathf.CeilToInt(trial.Remaining) : -1;
            if (state != shownTrial)
            {
                shownTrial = state;
                shownTrialSeconds = -1;
                Show(keeperBox, state != 0);
                keeperBox.EnableInClassList("keeper-box--outside", state == 2);
            }
            if (state == 0) return;
            keeperFill.style.width = Length.Percent((1f - trial.Progress) * 100f);
            if (seconds == shownTrialSeconds) return;
            shownTrialSeconds = seconds;
            text.Clear().Append(KeeperRules.NameOf(trial.Deal.Curse.Curse).ToUpperInvariant()).Append("   ").Append(seconds);
            keeperLabel.text = text.ToString();
        }

        private void OnKeeperRose()
        {
            if (bound) ShowBanner("A KEEPER RISES", false, false, true);
        }

        private void OnTrialEnded(bool passed)
        {
            if (bound) ShowBanner(passed ? "TRIAL PASSED" : "THE TRIAL IS BROKEN", passed, false, !passed);
        }

        private void OnKeeperNews(string news)
        {
            if (bound) ShowBanner(news, true, false, true);
        }

        // ---- Boss ----

        private void OnBossWarning(EnemyDefinition boss)
        {
            if (!bound || boss == null) return;
            ShowBanner(boss.DisplayName.ToUpperInvariant() + " APPROACHES", false);
        }

        private void OnHeroUnlocked(HeroDefinition hero)
        {
            if (bound && hero != null) ShowBanner("NEW HERO: " + hero.DisplayName.ToUpperInvariant(), true);
        }

        private void OnRevived()
        {
            if (bound) ShowBanner("SECOND WIND!", true);
        }

        private void ShowBanner(string message, bool good, bool weatherNews = false, bool keeperNews = false, bool sextonNews = false)
        {
            // The Sexton comes as loop 3 starts, with its warden and maybe weather: his banner is not covered while it shows.
            if (!sextonNews && bannerTimer > 0f && bossBanner.ClassListContains("boss-banner--sexton")) return;
            bossBanner.text = message;
            bossBanner.EnableInClassList("boss-banner--sexton", sextonNews);
            bossBanner.EnableInClassList("boss-banner--good", good);
            bossBanner.EnableInClassList("boss-banner--weather", weatherNews);
            bossBanner.EnableInClassList("boss-banner--keeper", keeperNews);
            bossBanner.RemoveFromClassList("hidden");
            bannerTimer = bannerSeconds;
        }

        private void TickBoss()
        {
            if (bannerTimer > 0f)
            {
                bannerTimer -= Time.unscaledDeltaTime;
                if (bannerTimer <= 0f) bossBanner.AddToClassList("hidden");
            }

            Enemy boss = bosses != null ? bosses.Featured : null;
            if (boss != null && !boss.Alive) boss = null;
            if (boss != shownBoss)
            {
                shownBoss = boss;
                shownBossFraction = -1f;
                bossBox.EnableInClassList("hidden", boss == null);
                if (boss != null) bossName.text = boss.Definition.DisplayName;
            }
            if (boss == null) return;

            float fraction = boss.MaxHealth > 0f ? Mathf.Clamp01(boss.Health / boss.MaxHealth) : 0f;
            if (!Mathf.Approximately(fraction, shownBossFraction))
            {
                shownBossFraction = fraction;
                bossFill.style.width = Length.Percent(fraction * 100f);
            }
        }

        // ---- Damage numbers ----

        private const float MaxShownDamage = 999999f;

        private void OnEnemyDamaged(Enemy enemy, float amount)
        {
            if (!bound || floaters.Length == 0 || enemy == null || amount < 0.5f) return;
            if (save != null && !save.Settings.damageNumbers) return;

            ref Floater f = ref floaters[nextFloater];
            nextFloater = (nextFloater + 1) % floaters.Length;
            // Capped: a cheat's kill-all hits for float.MaxValue, which would overflow an int.
            int value = Mathf.RoundToInt(Mathf.Min(amount, MaxShownDamage));
            f.Label.text = value < CachedNumbers ? numbers[value] : value.ToString();
            f.Label.EnableInClassList("damage-number--big", amount >= bigHit);
            f.World = GroundPlane.ToWorld(enemy.Position, damageHeight * Mathf.Max(0.5f, enemy.Scale));
            f.Age = 0f;
            f.Active = true;
            f.Label.style.display = DisplayStyle.Flex;
        }

        private void TickFloaters(float deltaTime)
        {
            Camera cam = view != null ? view.View : null;
            IPanel panel = root.panel;
            for (int i = 0; i < floaters.Length; i++)
            {
                ref Floater f = ref floaters[i];
                if (!f.Active) continue;
                f.Age += deltaTime;
                if (f.Age >= damageLife || cam == null || panel == null)
                {
                    f.Active = false;
                    f.Label.style.display = DisplayStyle.None;
                    continue;
                }
                float t = f.Age / damageLife;
                Vector3 world = f.World + Vector3.up * (damageRise * t);
                Vector2 at = RuntimePanelUtils.CameraTransformWorldToPanel(panel, world, cam);
                f.Label.style.left = at.x;
                f.Label.style.top = at.y;
                f.Label.style.opacity = 1f - t * t;
            }
        }

        // ---- Chest arrows ----

        private void TickArrows()
        {
            Camera cam = view != null ? view.View : null;
            Rect area = root.layout;
            int used = 0;
            if (cam != null && area.width > 0f && session.Phase == RunPhase.Playing)
            {
                // A calling keeper first (GDD: Graveyard keepers), in violet; then the chests.
                // The Sexton above all (GDD: End of run and endless mode), in bone white.
                if (sexton != null && sexton.IsComing) PlaceArrow(cam, area, sexton.Position, false, true, ref used);
                if (keepers != null && keepers.IsCalling) PlaceArrow(cam, area, keepers.Altar, true, false, ref used);
                for (int i = 0; chests != null && i < chests.Count && used < MaxArrows; i++)
                {
                    Chest chest = chests.ChestAt(i);
                    if (!chest.Opened) PlaceArrow(cam, area, chest.Position, false, false, ref used);
                }
            }
            for (int i = used; i < MaxArrows; i++) arrows[i].style.display = DisplayStyle.None;
        }

        // An arrow at the screen's edge toward a ground point off screen; nothing while the point is on screen.
        private void PlaceArrow(Camera cam, Rect area, Vector2 ground, bool keeper, bool sextonArrow, ref int used)
        {
            Vector3 vp = cam.WorldToViewportPoint(GroundPlane.ToWorld(ground, 0.5f));
            bool behind = vp.z < 0f;
            if (!behind && vp.x > 0.02f && vp.x < 0.98f && vp.y > 0.02f && vp.y < 0.98f) return;

            Vector2 dir = new Vector2(vp.x - 0.5f, 0.5f - vp.y);
            if (behind) dir = -dir;
            dir.x *= area.width;
            dir.y *= area.height;
            if (dir.sqrMagnitude < 0.0001f) return;
            float halfW = area.width * 0.5f - arrowMargin, halfH = area.height * 0.5f - arrowMargin;
            float scale = Mathf.Min(halfW / Mathf.Max(Mathf.Abs(dir.x), 0.001f), halfH / Mathf.Max(Mathf.Abs(dir.y), 0.001f));
            Vector2 at = new Vector2(area.width * 0.5f, area.height * 0.5f) + dir * scale;

            VisualElement arrow = arrows[used++];
            arrow.style.display = DisplayStyle.Flex;
            arrow.EnableInClassList("keeper-arrow", keeper);
            arrow.EnableInClassList("sexton-arrow", sextonArrow);
            arrow.style.left = at.x;
            arrow.style.top = at.y;
            arrow.style.rotate = new Rotate(Angle.Degrees(Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg));
        }

        // ---- Under the HUD ----

        // Characters fade where they pass under the HUD's top plates (0.1 polish): the screen rectangles of what each top
        // column and the banner show go to the voxel shader, which dithers away part of a character inside them.
        private void TickHudPlates()
        {
            Rect screen = root.worldBound;
            int count = 0;
            if (screen.width > 0f && screen.height > 0f)
            {
                AddPlate(topLeft, screen, true, ref count);
                AddPlate(topCenter, screen, true, ref count);
                AddPlate(topRight, screen, true, ref count);
                AddPlate(bossBanner, screen, false, ref count);
            }
            Shader.SetGlobalVectorArray(HudPlatesId, hudPlates);
            Shader.SetGlobalFloat(HudPlateCountId, count);
        }

        // The bounds of what an element shows (its shown children's, for a column), in viewport units, y up.
        private void AddPlate(VisualElement element, Rect screen, bool column, ref int count)
        {
            if (count >= MaxHudPlates || !IsShown(element)) return;
            Rect bounds = element.worldBound;
            if (column)
            {
                bool any = false;
                for (int i = 0; i < element.childCount; i++)
                {
                    VisualElement child = element[i];
                    if (!IsShown(child)) continue;
                    Rect b = child.worldBound;
                    bounds = any ? Rect.MinMaxRect(Mathf.Min(bounds.xMin, b.xMin), Mathf.Min(bounds.yMin, b.yMin),
                        Mathf.Max(bounds.xMax, b.xMax), Mathf.Max(bounds.yMax, b.yMax)) : b;
                    any = true;
                }
                if (!any) return;
            }
            if (bounds.width <= 0f || bounds.height <= 0f) return;
            float xMin = (bounds.xMin - HudPlatePadding - screen.xMin) / screen.width;
            float xMax = (bounds.xMax + HudPlatePadding - screen.xMin) / screen.width;
            float yTop = (bounds.yMin - HudPlatePadding - screen.yMin) / screen.height;
            float yBottom = (bounds.yMax + HudPlatePadding - screen.yMin) / screen.height;
            hudPlates[count++] = new Vector4(xMin, 1f - yBottom, xMax, 1f - yTop);
        }

        private static bool IsShown(VisualElement element) =>
            element != null && element.resolvedStyle.display != DisplayStyle.None
            && element.resolvedStyle.visibility == Visibility.Visible && element.resolvedStyle.opacity > 0.01f;

        // ---- Pause options ----

        // Pause screen: Resume, Lobby (only where there is one), and the options, bound to the save file's settings.
        private void BindPauseMenu(VisualElement r)
        {
            Wire(r.Q<Button>("resume-button"), () => session.SetPaused(false));

            Button lobbyButton = r.Q<Button>("pause-lobby-button");
            if (lobbyButton != null)
            {
                bool hasLobby = stages != null && stages.Catalog != null && !stages.IsLobby;
                lobbyButton.EnableInClassList("hidden", !hasLobby);
                if (hasLobby) Wire(lobbyButton, () =>
                {
                    options?.Commit();
                    stages.ReturnToLobby();
                });
            }

            VisualElement optionsRoot = r.Q("options");
            options = optionsRoot != null ? new OptionsPanel(optionsRoot, save, Wire) : null;
        }

        // ---- Helpers ----

        private void SetIfChanged(ref int shown, int value, Label label, string prefix)
        {
            if (value == shown) return;
            shown = value;
            text.Clear().Append(prefix).Append(value);
            label.text = text.ToString();
        }

        private static void Show(VisualElement element, bool visible) => element.EnableInClassList("hidden", !visible);

        // The overlays open and close with a short fade and scale (PopupMotion).
        private static void ShowPopup(VisualElement overlay, bool visible) => PopupMotion.Set(overlay, visible);

        private static string FormatTime(int seconds) => $"{seconds / 60:00}:{seconds % 60:00}";

        private void OnDestroy()
        {
            // Shader globals outlive the scene: the lobby has no HUD plates to fade under.
            Shader.SetGlobalFloat(HudPlateCountId, 0f);
            if (bosses != null) bosses.OnBossWarning -= OnBossWarning;
            if (enemies != null) enemies.OnEnemyDamaged -= OnEnemyDamaged;
            if (progression != null) progression.OnChoicesChanged -= MarkChoicesDirty;
            if (player != null) player.OnRevived -= OnRevived;
            if (save != null) save.OnHeroUnlocked -= OnHeroUnlocked;
            if (keepers != null)
            {
                keepers.OnRose -= OnKeeperRose;
                keepers.OnTrialEnded -= OnTrialEnded;
                keepers.OnPaidNews -= OnKeeperNews;
            }
            if (session != null)
            {
                session.OnDawn -= OnDawn;
                session.OnLoopStarted -= OnLoopStarted;
            }
            if (sexton != null) sexton.OnArrived -= OnSextonArrived;
            if (lanterns != null) lanterns.OnPickedUp -= OnLanternPickedUp;
            if (breakService != null) breakService.OnBurstStarted -= OnBurstStarted;
        }
    }
}
