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
    /// A small test panel, toggled with F1, for trying things fast: grant any weapon, level up, heal, god mode, spawn any
    /// enemy, clear the field, change game speed. Exists only in the Editor and in development builds; a release build
    /// never shows it. Built in code into the HUD's UIDocument on the first tick after the tree exists.
    /// </summary>
    public sealed class CheatPanel : MonoBehaviour, IGameService, ITickService
    {
        private const float SpawnRing = 7f;
        private const int SpawnBatch = 10;

        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartHud + 1;
        [SerializeField] private int tickPriority = ServicePriorities.TickHud + 1;
        [SerializeField] private UIDocument document;

        private GameSession session;
        private PlayerService player;
        private WeaponService weapons;
        private EnemyService enemies;
        private ProgressionService progression;
        private VisualElement panel;
        private Button godButton;
        private bool enabledHere;
        private readonly List<Enemy> doomed = new List<Enemy>(1024);

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        public void Initialize(ServiceRegistry services)
        {
            enabledHere = Application.isEditor || Debug.isDebugBuild;
            if (!enabledHere) return;
            session = services.Get<GameSession>();
            player = services.Get<PlayerService>();
            weapons = services.Get<WeaponService>();
            enemies = services.Get<EnemyService>();
            progression = services.Get<ProgressionService>();
            if (document == null) document = GetComponent<UIDocument>();
        }

        public void Tick(float deltaTime)
        {
            if (!enabledHere || document == null) return;
            if (panel == null && !Build()) return;
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f1Key.wasPressedThisFrame)
                panel.style.display = panel.style.display == DisplayStyle.None ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private bool Build()
        {
            VisualElement root = document.rootVisualElement;
            if (root == null) return false;

            panel = new VisualElement { name = "cheat-panel", pickingMode = PickingMode.Position };
            panel.style.position = Position.Absolute;
            panel.style.left = 8;
            panel.style.top = 90;
            panel.style.width = 230;
            panel.style.maxHeight = new Length(80, LengthUnit.Percent);
            panel.style.paddingLeft = panel.style.paddingRight = 6;
            panel.style.paddingTop = panel.style.paddingBottom = 6;
            panel.style.backgroundColor = new Color(0.04f, 0.07f, 0.1f, 0.92f);
            panel.style.borderTopWidth = panel.style.borderBottomWidth = panel.style.borderLeftWidth = panel.style.borderRightWidth = 2;
            panel.style.borderTopColor = panel.style.borderLeftColor = new Color(0.34f, 0.79f, 0.75f);
            panel.style.borderBottomColor = panel.style.borderRightColor = new Color(0.07f, 0.29f, 0.33f);
            panel.style.display = DisplayStyle.None;
            var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            panel.Add(scroll);

            Header(scroll, "CHEATS  (F1)");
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
            godButton = AddButton(scroll, GodLabel(), () =>
            {
                player.GodMode = !player.GodMode;
                godButton.text = GodLabel();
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

            Header(scroll, "Speed");
            var speeds = new VisualElement();
            speeds.style.flexDirection = FlexDirection.Row;
            foreach (float s in new[] { 0.5f, 1f, 2f, 4f })
            {
                float speed = s;
                Button b = AddButton(speeds, "x" + speed, () => Time.timeScale = speed);
                b.style.flexGrow = 1;
            }
            scroll.Add(speeds);

            root.Add(panel);
            return true;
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
