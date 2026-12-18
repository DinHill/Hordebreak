using System;
using System.Collections.Generic;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hordebreak.UI
{
    /// <summary>
    /// The lobby's menus (GDD: Meta-progression, Characters): the Shop and Heroes buttons with banked gold in the top
    /// corners, and their panels. The shop lists <see cref="MetaShopConfig.Upgrades"/>, each with its level and the next
    /// level's price, and buys through <see cref="Gameplay.SaveService.TryBuy"/>; Refund all asks twice. The hero list
    /// shows each hero's bonus and, for a locked one, the goal and how far along it is; picking a hero saves the choice and
    /// reloads the lobby so the new hero stands in it. A panel pauses the lobby while it is open. Mouse, keyboard and
    /// gamepad all work: the movement keys or the d-pad move a cursor, Confirm presses, Esc or Start (or the panel's own
    /// key) closes. The Options panel is the shared <see cref="OptionsPanel"/>.
    /// </summary>
    public sealed partial class LobbyView
    {
        private const int MaxPips = 8;
        private const int ShopColumns = 4;

        private enum Menu { None, Shop, Heroes, Options, Title }

        private sealed class ShopCard
        {
            public Button Root;
            public VisualElement Icon;
            public Label Title, Effect, Price;
            public readonly VisualElement[] Pips = new VisualElement[MaxPips];
            public MetaUpgradeDefinition Upgrade;
        }

        private sealed class HeroCard
        {
            public Button Root;
            public VisualElement Icon;
            public Label Name, Text, Bonus, Status;
            public HeroDefinition Hero;
        }

        private sealed class NavList
        {
            public readonly List<Button> Buttons = new List<Button>(16);
            public readonly List<Action> Actions = new List<Action>(16);
            public int Columns = 1;
        }

        private Menu menu;
        private VisualElement shopPanel, heroesPanel, optionsPanel, shopGrid, heroRow, lobbyRoot;
        private Label goldLabel, heroLabel, shopGold, shopNote;
        private Button shopButton, heroesButton, optionsButton, refundButton;
        private OptionsPanel options;
        private readonly List<ShopCard> shopCards = new List<ShopCard>(12);
        private readonly List<HeroCard> heroCards = new List<HeroCard>(4);
        private readonly NavList shopNav = new NavList { Columns = ShopColumns };
        private readonly NavList heroNav = new NavList();
        private NavList nav;
        private int cursor;
        private bool refundArmed, unpauseNext;

        private bool HasShop => save != null && save.Shop != null && save.Shop.Upgrades.Count > 0;
        private bool HasHeroes => save != null && save.Heroes != null && save.Heroes.Heroes.Count > 1;

        private void BindMenus(VisualElement root)
        {
            lobbyRoot = root.Q("lobby-root");
            goldLabel = root.Q<Label>("lobby-gold");
            heroLabel = root.Q<Label>("lobby-hero");
            shopButton = root.Q<Button>("shop-button");
            heroesButton = root.Q<Button>("heroes-button");
            shopPanel = root.Q("shop-panel");
            heroesPanel = root.Q("heroes-panel");
            shopGrid = root.Q("shop-grid");
            heroRow = root.Q("hero-row");
            shopGold = root.Q<Label>("shop-gold");
            shopNote = root.Q<Label>("shop-note");
            refundButton = root.Q<Button>("refund-button");
            optionsButton = root.Q<Button>("options-button");
            optionsPanel = root.Q("options-panel");

            Wire(shopButton, () => Open(Menu.Shop));
            Wire(heroesButton, () => Open(Menu.Heroes));
            Wire(optionsButton, () => Open(Menu.Options));
            Wire(root.Q<Button>("options-close"), Close);
            options = new OptionsPanel(optionsPanel, save, Wire);
            LabelMenuButtons();
            shopButton.EnableInClassList("hidden", !HasShop);
            heroesButton.EnableInClassList("hidden", !HasHeroes);
            optionsButton.EnableInClassList("hidden", save == null);
            root.Q("lobby-gold-box").EnableInClassList("hidden", save == null);

            BindTitle(root);
            BuildShop(root.Q<Button>("shop-close"));
            BuildHeroes(root.Q<Button>("heroes-close"));
            if (save != null) save.OnShopChanged += RefreshMenus;
            RefreshMenus();
        }

        private void TickMenus()
        {
            // Unpause a frame after closing, so the key that closed the panel cannot also walk through a gate.
            if (unpauseNext)
            {
                unpauseNext = false;
                session.SetPaused(false);
                return;
            }

            if (menu == Menu.None)
            {
                if (!session.IsRunning || TryShowTitle()) return;
                if (GameInput.ShopPressed && HasShop) Open(Menu.Shop);
                else if (GameInput.HeroesPressed && HasHeroes) Open(Menu.Heroes);
                else if (GameInput.OptionsPressed && save != null) Open(Menu.Options);
                return;
            }
            // A key wait in the options takes every key, Esc included.
            if (GameInput.IsRebinding) return;

            bool ownKey = (menu == Menu.Shop && GameInput.ShopPressed) || (menu == Menu.Heroes && GameInput.HeroesPressed)
                || (menu == Menu.Options && GameInput.OptionsPressed);
            // Esc does not dismiss the title: Start does.
            if ((GameInput.PausePressed && menu != Menu.Title) || ownKey)
            {
                Close();
                return;
            }

            Vector2Int step = GameInput.NavigatePressed;
            if (step != Vector2Int.zero) MoveCursor(step);
            else if (GameInput.ConfirmPressed && nav != null && cursor < nav.Actions.Count) Press(nav.Actions[cursor]);
        }

        private void Open(Menu next)
        {
            if (menu != Menu.None || !session.IsRunning) return;
            session.SetPaused(true);
            Show(next);
        }

        // Shows one panel and hides the rest; the lobby is already paused.
        private void Show(Menu next)
        {
            menu = next;
            refundArmed = false;
            RefreshMenus();
            PopupMotion.Set(shopPanel, menu == Menu.Shop);
            PopupMotion.Set(heroesPanel, menu == Menu.Heroes);
            PopupMotion.Set(optionsPanel, menu == Menu.Options);
            PopupMotion.Set(titlePanel, menu == Menu.Title);
            titlePanel?.parent?.EnableInClassList("title-open", menu == Menu.Title);
            // Any open menu hides the lobby's own gate plates, hint, buttons, gold and stage card behind it (Lobby.uss .menu-open).
            lobbyRoot?.EnableInClassList("menu-open", menu != Menu.None);
            // The options use UI Toolkit's own focus (sliders and toggles take the arrow keys); the shop and heroes a cursor.
            nav = menu == Menu.Shop ? shopNav : menu == Menu.Heroes ? heroNav : menu == Menu.Title ? titleNav : null;
            if (menu == Menu.Options) options.Open();
            else SetCursor(menu == Menu.Heroes ? Mathf.Max(0, ChosenHeroIndex()) : 0);
        }

        // The menu buttons show their keys, which the options can rebind.
        private void LabelMenuButtons()
        {
            shopButton.text = $"Shop ({GameInput.KeyName(GameAction.Shop)})";
            heroesButton.text = $"Heroes ({GameInput.KeyName(GameAction.Heroes)})";
            optionsButton.text = $"Options ({GameInput.KeyName(GameAction.Options)})";
        }

        private void Close()
        {
            if (menu == Menu.None) return;
            if (menu == Menu.Options)
            {
                options.Commit();
                LabelMenuButtons();
                if (optionsFromTitle)
                {
                    optionsFromTitle = false;
                    Show(Menu.Title);
                    SetCursor(1);
                    return;
                }
            }
            menu = Menu.None;
            nav = null;
            PopupMotion.Set(shopPanel, false);
            PopupMotion.Set(heroesPanel, false);
            PopupMotion.Set(optionsPanel, false);
            PopupMotion.Set(titlePanel, false);
            titlePanel?.parent?.RemoveFromClassList("title-open");
            lobbyRoot?.RemoveFromClassList("menu-open");
            unpauseNext = true;
        }

        // ---- Shop ----

        private void BuildShop(Button close)
        {
            shopNav.Buttons.Clear();
            shopNav.Actions.Clear();
            shopCards.Clear();
            if (HasShop)
            {
                foreach (MetaUpgradeDefinition upgrade in save.Shop.Upgrades)
                {
                    if (upgrade == null) continue;
                    ShopCard card = NewShopCard(upgrade);
                    shopGrid.Add(card.Root);
                    shopCards.Add(card);
                    AddNav(shopNav, card.Root, () => Buy(card));
                }
            }
            AddNav(shopNav, refundButton, Refund);
            AddNav(shopNav, close, Close);
        }

        private static ShopCard NewShopCard(MetaUpgradeDefinition upgrade)
        {
            var card = new ShopCard { Root = new Button(), Upgrade = upgrade };
            card.Root.AddToClassList("choice");
            card.Root.AddToClassList("shop-card");
            card.Icon = NewPart<VisualElement>("card-icon");
            if (upgrade.Icon != null) card.Icon.style.backgroundImage = new StyleBackground(upgrade.Icon);
            var body = NewPart<VisualElement>("shop-card-body");
            card.Title = NewPart<Label>("card-title");
            card.Title.text = upgrade.Title;
            card.Effect = NewPart<Label>("card-text");
            card.Effect.text = upgrade.Effect;
            var pips = NewPart<VisualElement>("card-pips");
            for (int p = 0; p < MaxPips; p++)
            {
                card.Pips[p] = NewPart<VisualElement>("pip");
                pips.Add(card.Pips[p]);
            }
            card.Price = NewPart<Label>("shop-price");
            var foot = NewPart<VisualElement>("shop-card-foot");
            foot.Add(pips);
            foot.Add(card.Price);
            body.Add(card.Title);
            body.Add(card.Effect);
            body.Add(foot);
            card.Root.Add(card.Icon);
            card.Root.Add(body);
            return card;
        }

        private void Buy(ShopCard card)
        {
            refundArmed = false;
            int price = save.NextPrice(card.Upgrade);
            if (price < 0) ShowNote($"{card.Upgrade.Title} is at its top level.", true);
            else if (save.TryBuy(card.Upgrade)) ShowNote($"Bought {card.Upgrade.Title} level {save.LevelOf(card.Upgrade)}.", false);
            else ShowNote($"Not enough gold: {card.Upgrade.Title} costs {price}.", true);
        }

        private void Refund()
        {
            if (SpentInShop() <= 0)
            {
                ShowNote("Nothing to refund yet.", false);
                return;
            }
            if (!refundArmed)
            {
                refundArmed = true;
                refundButton.text = "Sure? Refund all";
                ShowNote("Press Refund all again to get every coin back and reset the upgrades.", true);
                return;
            }
            refundArmed = false;
            int refunded = save.RefundAll();
            ShowNote($"Refunded {refunded} gold.", false);
        }

        private int SpentInShop()
        {
            int spent = 0;
            foreach (ShopLevel level in save.Data.shop) spent += level.spent;
            return spent;
        }

        private void ShowNote(string message, bool warn)
        {
            shopNote.text = message;
            shopNote.EnableInClassList("menu-note--warn", warn);
            RefreshMenus();
        }

        // ---- Heroes ----

        private void BuildHeroes(Button close)
        {
            heroNav.Buttons.Clear();
            heroNav.Actions.Clear();
            heroCards.Clear();
            if (HasHeroes)
            {
                foreach (HeroDefinition hero in save.Heroes.Heroes)
                {
                    if (hero == null) continue;
                    HeroCard card = NewHeroCard(hero);
                    heroRow.Add(card.Root);
                    heroCards.Add(card);
                    AddNav(heroNav, card.Root, () => PickHero(card.Hero));
                }
            }
            heroNav.Columns = Mathf.Max(1, heroCards.Count);
            AddNav(heroNav, close, Close);
        }

        private static HeroCard NewHeroCard(HeroDefinition hero)
        {
            var card = new HeroCard { Root = new Button(), Hero = hero };
            card.Root.AddToClassList("choice");
            card.Root.AddToClassList("choice--card");
            card.Root.AddToClassList("hero-card");
            card.Icon = NewPart<VisualElement>("hero-portrait");
            card.Icon.Add(NewPart<VisualElement>("hero-lock"));
            card.Name = NewPart<Label>("card-title");
            card.Name.text = hero.DisplayName;
            card.Text = NewPart<Label>("card-text");
            WeaponDefinition weapon = hero.StartingWeapon;
            card.Text.text = weapon != null ? $"{hero.Description}\n\nStarts with {weapon.DisplayName}." : hero.Description;
            card.Bonus = NewPart<Label>("hero-bonus");
            card.Bonus.text = hero.BonusText;
            card.Status = NewPart<Label>("hero-status");
            card.Root.Add(card.Icon);
            card.Root.Add(card.Name);
            card.Root.Add(card.Text);
            card.Root.Add(card.Bonus);
            card.Root.Add(card.Status);
            return card;
        }

        // 0.1: picking a hero closes the window (its own close animation) and the hero changes on the spot
        // (PlayerService, on SaveService.OnHeroSelected), with no reload; the run scene starts with them.
        private void PickHero(HeroDefinition hero)
        {
            if (hero == save.Hero || !save.IsUnlocked(hero)) return;
            Close();
            save.SelectHero(hero);
            RefreshMenus();
        }

        private int ChosenHeroIndex()
        {
            HeroDefinition chosen = save != null ? save.Hero : null;
            for (int i = 0; i < heroCards.Count; i++)
                if (heroCards[i].Hero == chosen) return i;
            return -1;
        }

        // ---- Refresh ----

        private void RefreshMenus()
        {
            if (save == null) return;
            int gold = save.Data.gold;
            goldLabel.text = gold.ToString();
            shopGold.text = gold.ToString();
            HeroDefinition chosen = save.Hero;
            heroLabel.text = chosen != null && HasHeroes ? chosen.DisplayName : "";
            if (!refundArmed) refundButton.text = "Refund all";
            refundButton.SetEnabled(SpentInShop() > 0);

            foreach (ShopCard card in shopCards)
            {
                int level = save.LevelOf(card.Upgrade);
                int price = save.NextPrice(card.Upgrade);
                card.Price.text = price < 0 ? "MAX" : price.ToString() + " gold";
                card.Root.EnableInClassList("shop-card--max", price < 0);
                card.Root.EnableInClassList("shop-card--dear", price > gold);
                for (int p = 0; p < MaxPips; p++)
                {
                    card.Pips[p].style.display = p < card.Upgrade.Levels ? DisplayStyle.Flex : DisplayStyle.None;
                    card.Pips[p].EnableInClassList("pip--lit", p < level);
                }
            }

            foreach (HeroCard card in heroCards)
            {
                HeroDefinition hero = card.Hero;
                bool unlocked = save.IsUnlocked(hero);
                bool isChosen = hero == chosen;
                card.Root.EnableInClassList("hero-card--locked", !unlocked);
                card.Root.EnableInClassList("hero-card--chosen", isChosen);
                // The hero's picture; a locked hero shows as a dark shape with a lock (the stylesheet).
                Texture2D picture = hero.Portrait != null ? hero.Portrait : hero.StartingWeapon != null ? hero.StartingWeapon.Icon : null;
                card.Icon.style.backgroundImage = picture != null ? new StyleBackground(picture) : new StyleBackground(StyleKeyword.Null);
                if (isChosen) card.Status.text = "CHOSEN";
                else if (unlocked) card.Status.text = "Pick";
                else
                {
                    int done = Mathf.Min(HeroUnlocks.Progress(hero.Goal, save.Data), hero.GoalAmount);
                    card.Status.text = $"LOCKED\n{hero.GoalText} ({done}/{hero.GoalAmount})";
                }
            }
        }

        // ---- Cursor ----

        private void AddNav(NavList list, Button button, Action action)
        {
            if (button == null) return;
            int index = list.Buttons.Count;
            list.Buttons.Add(button);
            list.Actions.Add(action);
            Wire(button, action);
            button.RegisterCallback<PointerEnterEvent>(_ =>
            {
                if (nav == list) SetCursor(index);
            });
        }

        private void MoveCursor(Vector2Int step)
        {
            if (nav == null || nav.Buttons.Count == 0) return;
            int next = cursor + step.x - step.y * nav.Columns;
            SetCursor(Mathf.Clamp(next, 0, nav.Buttons.Count - 1));
        }

        private void SetCursor(int index)
        {
            if (nav == null) return;
            cursor = Mathf.Clamp(index, 0, Mathf.Max(0, nav.Buttons.Count - 1));
            for (int i = 0; i < nav.Buttons.Count; i++) nav.Buttons[i].EnableInClassList("nav-focus", i == cursor);
        }

        private void Press(Action action)
        {
            PlayUi(audioService != null && audioService.Config != null ? audioService.Config.UiClick : null);
            action();
        }

        private void Wire(Button button, Action action)
        {
            if (button == null) return;
            button.clicked += () => Press(action);
            button.RegisterCallback<PointerEnterEvent>(_ =>
                PlayUi(audioService != null && audioService.Config != null ? audioService.Config.UiHover : null));
        }

        private void PlayUi(SfxCue cue)
        {
            if (audioService != null && cue != null) audioService.Play(cue);
        }

        private static T NewPart<T>(string className) where T : VisualElement, new()
        {
            var part = new T { pickingMode = PickingMode.Ignore };
            part.AddToClassList(className);
            return part;
        }
    }
}
