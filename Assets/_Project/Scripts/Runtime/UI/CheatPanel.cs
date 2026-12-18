using System.Collections.Generic;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using Hordebreak.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Hordebreak.UI
{
    /// <summary>
    /// A small test panel, toggled with F1 or the backquote key (`), for trying things fast. In every scene, the lobby included, it changes the
    /// save: banked gold, open stages, hero unlocks, a full shop, a fresh start. In a stage it also drives the run: the
    /// equipped weapons (evolve one now, whatever its level and passives, or remove it) and passives (add any, set its
    /// stacks with -, + and Max, or remove it), grant any weapon, level up, heal, fill the Break meter, god mode, add reroll, skip and banish charges, spawn any enemy, clear the field, start any
    /// weather (it blows until stopped) or stop it, or bring the next event's warning forward, raise a graveyard keeper and pass or
    /// break its trial, change game speed. In every build, the web one on itch.io included (owner, 2026-12-16: the demo is a
    /// portfolio piece, so anyone may jump to the parts they want to see); hidden until the key is pressed. In a browser F1
    /// opens the browser's help, so the backquote key opens it there. A badge in the bottom-left corner of every screen
    /// names the keys (and opens the panel when clicked), glowing for the first seconds of each scene so a tester sees
    /// it. Built in code into the scene's UIDocument (the HUD, or the lobby's) on the first tick after the tree exists.
    /// </summary>
    public sealed class CheatPanel : MonoBehaviour, IGameService, ITickService
    {
        private const float SpawnRing = 7f;
        private const int SpawnBatch = 10;
        private const int ChargeBatch = 3;
        private static readonly int[] GoldSteps = { 100, 1000, 10000 };
        // How long the badge glows after a scene loads, and how fast (real seconds: it glows through pauses too).
        private const float BadgeGlowSeconds = 6f;
        private const float BadgeGlowSpeed = 4f;
        // 0.1 polish: at rest the badge is quiet (the owner keeps it always on screen): see-through, dim and thin-edged; under
        // the pointer, while it glows and while the panel is open it shows in full.
        private const float BadgeRestOpacity = 0.45f;
        private const string BadgeRestText = "Cheats  (` / F1)";
        private const string BadgeOpenText = "Cheat panel open  (` or F1 to close)";
        private static readonly Color BadgeRestColor = new Color(0.62f, 0.72f, 0.72f);
        private static readonly Color Teal = new Color(0.34f, 0.79f, 0.75f);
        private static readonly Color TealDark = new Color(0.07f, 0.29f, 0.33f);
        private static readonly Color Gold = new Color(1f, 0.85f, 0.29f);

        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartHud + 1;
        [SerializeField] private int tickPriority = ServicePriorities.TickHud + 1;
        [SerializeField] private UIDocument document;

        private GameSession session;
        private SaveService save;
        private LobbyService lobby;
        private PlayerService player;
        private WeaponService weapons;
        private EnemyService enemies;
        private ProgressionService progression;
        private BreakService breakService;
        private WeatherService weather;
        private KeeperService keepers;
        private LanternService lanterns;
        private SextonService sexton;
        private VisualElement panel;
        private Button badge;
        private float badgeAge;
        private bool badgeHovered;
        private Button godButton;
        private Button resetButton;
        private Label note;
        private VisualElement buildSection;
        private bool buildDirty = true;
        private bool resetArmed;
        private readonly List<Enemy> doomed = new List<Enemy>(1024);

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        // The run part needs a stage's services; the lobby has none of them.
        private bool InRun => player != null && weapons != null && enemies != null && progression != null;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            services.TryGet(out save);
            services.TryGet(out lobby);
            services.TryGet(out player);
            services.TryGet(out weapons);
            services.TryGet(out enemies);
            services.TryGet(out progression);
            services.TryGet(out breakService);
            services.TryGet(out weather);
            services.TryGet(out keepers);
            services.TryGet(out lanterns);
            services.TryGet(out sexton);
            if (document == null) document = GetComponent<UIDocument>();
        }

        public void Tick(float deltaTime)
        {
            if (document == null) return;
            if (panel == null && !Build()) return;
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.f1Key.wasPressedThisFrame || keyboard.backquoteKey.wasPressedThisFrame))
                TogglePanel();
            TickBadge();
            // The equipped list is redrawn only while the panel is open, and only after the build changed.
            if (buildDirty && buildSection != null && panel.style.display != DisplayStyle.None) RefreshBuild();
        }

        private void TogglePanel()
        {
            bool open = panel.style.display == DisplayStyle.None;
            panel.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            badge.text = open ? BadgeOpenText : BadgeRestText;
            badgeAge = Mathf.Max(badgeAge, BadgeGlowSeconds); // closing it never restarts the glow
            RestyleBadge();
        }

        // The badge's border pulses gold for the first seconds of a scene, then rests quiet; gold while the panel is open.
        private void TickBadge()
        {
            if (badge == null) return;
            bool open = panel.style.display != DisplayStyle.None;
            if (badgeAge > BadgeGlowSeconds && !open) return;
            bool wasGlowing = badgeAge <= BadgeGlowSeconds;
            badgeAge += Time.unscaledDeltaTime;
            if (open || badgeAge <= BadgeGlowSeconds || wasGlowing) RestyleBadge();
        }

        // Full while it glows, while the panel is open or under the pointer; quiet (dim, see-through, thin) otherwise.
        private void RestyleBadge()
        {
            bool open = panel.style.display != DisplayStyle.None;
            bool glowing = badgeAge <= BadgeGlowSeconds;
            float glow = open ? 1f : glowing ? 0.5f + 0.5f * Mathf.Sin(badgeAge * BadgeGlowSpeed) : 0f;
            bool full = open || glowing || badgeHovered;
            Color border = full ? Color.Lerp(Teal, Gold, glow) : TealDark;
            badge.style.borderTopColor = badge.style.borderBottomColor = badge.style.borderLeftColor = badge.style.borderRightColor = border;
            badge.style.color = full ? Color.Lerp(new Color(0.85f, 0.97f, 0.95f), Gold, glow) : BadgeRestColor;
            badge.style.opacity = full ? 1f : BadgeRestOpacity;
        }

        // Always on screen, bottom left: says the panel exists and which keys open it; a click opens it too.
        private void BuildBadge(VisualElement root)
        {
            badge = new Button(TogglePanel) { name = "cheat-badge", text = BadgeRestText, focusable = false };
            badge.style.position = Position.Absolute;
            badge.style.left = 8;
            badge.style.bottom = 8;
            badge.style.fontSize = 15; // the HUD's smallest text size
            badge.style.paddingLeft = badge.style.paddingRight = 8;
            badge.style.paddingTop = badge.style.paddingBottom = 3;
            badge.style.backgroundColor = new Color(0.04f, 0.07f, 0.1f, 0.7f);
            badge.style.borderTopWidth = badge.style.borderBottomWidth = badge.style.borderLeftWidth = badge.style.borderRightWidth = 1;
            badge.style.borderTopLeftRadius = badge.style.borderTopRightRadius = 0;
            badge.style.borderBottomLeftRadius = badge.style.borderBottomRightRadius = 0;
            badge.RegisterCallback<PointerEnterEvent>(_ => { badgeHovered = true; RestyleBadge(); });
            badge.RegisterCallback<PointerLeaveEvent>(_ => { badgeHovered = false; RestyleBadge(); });
            root.Add(badge);
            RestyleBadge();
        }

        private bool Build()
        {
            VisualElement root = document.rootVisualElement;
            if (root == null) return false;

            panel = new VisualElement { name = "cheat-panel", pickingMode = PickingMode.Position };
            panel.style.position = Position.Absolute;
            // The lobby's menu buttons sit top left, so there the panel goes under the gold, top right.
            if (lobby != null) panel.style.right = 8;
            else panel.style.left = 8;
            panel.style.top = lobby != null ? 70 : 90;
            panel.style.width = 290;
            panel.style.fontSize = 15;
            panel.style.maxHeight = new Length(80, LengthUnit.Percent);
            panel.style.paddingLeft = panel.style.paddingRight = 6;
            panel.style.paddingTop = panel.style.paddingBottom = 6;
            panel.style.backgroundColor = new Color(0.04f, 0.07f, 0.1f, 0.92f);
            panel.style.borderTopWidth = panel.style.borderBottomWidth = panel.style.borderLeftWidth = panel.style.borderRightWidth = 2;
            panel.style.borderTopColor = panel.style.borderLeftColor = Teal;
            panel.style.borderBottomColor = panel.style.borderRightColor = TealDark;
            panel.style.display = DisplayStyle.None;
            var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            panel.Add(scroll);

            Header(scroll, "CHEATS  (F1 or `)");
            if (save != null) BuildSave(scroll);
            if (InRun) BuildRun(scroll);

            root.Add(panel);
            BuildBadge(root);
            return true;
        }

        // Banked gold, stages, heroes and the shop: works in every scene. In the lobby, changes to what the gates and the
        // stage panel show reload the scene so they redraw; in a stage they wait for the next visit to the lobby.
        private void BuildSave(VisualElement scroll)
        {
            Header(scroll, "Save");
            note = new Label(lobby != null ? "" : "Stage and hero changes show in the lobby.");
            note.style.color = new Color(0.7f, 0.8f, 0.85f);
            note.style.fontSize = 13;
            note.style.whiteSpace = WhiteSpace.Normal;
            scroll.Add(note);

            foreach (int step in GoldSteps)
            {
                int amount = step;
                AddButton(scroll, "+" + amount.ToString("N0") + " gold", () => save.CheatAddGold(amount));
            }

            AddButton(scroll, "Unlock all stages", () => AfterSaveChange(save.CheatUnlockStages, reloadLobby: true));
            AddButton(scroll, "Unlock all heroes", () => AfterSaveChange(save.CheatUnlockHeroes, reloadLobby: false));
            AddButton(scroll, "Max shop (free)", () => AfterSaveChange(save.CheatMaxShop, reloadLobby: false));
            resetButton = AddButton(scroll, ResetLabel(), () =>
            {
                if (!resetArmed)
                {
                    resetArmed = true;
                    resetButton.text = ResetLabel();
                    return;
                }
                resetArmed = false;
                resetButton.text = ResetLabel();
                AfterSaveChange(save.CheatResetProgress, reloadLobby: true);
            });
        }

        private void AfterSaveChange(System.Action change, bool reloadLobby)
        {
            change();
            Debug.Log("[Hordebreak] Cheat: save changed.");
            if (reloadLobby && lobby != null) session.Restart();
        }

        private string ResetLabel() => resetArmed ? "Fresh save: press again" : "Fresh save (keeps options)";

        // The run: weapons, the hero, charges, enemies and speed. Only in a stage.
        private void BuildRun(VisualElement scroll)
        {
            Header(scroll, "Equipped");
            buildSection = new VisualElement();
            scroll.Add(buildSection);
            progression.OnBuildChanged += () => buildDirty = true;

            Header(scroll, "Weapons");
            AddButton(scroll, "All weapons", () =>
            {
                foreach (WeaponDefinition w in PoolWeapons()) progression.GrantWeapon(w);
            });
            foreach (WeaponDefinition w in PoolWeapons())
            {
                WeaponDefinition weapon = w;
                AddButton(scroll, "+ " + weapon.DisplayName, () => progression.GrantWeapon(weapon));
                AddButton(scroll, "Max " + weapon.DisplayName, () => progression.MaxWeapon(weapon));
            }

            Header(scroll, "Player");
            AddButton(scroll, "Level up", () => progression.AddXp(Mathf.Max(1, progression.XpToNext)));
            AddButton(scroll, "Heal to full", () => player.Health.Heal(player.Health.Max));
            if (breakService != null && breakService.Enabled) AddButton(scroll, "Fill Break meter", breakService.CheatFill);
            godButton = AddButton(scroll, GodLabel(), () =>
            {
                player.GodMode = !player.GodMode;
                godButton.text = GodLabel();
            });
            AddButton(scroll, $"+{ChargeBatch} reroll, skip, banish", () =>
            {
                progression.Charges.Add(ChargeKind.Reroll, ChargeBatch);
                progression.Charges.Add(ChargeKind.Skip, ChargeBatch);
                progression.Charges.Add(ChargeKind.Banish, ChargeBatch);
            });

            Header(scroll, "Enemies");
            var seen = new HashSet<EnemyDefinition>();
            if (session.Config.Waves != null)
            {
                foreach (SpawnWave wave in session.Config.Waves.Waves)
                {
                    EnemyDefinition def = wave?.Enemy;
                    if (def == null || !seen.Add(def)) continue;
                    int count = def.IsBoss ? 1 : SpawnBatch;
                    AddButton(scroll, $"Spawn {count} {def.DisplayName}", () => SpawnRingOf(def, count));
                }
            }
            AddButton(scroll, "Kill all enemies", KillAll);

            if (weather != null && weather.Enabled)
            {
                Header(scroll, "Weather");
                foreach (WeatherKind k in WeatherSchedule.Kinds)
                {
                    WeatherKind kind = k;
                    AddButton(scroll, "Start " + session.Config.Weather.For(kind).DisplayName, () => weather.CheatStart(kind));
                }
                AddButton(scroll, "Stop weather", weather.CheatStop);
                AddButton(scroll, "Warn next event now", weather.CheatWarnNow);
            }

            if (keepers != null && keepers.Enabled)
            {
                Header(scroll, "Graveyard keepers");
                AddButton(scroll, "Keeper rises now", keepers.CheatRiseNow);
                AddButton(scroll, "Pass the trial", keepers.CheatPass);
                AddButton(scroll, "Break the trial", keepers.CheatBreak);
            }

            if (session.Config != null && session.Config.Endless != null && InRun)
            {
                Header(scroll, "Dawn and endless");
                float length = session.Config.RunDuration;
                AddButton(scroll, "Clock to 10 s before dawn", () => session.CheatSkipTo(length - 10f));
                AddButton(scroll, "Clock to 10 s before the next loop", () =>
                    session.CheatSkipTo(EndlessLoop.StartOf(session.Loop + 1, session.EndlessTimings) - 10f));
                AddButton(scroll, "Clock to 10 s before the Sexton", () => session.CheatSkipTo(session.EndlessTimings.SextonTime - 10f));
                if (sexton != null && sexton.Enabled) AddButton(scroll, "The Sexton comes now", sexton.CheatComeNow);
            }

            if (lanterns != null && lanterns.Enabled)
            {
                Header(scroll, "Lanterns");
                AddButton(scroll, "Light a lantern near", lanterns.CheatLightNow);
                AddButton(scroll, "Drop food", () => lanterns.CheatDrop(LanternDrop.Food));
                AddButton(scroll, "Drop gold", () => lanterns.CheatDrop(LanternDrop.Gold));
                AddButton(scroll, "Drop the Vacuum", () => lanterns.CheatDrop(LanternDrop.Vacuum));
            }

            Header(scroll, "Speed");
            var speeds = new VisualElement();
            speeds.style.flexDirection = FlexDirection.Row;
            foreach (float s in new[] { 0.5f, 1f, 2f, 4f })
            {
                float speed = s;
                Button b = AddButton(speeds, "x" + speed, () => session.SetCheatSpeed(speed));
                b.style.flexGrow = 1;
            }
            scroll.Add(speeds);
        }

        // The build as it is now: each equipped weapon with Evolve and Remove, each passive with its stacks and -, +, Max and
        // Remove, then every passive not yet owned to add. Redrawn when the build changes (a cheat, a card or a chest).
        private void RefreshBuild()
        {
            buildDirty = false;
            buildSection.Clear();
            RunBuild build = progression.Build;

            SmallLabel(buildSection, $"Weapons {build.Weapons.Count}/{build.WeaponSlots}");
            for (int i = 0; i < build.Weapons.Count; i++)
            {
                WeaponDefinition weapon = build.Weapons[i];
                int max = RunBuild.MaxLevelOf(weapon);
                string level = weapon.IsEvolution ? "evolved" : $"Lv {build.LevelOf(weapon)}/{max}";
                VisualElement row = Row(buildSection, $"{weapon.DisplayName}  {level}");
                if (weapon.Evolution != null && !build.HasWeapon(weapon.Evolution))
                    Small(row, "Evolve", () => progression.CheatEvolve(weapon));
                Small(row, "Remove", () => progression.CheatRemoveWeapon(weapon));
            }

            SmallLabel(buildSection, $"Passives {build.Passives.Count}/{build.PassiveSlots}");
            for (int i = 0; i < build.Passives.Count; i++)
            {
                UpgradeDefinition passive = build.Passives[i];
                int stacks = build.StacksOf(passive);
                int cap = build.PassiveCap(passive);
                VisualElement row = Row(buildSection, $"{passive.Title}  {stacks}/{cap}");
                Narrow(row, "-", () => progression.CheatSetPassive(passive, stacks - 1));
                Narrow(row, "+", () => progression.CheatSetPassive(passive, stacks + 1));
                Small(row, "Max", () => progression.CheatSetPassive(passive, cap));
                Small(row, "Remove", () => progression.CheatSetPassive(passive, 0));
            }

            SmallLabel(buildSection, build.PassiveSlotsFull ? "Add a passive (slots full)" : "Add a passive");
            foreach (UpgradeDefinition u in session.Config.Upgrades)
            {
                if (u == null || !u.IsPassive || build.StacksOf(u) > 0) continue;
                UpgradeDefinition passive = u;
                Button add = AddButton(buildSection, "+ " + passive.Title, () => progression.CheatSetPassive(passive, 1));
                add.SetEnabled(!build.PassiveSlotsFull);
            }
        }

        private static void SmallLabel(VisualElement parent, string text)
        {
            var label = new Label(text);
            label.style.color = new Color(0.7f, 0.8f, 0.85f);
            label.style.fontSize = 13;
            label.style.marginTop = 4;
            parent.Add(label);
        }

        // A name on its own line, with a row of small buttons under it.
        private static VisualElement Row(VisualElement parent, string text)
        {
            var label = new Label(text);
            label.style.color = new Color(0.92f, 0.95f, 0.96f);
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.marginTop = 2;
            parent.Add(label);
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            parent.Add(row);
            return row;
        }

        private static void Small(VisualElement row, string text, System.Action onClick)
        {
            Button b = AddButton(row, text, onClick);
            b.style.flexGrow = 1;
            b.style.flexBasis = 0;
        }

        // A one-character button (- or +): fixed and narrow, so the wider buttons beside it keep their text.
        private static void Narrow(VisualElement row, string text, System.Action onClick)
        {
            Button b = AddButton(row, text, onClick);
            b.style.width = 30;
            b.style.flexShrink = 0;
        }

        private string GodLabel() => player.GodMode ? "God mode: ON" : "God mode: off";

        private IEnumerable<WeaponDefinition> PoolWeapons()
        {
            if (session.Config.StartingWeapon != null) yield return session.Config.StartingWeapon;
            foreach (UpgradeDefinition u in session.Config.Upgrades)
            {
                if (u != null && u.Kind == UpgradeKind.NewWeapon && u.Weapon != null) yield return u.Weapon;
            }
        }

        private void SpawnRingOf(EnemyDefinition def, int count)
        {
            for (int i = 0; i < count; i++)
                enemies.Spawn(def, WeaponMath.OrbitPoint(player.Position, SpawnRing, 360f * i / count));
        }

        private void KillAll()
        {
            doomed.Clear();
            doomed.AddRange(enemies.Active);
            foreach (Enemy e in doomed) enemies.Damage(e, float.MaxValue);
        }

        private static void Header(VisualElement parent, string text)
        {
            var label = new Label(text);
            label.style.color = new Color(1f, 0.88f, 0.4f);
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.marginTop = 6;
            parent.Add(label);
        }

        private static Button AddButton(VisualElement parent, string text, System.Action onClick)
        {
            var button = new Button(onClick) { text = text };
            button.style.marginTop = button.style.marginBottom = 1;
            parent.Add(button);
            return button;
        }
    }
}
