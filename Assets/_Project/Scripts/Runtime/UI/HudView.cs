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
    /// The in-run HUD (UI Toolkit, Hud.uxml): XP bar, level, run clock, kills, weapons, health, and the
    /// level-up, pause and end-of-run overlays (play again, or back to the lobby). It only reads gameplay state;
    /// gameplay never calls it.
    /// The document is bound on the first tick, after the UIDocument has built its tree.
    /// </summary>
    public sealed class HudView : MonoBehaviour, IGameService, ITickService
    {
        private const int MaxChoiceButtons = 4;

        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartHud;
        [SerializeField] private int tickPriority = ServicePriorities.TickHud;

        [Header("Scene")]
        [SerializeField] private UIDocument document;

        private GameSession session;
        private PlayerService player;
        private ProgressionService progression;
        private WeaponService weapons;
        private StageService stages;
        private SaveService save;
        private bool settingsDirty;

        private VisualElement xpFill, healthFill, levelUpPanel, pausePanel, endPanel, choicesRoot;
        private Label levelLabel, timeLabel, killsLabel, healthLabel, weaponsLabel, endTitle, endStats;
        private readonly List<Button> choiceButtons = new List<Button>(MaxChoiceButtons);
        private readonly StringBuilder text = new StringBuilder(128);
        private bool bound;

        // Last values shown, so labels are rebuilt only when they change.
        private int shownLevel = -1, shownSeconds = -1, shownKills = -1, shownHealth = -1, shownMaxHealth = -1, shownWeapons = -1;
        private RunPhase shownPhase = RunPhase.Playing;
        private bool shownPaused, choicesDirty;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            player = services.Get<PlayerService>();
            progression = services.Get<ProgressionService>();
            weapons = services.Get<WeaponService>();
            services.TryGet(out stages);
            services.TryGet(out save);
            if (document == null) document = GetComponent<UIDocument>();

            progression.OnChoicesOffered += _ => choicesDirty = true;
        }

        public void Tick(float deltaTime)
        {
            if (!bound && !TryBind()) return;

            xpFill.style.width = Length.Percent(progression.XpFraction * 100f);
            healthFill.style.width = Length.Percent(player.Health.Fraction * 100f);

            SetIfChanged(ref shownLevel, progression.Level, levelLabel, "LV ");
            SetIfChanged(ref shownKills, session.Kills, killsLabel, "Kills ");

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

            if (weapons.Owned.Count != shownWeapons)
            {
                shownWeapons = weapons.Owned.Count;
                text.Clear();
                for (int i = 0; i < weapons.Owned.Count; i++)
                {
                    if (i > 0) text.Append("   ·   ");
                    text.Append(weapons.Owned[i].DisplayName);
                }
                weaponsLabel.text = text.ToString();
            }

            if (session.Phase != shownPhase || session.IsPaused != shownPaused || choicesDirty) RefreshOverlays();
        }

        private bool TryBind()
        {
            VisualElement root = document != null ? document.rootVisualElement : null;
            if (root == null || root.Q("hud-root") == null) return false;

            xpFill = root.Q("xp-fill");
            healthFill = root.Q("health-fill");
            levelUpPanel = root.Q("levelup-panel");
            pausePanel = root.Q("pause-panel");
            endPanel = root.Q("end-panel");
            choicesRoot = root.Q("choices");
            levelLabel = root.Q<Label>("level-label");
            timeLabel = root.Q<Label>("time-label");
            killsLabel = root.Q<Label>("kills-label");
            healthLabel = root.Q<Label>("health-label");
            weaponsLabel = root.Q<Label>("weapons-label");
            endTitle = root.Q<Label>("end-title");
            endStats = root.Q<Label>("end-stats");
            root.Q<Button>("restart-button").clicked += session.Restart;
            Button lobbyButton = root.Q<Button>("lobby-button");
            if (lobbyButton != null)
            {
                bool hasLobby = stages != null && stages.Catalog != null;
                lobbyButton.EnableInClassList("hidden", !hasLobby);
                if (hasLobby) lobbyButton.clicked += stages.ReturnToLobby;
            }

            BindPauseMenu(root);

            for (int i = 0; i < MaxChoiceButtons; i++)
            {
                int index = i;
                var button = new Button(() => progression.Choose(index));
                button.AddToClassList("choice");
                button.style.display = DisplayStyle.None;
                choicesRoot.Add(button);
                choiceButtons.Add(button);
            }

            bound = true;
            RefreshOverlays();
            return true;
        }

        private void RefreshOverlays()
        {
            // The options are written once, when the pause screen closes.
            bool wasPaused = shownPhase == RunPhase.Playing && shownPaused;
            bool isPaused = session.Phase == RunPhase.Playing && session.IsPaused;
            if (wasPaused && !isPaused && settingsDirty && save != null)
            {
                settingsDirty = false;
                save.SaveSettings();
            }

            shownPhase = session.Phase;
            shownPaused = session.IsPaused;
            choicesDirty = false;

            Show(levelUpPanel, session.Phase == RunPhase.LevelUp);
            Show(pausePanel, session.Phase == RunPhase.Playing && session.IsPaused);
            Show(endPanel, RunPhaseRules.IsOver(session.Phase));

            if (session.Phase == RunPhase.LevelUp) FillChoices();
            if (RunPhaseRules.IsOver(session.Phase))
            {
                endTitle.text = session.Phase == RunPhase.Won ? "YOU SURVIVED" : "YOU FELL";
                if (stages != null && stages.Stage != null) endTitle.text += "\n<size=26>" + stages.Stage.DisplayName + "</size>";
                endStats.text = $"Time {FormatTime(Mathf.FloorToInt(session.Elapsed))}   ·   Level {progression.Level}   ·   Kills {session.Kills}";
            }
        }

        // Pause screen: Resume, Lobby (only where there is one), and the options, bound to the save file's settings.
        private void BindPauseMenu(VisualElement root)
        {
            Button resume = root.Q<Button>("resume-button");
            if (resume != null) resume.clicked += () => session.SetPaused(false);

            Button lobbyButton = root.Q<Button>("pause-lobby-button");
            if (lobbyButton != null)
            {
                bool hasLobby = stages != null && stages.Catalog != null && !stages.IsLobby;
                lobbyButton.EnableInClassList("hidden", !hasLobby);
                if (hasLobby) lobbyButton.clicked += () =>
                {
                    if (settingsDirty && save != null) save.SaveSettings();
                    settingsDirty = false;
                    stages.ReturnToLobby();
                };
            }

            VisualElement options = root.Q("options");
            if (options == null) return;
            options.EnableInClassList("hidden", save == null);
            if (save == null) return;

            GameSettings settings = save.Settings;
            BindSlider(root, "opt-master", settings.masterVolume, v => settings.masterVolume = v);
            BindSlider(root, "opt-sfx", settings.sfxVolume, v => settings.sfxVolume = v);
            BindSlider(root, "opt-music", settings.musicVolume, v => settings.musicVolume = v);
            BindSlider(root, "opt-shake", settings.screenShake, v => settings.screenShake = v);

            Toggle damage = root.Q<Toggle>("opt-damage");
            if (damage != null)
            {
                damage.SetValueWithoutNotify(settings.damageNumbers);
                damage.RegisterValueChangedCallback(e =>
                {
                    settings.damageNumbers = e.newValue;
                    OptionChanged();
                });
            }
        }

        private void BindSlider(VisualElement root, string name, float value, System.Action<float> write)
        {
            Slider slider = root.Q<Slider>(name);
            if (slider == null) return;
            slider.SetValueWithoutNotify(value);
            slider.RegisterValueChangedCallback(e =>
            {
                write(e.newValue);
                OptionChanged();
            });
        }

        private void OptionChanged()
        {
            settingsDirty = true;
            save.PreviewSettings();
        }

        private void FillChoices()
        {
            IReadOnlyList<UpgradeOffer> choices = progression.Choices;
            for (int i = 0; i < choiceButtons.Count; i++)
            {
                Button button = choiceButtons[i];
                bool used = i < choices.Count;
                button.style.display = used ? DisplayStyle.Flex : DisplayStyle.None;
                if (!used) continue;

                UpgradeOffer offer = choices[i];
                button.text = $"<b>{i + 1}. {offer.Title}</b>\n\n{offer.Description}\n\n<size=13>Lv {offer.Level} / {offer.MaxLevel}</size>";
            }
        }

        private void SetIfChanged(ref int shown, int value, Label label, string prefix)
        {
            if (value == shown) return;
            shown = value;
            text.Clear().Append(prefix).Append(value);
            label.text = text.ToString();
        }

        private static void Show(VisualElement element, bool visible) => element.EnableInClassList("hidden", !visible);

        private static string FormatTime(int seconds) => $"{seconds / 60:00}:{seconds % 60:00}";
    }
}
