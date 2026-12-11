using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hordebreak.Core
{
    /// <summary>The game's rebindable actions, in the order the options screen lists them.</summary>
    public enum GameAction
    {
        MoveUp, MoveDown, MoveLeft, MoveRight, Confirm, Pause, Break, Card1, Card2, Card3, Reroll, Skip, Banish, Shop, Heroes, Options
    }

    /// <summary>
    /// Every key and button the game reads, in one place, as Input System actions built in code (Project Settings >
    /// Player > Active Input Handling is the new Input System only). Each action's first binding is its keyboard key,
    /// which the options screen can rebind (<see cref="StartRebind"/>); the overrides are kept in the save file as JSON
    /// (<see cref="SaveOverrides"/>, <see cref="LoadOverrides"/>). Gamepad buttons are fixed. The lobby's gates 4 to 9
    /// read the number keys directly.
    /// <code>
    /// if (GameInput.ConfirmPressed) Collect();
    /// string key = GameInput.KeyName(GameAction.Reroll);   // "R"
    /// </code>
    /// </summary>
    public static class GameInput
    {
        private static readonly Key[] DigitKeys =
        {
            Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9
        };

        private static readonly Key[] NumpadKeys =
        {
            Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5, Key.Numpad6, Key.Numpad7, Key.Numpad8, Key.Numpad9
        };

        private static InputActionMap map;
        private static InputAction[] actions;
        private static InputAction stick;
        private static InputActionRebindingExtensions.RebindingOperation rebinding;
        private static int rebindEndFrame = -10;

        /// <summary>The action names the options screen shows.</summary>
        public static string Label(GameAction action)
        {
            switch (action)
            {
                case GameAction.MoveUp: return "Move up";
                case GameAction.MoveDown: return "Move down";
                case GameAction.MoveLeft: return "Move left";
                case GameAction.MoveRight: return "Move right";
                case GameAction.Break: return "Break the horde";
                case GameAction.Card1: return "Card 1";
                case GameAction.Card2: return "Card 2";
                case GameAction.Card3: return "Card 3";
                case GameAction.Shop: return "Shop (lobby)";
                case GameAction.Heroes: return "Heroes (lobby)";
                case GameAction.Options: return "Options (lobby)";
                default: return action.ToString();
            }
        }

        private static InputAction[] Actions
        {
            get
            {
                if (actions == null) Build();
                return actions;
            }
        }

        // Binding 0 of each action is its keyboard key (the one rebinding changes); the rest are fixed.
        private static void Build()
        {
            map = new InputActionMap("Game");
            actions = new InputAction[Enum.GetValues(typeof(GameAction)).Length];
            Add(GameAction.MoveUp, "<Keyboard>/w", "<Keyboard>/upArrow", "<Gamepad>/dpad/up");
            Add(GameAction.MoveDown, "<Keyboard>/s", "<Keyboard>/downArrow", "<Gamepad>/dpad/down");
            Add(GameAction.MoveLeft, "<Keyboard>/a", "<Keyboard>/leftArrow", "<Gamepad>/dpad/left");
            Add(GameAction.MoveRight, "<Keyboard>/d", "<Keyboard>/rightArrow", "<Gamepad>/dpad/right");
            Add(GameAction.Confirm, "<Keyboard>/enter", "<Keyboard>/numpadEnter", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            Add(GameAction.Pause, "<Keyboard>/escape", "<Gamepad>/start");
            Add(GameAction.Break, "<Keyboard>/space", "<Gamepad>/buttonSouth");
            Add(GameAction.Card1, "<Keyboard>/1", "<Keyboard>/numpad1", "<Gamepad>/buttonWest");
            Add(GameAction.Card2, "<Keyboard>/2", "<Keyboard>/numpad2", "<Gamepad>/buttonNorth");
            Add(GameAction.Card3, "<Keyboard>/3", "<Keyboard>/numpad3", "<Gamepad>/buttonEast");
            Add(GameAction.Reroll, "<Keyboard>/r", "<Gamepad>/leftShoulder");
            Add(GameAction.Skip, "<Keyboard>/x", "<Gamepad>/buttonSouth");
            Add(GameAction.Banish, "<Keyboard>/b", "<Gamepad>/rightShoulder");
            Add(GameAction.Shop, "<Keyboard>/tab", "<Gamepad>/select");
            Add(GameAction.Heroes, "<Keyboard>/h", "<Gamepad>/buttonNorth");
            Add(GameAction.Options, "<Keyboard>/o", "<Gamepad>/buttonWest");
            stick = map.AddAction("Stick", InputActionType.Value, "<Gamepad>/leftStick");
            map.Enable();
        }

        private static void Add(GameAction action, params string[] bindings)
        {
            InputAction a = map.AddAction(action.ToString(), InputActionType.Button);
            foreach (string path in bindings) a.AddBinding(path);
            actions[(int)action] = a;
        }

        private static bool Pressed(GameAction action) => Actions[(int)action].WasPressedThisFrame();
        private static bool Held(GameAction action) => Actions[(int)action].IsPressed();

        /// <summary>The movement keys or the left stick. x = right, y = forward. Length at most 1.</summary>
        public static Vector2 Move
        {
            get
            {
                InputAction[] a = Actions;
                Vector2 move = Vector2.zero;
                if (Held(GameAction.MoveLeft)) move.x -= 1f;
                if (Held(GameAction.MoveRight)) move.x += 1f;
                if (Held(GameAction.MoveDown)) move.y -= 1f;
                if (Held(GameAction.MoveUp)) move.y += 1f;
                move += stick.ReadValue<Vector2>();
                return Vector2.ClampMagnitude(move, 1f);
            }
        }

        /// <summary>Enter, Space or gamepad South (rebindable key).</summary>
        public static bool ConfirmPressed => Pressed(GameAction.Confirm);

        /// <summary>Esc or gamepad Start (rebindable key).</summary>
        public static bool PausePressed => Pressed(GameAction.Pause);

        /// <summary>Space or gamepad South (rebindable key): fires the full Break meter (GDD: Break the horde).</summary>
        public static bool BreakPressed => Pressed(GameAction.Break);

        /// <summary>R or the left shoulder: draws new level-up cards.</summary>
        public static bool RerollPressed => Pressed(GameAction.Reroll);

        /// <summary>X or gamepad South: skips the level-up's cards.</summary>
        public static bool SkipPressed => Pressed(GameAction.Skip);

        /// <summary>B or the right shoulder: turns banish mode on or off.</summary>
        public static bool BanishPressed => Pressed(GameAction.Banish);

        /// <summary>Tab or gamepad Select: opens or closes the lobby's shop.</summary>
        public static bool ShopPressed => Pressed(GameAction.Shop);

        /// <summary>H or gamepad North: opens or closes the lobby's hero list.</summary>
        public static bool HeroesPressed => Pressed(GameAction.Heroes);

        /// <summary>O or gamepad West: opens or closes the lobby's options.</summary>
        public static bool OptionsPressed => Pressed(GameAction.Options);

        /// <summary>
        /// One step through a menu this frame: the movement keys or the d-pad, as they go down. x = right, y = up;
        /// zero when none was pressed.
        /// </summary>
        public static Vector2Int NavigatePressed
        {
            get
            {
                Vector2Int step = Vector2Int.zero;
                if (Pressed(GameAction.MoveLeft)) step.x -= 1;
                if (Pressed(GameAction.MoveRight)) step.x += 1;
                if (Pressed(GameAction.MoveDown)) step.y -= 1;
                if (Pressed(GameAction.MoveUp)) step.y += 1;
                return step;
            }
        }

        /// <summary>
        /// Picks choice <paramref name="index"/> (0-based). Choices 0 to 2 are the Card actions (1, 2, 3 or the numpad,
        /// rebindable, and with <paramref name="includeGamepad"/> West, North and East); 3 to 8 are the number keys.
        /// Without <paramref name="includeGamepad"/> (the lobby's gates) only the number keys count.
        /// </summary>
        public static bool ChoicePressed(int index, bool includeGamepad = true)
        {
            if (index < 0 || index > 8) return false;
            if (includeGamepad && index < 3) return Pressed(GameAction.Card1 + index);

            Keyboard keyboard = Keyboard.current;
            return keyboard != null && (keyboard[DigitKeys[index]].wasPressedThisFrame || keyboard[NumpadKeys[index]].wasPressedThisFrame);
        }

        /// <summary>The key an action's keyboard binding shows as ("R", "Space").</summary>
        public static string KeyName(GameAction action) => Actions[(int)action].GetBindingDisplayString(0);

        /// <summary>
        /// True while a rebind waits for a key, and for the frame after it ends, so the key that finished or cancelled it
        /// (Esc) does not also close the screen.
        /// </summary>
        public static bool IsRebinding => rebinding != null || Time.frameCount - rebindEndFrame <= 1;

        /// <summary>
        /// Waits for the next key and makes it <paramref name="action"/>'s keyboard binding. Escape cancels. Calls
        /// <paramref name="done"/> either way, with true when the key changed.
        /// </summary>
        public static void StartRebind(GameAction action, Action<bool> done)
        {
            CancelRebind();
            InputAction a = Actions[(int)action];
            a.Disable();
            rebinding = a.PerformInteractiveRebinding(0)
                .WithControlsHavingToMatchPath("<Keyboard>")
                .WithCancelingThrough("<Keyboard>/escape")
                .OnMatchWaitForAnother(0.05f)
                .OnComplete(op => Finish(a, done, true))
                .OnCancel(op => Finish(a, done, false))
                .Start();
        }

        /// <summary>Stops a rebind that is waiting for a key.</summary>
        public static void CancelRebind() => rebinding?.Cancel();

        private static void Finish(InputAction action, Action<bool> done, bool changed)
        {
            rebinding?.Dispose();
            rebinding = null;
            rebindEndFrame = Time.frameCount;
            action.Enable();
            done?.Invoke(changed);
        }

        /// <summary>Puts every key back to its default.</summary>
        public static void ResetBindings()
        {
            foreach (InputAction a in Actions) a.RemoveAllBindingOverrides();
        }

        /// <summary>The rebound keys as JSON, for the save file ("" when none is rebound).</summary>
        public static string SaveOverrides()
        {
            InputAction[] a = Actions;
            return map.SaveBindingOverridesAsJson();
        }

        /// <summary>Applies rebound keys saved by <see cref="SaveOverrides"/>. Defaults first, so an empty string resets.</summary>
        public static void LoadOverrides(string json)
        {
            ResetBindings();
            if (string.IsNullOrEmpty(json)) return;
            try
            {
                map.LoadBindingOverridesFromJson(json);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Hordebreak] Could not read the saved key bindings: " + e.Message);
            }
        }
    }
}
