using System;
using System.Collections.Generic;
using Hordebreak.Core;
using Hordebreak.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hordebreak.UI
{
    /// <summary>
    /// Binds one copy of the options (UI/Options.uxml, in the lobby and on the pause screen) to the save file's
    /// <see cref="GameSettings"/> (GDD: Options and accessibility). Four tabs: sound, display, accessibility, keys. A
    /// change applies at once through <see cref="SaveService.PreviewSettings"/> (OptionsService and AudioService listen);
    /// the file is written once, by <see cref="Commit"/>, when the screen closes. The display tab's resolution, VSync and
    /// frame cap rows show in the desktop build only (a browser page cannot set them). The Keys tab lists every
    /// <see cref="GameAction"/> with its key and its gamepad button: clicking one waits for a new key or button
    /// (<see cref="GameInput.StartRebind"/>), and the overrides go into the settings as JSON. Not a service: the view that
    /// owns the panel creates it when it binds its document.
    /// <code>
    /// options = new OptionsPanel(root.Q("options"), save, Wire);
    /// options.Open();          // when the screen shows
    /// options.Commit();        // when it closes
    /// </code>
    /// </summary>
    public sealed class OptionsPanel
    {
        private const string NoPadButton = "-";
        private const string ScreenSize = "Screen size";
        private const string NoCap = "No cap";
        private static readonly int[] FrameCaps = { 0, 30, 60, 120, 144, 240 };
        private static readonly string[] TabNames = { "tab-sound", "tab-display", "tab-access", "tab-keys" };
        private static readonly string[] PageNames = { "page-sound", "page-display", "page-access", "page-keys" };

        private readonly SaveService save;
        private readonly Button[] tabs = new Button[TabNames.Length];
        private readonly VisualElement[] pages = new VisualElement[PageNames.Length];
        private readonly List<Button> keyButtons = new List<Button>(16);
        private readonly List<Button> padButtons = new List<Button>(16);
        private readonly List<GameAction> keyActions = new List<GameAction>(16);
        private readonly List<Action> refreshers = new List<Action>(24);
        private readonly List<Vector2Int> resolutions = new List<Vector2Int>(16);
        private int tab;

        /// <summary>True when an option changed since the last <see cref="Commit"/>.</summary>
        public bool Dirty { get; private set; }

        /// <summary>True on a platform where the game sets its own resolution, VSync and frame cap (not the web).</summary>
        public static bool IsDesktop => Application.platform != RuntimePlatform.WebGLPlayer;

        /// <param name="root">The options element (named "options"), or an element holding it.</param>
        /// <param name="save">Where the settings live; the panel hides itself without one.</param>
        /// <param name="wire">Hooks a button to its action, with the owner's click sound.</param>
        public OptionsPanel(VisualElement root, SaveService save, Action<Button, Action> wire)
        {
            this.save = save;
            VisualElement options = root.name == "options" ? root : root.Q("options");
            options.EnableInClassList("hidden", save == null);
            if (save == null) return;

            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                tabs[i] = options.Q<Button>(TabNames[i]);
                pages[i] = options.Q(PageNames[i]);
                wire(tabs[i], () => ShowTab(index));
            }

            GameSettings s = save.Settings;
            BindSlider(options, "opt-master", () => s.masterVolume, v => s.masterVolume = v);
            BindSlider(options, "opt-sfx", () => s.sfxVolume, v => s.sfxVolume = v);
            BindSlider(options, "opt-music", () => s.musicVolume, v => s.musicVolume = v);
            BindToggle(options, "opt-focus", () => s.pauseOnFocusLoss, v => s.pauseOnFocusLoss = v);

            BindToggle(options, "opt-fullscreen", () => s.fullscreen, v => s.fullscreen = v);
            BindResolution(options.Q<DropdownField>("opt-resolution"), s);
            BindToggle(options, "opt-vsync", () => s.vSync, v => s.vSync = v);
            BindFrameCap(options.Q<DropdownField>("opt-framecap"), s);
            BindToggle(options, "opt-low", () => s.lowQuality, v => s.lowQuality = v);
            BindSlider(options, "opt-render", () => s.renderScale, v => s.renderScale = v);
            options.Query(className: "option--desktop").ForEach(row => row.EnableInClassList("hidden", !IsDesktop));

            BindSlider(options, "opt-shake", () => s.screenShake, v => s.screenShake = v);
            BindSlider(options, "opt-flashes", () => s.flashes, v => s.flashes = v);
            BindSlider(options, "opt-effects", () => s.effectOpacity, v => s.effectOpacity = v);
            BindSlider(options, "opt-interface", () => s.interfaceScale, v => s.interfaceScale = v);
            BindToggle(options, "opt-contrast", () => s.highContrast, v => s.highContrast = v);
            BindToggle(options, "opt-colorsafe", () => s.colorSafe, v => s.colorSafe = v);
            BindToggle(options, "opt-damage", () => s.damageNumbers, v => s.damageNumbers = v);
            BindToggle(options, "opt-slow", () => s.slowMode, v => s.slowMode = v);

            BuildKeys(options.Q("key-list"), wire);
            wire(options.Q<Button>("keys-reset"), ResetKeys);
            ShowTab(0);
        }

        /// <summary>Shows the current values (the browser may have left fullscreen) and focuses the first tab.</summary>
        public void Open()
        {
            if (save == null) return;
            foreach (Action refresh in refreshers) refresh();
            RefreshKeys();
            tabs[tab]?.Focus();
        }

        /// <summary>Stops a key wait and writes the file if anything changed.</summary>
        public void Commit()
        {
            GameInput.CancelRebind();
            if (!Dirty || save == null) return;
            Dirty = false;
            save.SaveSettings();
        }

        private void ShowTab(int index)
        {
            GameInput.CancelRebind();
            tab = index;
            for (int i = 0; i < pages.Length; i++)
            {
                pages[i]?.EnableInClassList("hidden", i != index);
                tabs[i]?.EnableInClassList("option-tab--on", i == index);
            }
        }

        private void Changed()
        {
            Dirty = true;
            save.PreviewSettings();
        }

        private void BindSlider(VisualElement root, string name, Func<float> read, Action<float> write)
        {
            Slider slider = root.Q<Slider>(name);
            if (slider == null) return;
            refreshers.Add(() => slider.SetValueWithoutNotify(read()));
            slider.RegisterValueChangedCallback(e =>
            {
                write(e.newValue);
                Changed();
            });
        }

        private void BindToggle(VisualElement root, string name, Func<bool> read, Action<bool> write)
        {
            Toggle toggle = root.Q<Toggle>(name);
            if (toggle == null) return;
            refreshers.Add(() => toggle.SetValueWithoutNotify(read()));
            toggle.RegisterValueChangedCallback(e =>
            {
                write(e.newValue);
                Changed();
            });
        }

        // ---- Display ----

        // The screen's own size first, then every size the screen offers, largest first, each once (refresh rates differ).
        private void BindResolution(DropdownField field, GameSettings s)
        {
            if (field == null) return;
            resolutions.Clear();
            resolutions.Add(Vector2Int.zero);
            Resolution[] offered = Screen.resolutions;
            for (int i = offered.Length - 1; i >= 0; i--)
            {
                var size = new Vector2Int(offered[i].width, offered[i].height);
                if (!resolutions.Contains(size)) resolutions.Add(size);
            }
            var choices = new List<string>(resolutions.Count);
            foreach (Vector2Int size in resolutions) choices.Add(size == Vector2Int.zero ? ScreenSize : $"{size.x} x {size.y}");
            field.choices = choices;
            refreshers.Add(() =>
            {
                int index = resolutions.IndexOf(new Vector2Int(s.resolutionWidth, s.resolutionHeight));
                field.SetValueWithoutNotify(choices[Mathf.Max(0, index)]);
            });
            field.RegisterValueChangedCallback(e =>
            {
                Vector2Int size = resolutions[Mathf.Max(0, field.index)];
                s.resolutionWidth = size.x;
                s.resolutionHeight = size.y;
                Changed();
            });
        }

        private void BindFrameCap(DropdownField field, GameSettings s)
        {
            if (field == null) return;
            var choices = new List<string>(FrameCaps.Length);
            foreach (int cap in FrameCaps) choices.Add(cap == 0 ? NoCap : $"{cap} fps");
            field.choices = choices;
            refreshers.Add(() => field.SetValueWithoutNotify(choices[Mathf.Max(0, Array.IndexOf(FrameCaps, s.frameCap))]));
            field.RegisterValueChangedCallback(e =>
            {
                s.frameCap = FrameCaps[Mathf.Max(0, field.index)];
                Changed();
            });
        }

        // ---- Keys ----

        // Two columns of rows: the action, its key, its gamepad button. The first row of each column names the devices.
        private void BuildKeys(VisualElement list, Action<Button, Action> wire)
        {
            if (list == null) return;
            for (int column = 0; column < 2; column++) list.Add(HeadRow());
            foreach (GameAction action in Enum.GetValues(typeof(GameAction)))
            {
                var row = new VisualElement { pickingMode = PickingMode.Ignore };
                row.AddToClassList("key-row");
                var label = new Label(GameInput.Label(action)) { pickingMode = PickingMode.Ignore };
                label.AddToClassList("key-label");
                Button key = KeyButton();
                Button pad = KeyButton();
                GameAction bound = action;
                wire(key, () => Rebind(bound, key, false));
                wire(pad, () => Rebind(bound, pad, true));
                row.Add(label);
                row.Add(key);
                row.Add(pad);
                list.Add(row);
                keyButtons.Add(key);
                padButtons.Add(pad);
                keyActions.Add(action);
            }
        }

        private static VisualElement HeadRow()
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("key-row");
            row.AddToClassList("key-row--head");
            var spacer = new Label("") { pickingMode = PickingMode.Ignore };
            spacer.AddToClassList("key-label");
            row.Add(spacer);
            foreach (string device in new[] { "Key", "Pad" })
            {
                var head = new Label(device) { pickingMode = PickingMode.Ignore };
                head.AddToClassList("key-head");
                row.Add(head);
            }
            return row;
        }

        private static Button KeyButton()
        {
            var button = new Button();
            button.AddToClassList("choice");
            button.AddToClassList("choice--restart");
            button.AddToClassList("key-button");
            return button;
        }

        private void Rebind(GameAction action, Button button, bool gamepad)
        {
            if (GameInput.IsRebinding) return;
            if (gamepad && GameInput.PadName(action).Length == 0) return;
            button.text = gamepad ? "Press a button" : "Press a key";
            GameInput.StartRebind(action, changed =>
            {
                if (changed)
                {
                    save.Settings.keyBindings = GameInput.SaveOverrides();
                    Changed();
                }
                RefreshKeys();
            }, gamepad);
        }

        private void ResetKeys()
        {
            GameInput.CancelRebind();
            GameInput.ResetBindings();
            save.Settings.keyBindings = "";
            Changed();
            RefreshKeys();
        }

        private void RefreshKeys()
        {
            for (int i = 0; i < keyButtons.Count; i++)
            {
                keyButtons[i].text = GameInput.KeyboardName(keyActions[i]);
                string pad = GameInput.PadName(keyActions[i]);
                padButtons[i].text = pad.Length > 0 ? pad : NoPadButton;
                padButtons[i].SetEnabled(pad.Length > 0);
            }
        }
    }
}
