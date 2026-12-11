using System;
using System.Collections.Generic;
using Hordebreak.Core;
using Hordebreak.Gameplay;
using UnityEngine.UIElements;

namespace Hordebreak.UI
{
    /// <summary>
    /// Binds one copy of the options (UI/Options.uxml, in the lobby and on the pause screen) to the save file's
    /// <see cref="GameSettings"/> (GDD: Options and accessibility). Three tabs: sound and screen, accessibility, keys. A
    /// change applies at once through <see cref="SaveService.PreviewSettings"/> (OptionsService and AudioService listen);
    /// the file is written once, by <see cref="Commit"/>, when the screen closes. The Keys tab lists every
    /// <see cref="GameAction"/>: clicking one waits for a key (<see cref="GameInput.StartRebind"/>), and the overrides go
    /// into the settings as JSON. Not a service: the view that owns the panel creates it when it binds its document.
    /// <code>
    /// options = new OptionsPanel(root.Q("options"), save, Wire);
    /// options.Open();          // when the screen shows
    /// options.Commit();        // when it closes
    /// </code>
    /// </summary>
    public sealed class OptionsPanel
    {
        private readonly SaveService save;
        private readonly Button[] tabs = new Button[3];
        private readonly VisualElement[] pages = new VisualElement[3];
        private readonly List<Button> keyButtons = new List<Button>(16);
        private readonly List<GameAction> keyActions = new List<GameAction>(16);
        private readonly List<Action> refreshers = new List<Action>(16);
        private int tab;

        /// <summary>True when an option changed since the last <see cref="Commit"/>.</summary>
        public bool Dirty { get; private set; }

        /// <param name="root">The options element (named "options"), or an element holding it.</param>
        /// <param name="save">Where the settings live; the panel hides itself without one.</param>
        /// <param name="wire">Hooks a button to its action, with the owner's click sound.</param>
        public OptionsPanel(VisualElement root, SaveService save, Action<Button, Action> wire)
        {
            this.save = save;
            VisualElement options = root.name == "options" ? root : root.Q("options");
            options.EnableInClassList("hidden", save == null);
            if (save == null) return;

            string[] tabNames = { "tab-general", "tab-access", "tab-keys" };
            string[] pageNames = { "page-general", "page-access", "page-keys" };
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                tabs[i] = options.Q<Button>(tabNames[i]);
                pages[i] = options.Q(pageNames[i]);
                wire(tabs[i], () => ShowTab(index));
            }

            GameSettings s = save.Settings;
            BindSlider(options, "opt-master", () => s.masterVolume, v => s.masterVolume = v);
            BindSlider(options, "opt-sfx", () => s.sfxVolume, v => s.sfxVolume = v);
            BindSlider(options, "opt-music", () => s.musicVolume, v => s.musicVolume = v);
            BindToggle(options, "opt-fullscreen", () => s.fullscreen, v => s.fullscreen = v);
            BindToggle(options, "opt-low", () => s.lowQuality, v => s.lowQuality = v);
            BindToggle(options, "opt-focus", () => s.pauseOnFocusLoss, v => s.pauseOnFocusLoss = v);
            BindSlider(options, "opt-shake", () => s.screenShake, v => s.screenShake = v);
            BindSlider(options, "opt-flashes", () => s.flashes, v => s.flashes = v);
            BindSlider(options, "opt-effects", () => s.effectOpacity, v => s.effectOpacity = v);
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

        // ---- Keys ----

        private void BuildKeys(VisualElement list, Action<Button, Action> wire)
        {
            if (list == null) return;
            foreach (GameAction action in Enum.GetValues(typeof(GameAction)))
            {
                var row = new VisualElement { pickingMode = PickingMode.Ignore };
                row.AddToClassList("key-row");
                var label = new Label(GameInput.Label(action)) { pickingMode = PickingMode.Ignore };
                label.AddToClassList("key-label");
                var button = new Button();
                button.AddToClassList("choice");
                button.AddToClassList("choice--restart");
                button.AddToClassList("key-button");
                GameAction bound = action;
                wire(button, () => Rebind(bound, button));
                row.Add(label);
                row.Add(button);
                list.Add(row);
                keyButtons.Add(button);
                keyActions.Add(action);
            }
        }

        private void Rebind(GameAction action, Button button)
        {
            if (GameInput.IsRebinding) return;
            button.text = "Press a key";
            GameInput.StartRebind(action, changed =>
            {
                if (changed)
                {
                    save.Settings.keyBindings = GameInput.SaveOverrides();
                    Changed();
                }
                RefreshKeys();
            });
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
            for (int i = 0; i < keyButtons.Count; i++) keyButtons[i].text = GameInput.KeyName(keyActions[i]);
        }
    }
}
