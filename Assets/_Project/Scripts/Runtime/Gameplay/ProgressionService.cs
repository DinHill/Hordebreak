using System;
using System.Collections.Generic;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// XP, level-ups and the hero's build. Collected XP fills <see cref="XpProgression"/>; each level gained opens a
    /// level-up (time frozen) offering cards from the build (<see cref="RunBuild"/>): new weapons while a weapon slot is
    /// free, levels for owned weapons, new passives while a passive slot is free, stacks for owned passives; Mend and Gold
    /// only when nothing else can appear. The player picks one with the number keys or a click; several levels gained at
    /// once open one after another. Chests apply their items through <see cref="ApplyEffect"/> too. The draw can be steered
    /// with charges (<see cref="Charges"/>, from the shop, the hero and boss chests): <see cref="Reroll"/> draws three new
    /// cards, <see cref="Skip"/> takes none for gold, and banish mode (<see cref="ToggleBanish"/>) makes the next card picked
    /// leave the run instead (<see cref="RunBuild.Banish"/>) and draws a replacement. Keys and gamepad buttons wait
    /// <see cref="ProgressionConfig.ChoiceInputDelay"/> after a level-up opens.
    /// Design: GDD, "Upgrades and level-up", "XP and levelling", "Weapon levels, slots and evolutions" and "Reroll, skip
    /// and banish".
    /// </summary>
    public sealed class ProgressionService : MonoBehaviour, IGameService, ITickService
    {
        [Header("Bootstrap")]
        [SerializeField] private int startPriority = ServicePriorities.StartProgression;
        [SerializeField] private int tickPriority = ServicePriorities.TickProgression;

        private GameSession session;
        private PlayerService player;
        private WeaponService weapons;
        private ProgressionConfig config;
        private XpProgression xp;
        private int pendingLevels;

        private readonly List<UpgradeOffer> choices = new List<UpgradeOffer>(4);
        private readonly List<UpgradeOffer> candidates = new List<UpgradeOffer>(48);
        private Func<UpgradeOffer, float> offerWeight;
        private readonly List<UpgradeOffer> replacements = new List<UpgradeOffer>(48);
        private readonly List<UpgradeOffer> picked = new List<UpgradeOffer>(1);
        private float openedAt;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        public int Level => xp.Level;
        public int Xp => xp.Xp;
        public int XpToNext => xp.XpToNext;
        public float XpFraction => xp.Fraction;

        /// <summary>The hero's weapons and passives, with their levels and the slots they fill.</summary>
        public RunBuild Build { get; private set; }

        /// <summary>The cards on offer now; empty unless the phase is <see cref="RunPhase.LevelUp"/>.</summary>
        public IReadOnlyList<UpgradeOffer> Choices => choices;

        /// <summary>Raised with the offer when a level-up opens.</summary>
        public event Action<IReadOnlyList<UpgradeOffer>> OnChoicesOffered;

        /// <summary>Raised with the card taken when a level-up closes.</summary>
        public event Action<UpgradeOffer> OnUpgradeChosen;

        /// <summary>Raised whenever the build changes (a card, a chest item, an evolution): the HUD's slots.</summary>
        public event Action OnBuildChanged;

        /// <summary>Reroll, skip and banish charges left this run.</summary>
        public RunCharges Charges { get; private set; } = new RunCharges();

        /// <summary>True while the next card picked is banished instead of taken.</summary>
        public bool BanishMode { get; private set; }

        /// <summary>Raised when the cards on offer change without closing the level-up (a reroll, a banish) or banish mode toggles.</summary>
        public event Action OnChoicesChanged;

        public void Initialize(ServiceRegistry services)
        {
            session = services.Get<GameSession>();
            player = services.Get<PlayerService>();
            weapons = services.Get<WeaponService>();
            config = session.Config.Progression;
            if (config == null) throw new InvalidOperationException("[Hordebreak] The RunConfig has no ProgressionConfig.");

            xp = new XpProgression(config.BaseXp, config.LinearGrowth, config.ExponentialGrowth);
            pendingLevels = 0;
            choices.Clear();
            offerWeight = o => o.Weight;
            Build = new RunBuild(config.WeaponSlots, config.PassiveSlots, config.PassiveMaxLevel, config.WeaponLevelWeight);
            foreach (WeaponDefinition owned in weapons.Owned) Build.AddWeapon(owned); // the starting weapon

            services.TryGet(out SaveService save);
            MetaBonuses shop = save != null ? save.Bonuses : null;
            int heroRerolls = player.Hero != null ? player.Hero.Rerolls : 0;
            Charges = new RunCharges((shop?.Rerolls ?? 0) + heroRerolls, shop?.Skips ?? 0, shop?.Banishes ?? 0);
            BanishMode = false;
        }

        /// <summary>Adds collected XP (the player's XP multiplier applies). Level-ups open on this service's next tick.</summary>
        public void AddXp(int amount)
        {
            int scaled = Mathf.RoundToInt(amount * player.Stats.XpMultiplier);
            pendingLevels += xp.Add(scaled);
        }

        public void Tick(float deltaTime)
        {
            if (session.Phase == RunPhase.LevelUp)
            {
                if (Time.unscaledTime - openedAt < config.ChoiceInputDelay) return;
                if (GameInput.RerollPressed) Reroll();
                else if (GameInput.SkipPressed) Skip();
                else if (GameInput.BanishPressed) ToggleBanish();
                else
                {
                    for (int i = 0; i < choices.Count; i++)
                    {
                        if (GameInput.ChoicePressed(i))
                        {
                            Choose(i);
                            break;
                        }
                    }
                }
                return;
            }

            if (session.IsRunning && pendingLevels > 0) OfferChoices();
        }

        /// <summary>
        /// Takes offer <paramref name="index"/>, applies it and resumes play; in banish mode, banishes it instead (see
        /// <see cref="Banish"/>). Ignored outside a level-up.
        /// </summary>
        public void Choose(int index)
        {
            if (session.Phase != RunPhase.LevelUp || index < 0 || index >= choices.Count) return;
            if (BanishMode)
            {
                Banish(index);
                return;
            }

            UpgradeOffer offer = choices[index];
            if (Build.Apply(offer)) ApplyEffect(offer);
            OnUpgradeChosen?.Invoke(offer);
            OnBuildChanged?.Invoke();
            CloseLevelUp();
        }

        /// <summary>Spends a reroll charge to draw new cards. False outside a level-up or with no charge left.</summary>
        public bool Reroll()
        {
            if (session.Phase != RunPhase.LevelUp || !Charges.TryUse(ChargeKind.Reroll)) return false;
            BanishMode = false;
            Draw();
            if (choices.Count == 0) CloseLevelUp();
            else OnChoicesChanged?.Invoke();
            return true;
        }

        /// <summary>Spends a skip charge: no card, <see cref="ProgressionConfig.SkipGold"/> gold, and play resumes.</summary>
        public bool Skip()
        {
            if (session.Phase != RunPhase.LevelUp || !Charges.TryUse(ChargeKind.Skip)) return false;
            session.AddGold(config.SkipGold);
            CloseLevelUp();
            return true;
        }

        /// <summary>Turns banish mode on or off. It only turns on with a banish charge left.</summary>
        public void ToggleBanish()
        {
            if (session.Phase != RunPhase.LevelUp) return;
            bool next = !BanishMode && Charges.Count(ChargeKind.Banish) > 0;
            if (next == BanishMode) return;
            BanishMode = next;
            OnChoicesChanged?.Invoke();
        }

        /// <summary>
        /// Spends a banish charge on card <paramref name="index"/>: its weapon or passive leaves the run, and a card that is
        /// not on offer yet takes its place (a fallback when nothing else can appear; the card goes if none is left).
        /// False if the card cannot be banished (a fallback or an evolution) or no charge is left.
        /// </summary>
        public bool Banish(int index)
        {
            if (session.Phase != RunPhase.LevelUp || index < 0 || index >= choices.Count) return false;
            UpgradeOffer offer = choices[index];
            if (!RunBuild.CanBanish(offer) || Charges.Count(ChargeKind.Banish) <= 0) return false;
            Charges.TryUse(ChargeKind.Banish);
            Build.Banish(offer);
            BanishMode = false;

            choices.RemoveAt(index);
            Build.Candidates(session.Config.Upgrades, replacements);
            RemoveShown(replacements);
            if (replacements.Count == 0)
            {
                Build.Fallbacks(session.Config.Upgrades, replacements);
                RemoveShown(replacements);
            }
            WeightedPicker.PickDistinct(replacements, offerWeight, 1, session.Random, picked);
            if (picked.Count > 0) choices.Insert(Mathf.Min(index, choices.Count), picked[0]);

            if (choices.Count == 0) CloseLevelUp();
            else OnChoicesChanged?.Invoke();
            return true;
        }

        // Drops from the list every card already on offer (same kind and item), so a replacement is never a twin.
        private void RemoveShown(List<UpgradeOffer> list)
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                for (int c = 0; c < choices.Count; c++)
                {
                    if (list[i].Kind == choices[c].Kind && list[i].Weapon == choices[c].Weapon && list[i].Upgrade == choices[c].Upgrade)
                    {
                        list.RemoveAt(i);
                        break;
                    }
                }
            }
        }

        private void CloseLevelUp()
        {
            choices.Clear();
            BanishMode = false;
            pendingLevels = Mathf.Max(0, pendingLevels - 1);
            session.SetPhase(RunPhase.Playing);
        }

        /// <summary>
        /// Carries out what an offer does to the hero, its build already updated: equips, levels or evolves a weapon, or
        /// applies a passive's or a fallback's effect. Chests call it for each item.
        /// </summary>
        public void ApplyEffect(UpgradeOffer offer)
        {
            switch (offer.Kind)
            {
                case OfferKind.NewWeapon: weapons.AddWeapon(offer.Weapon); break;
                case OfferKind.WeaponLevel: weapons.SetLevel(offer.Weapon, Build.LevelOf(offer.Weapon)); break;
                case OfferKind.Evolution: weapons.Evolve(offer.From, offer.Weapon); break;
                default:
                    if (offer.Upgrade != null) player.ApplyUpgrade(offer.Upgrade.Kind, offer.Upgrade.Amount);
                    break;
            }
        }

        /// <summary>
        /// Queues <paramref name="count"/> level-up card screens, as if the hero had levelled that many times without the
        /// XP (a keeper's free picks, GDD: Graveyard keepers). They open in turn once play resumes.
        /// </summary>
        public void GrantLevelUps(int count)
        {
            if (count > 0) pendingLevels += count;
        }

        /// <summary>Tells the HUD the build changed outside a level-up (a chest).</summary>
        public void NotifyBuildChanged() => OnBuildChanged?.Invoke();

        /// <summary>Testing (the cheat panel): gives a weapon as if from a card, if a slot is free.</summary>
        public bool GrantWeapon(WeaponDefinition weapon)
        {
            if (!Build.AddWeapon(weapon)) return false;
            weapons.AddWeapon(weapon);
            OnBuildChanged?.Invoke();
            return true;
        }

        /// <summary>Testing (the cheat panel): raises an owned weapon to its top level.</summary>
        public void MaxWeapon(WeaponDefinition weapon)
        {
            while (Build.LevelWeapon(weapon)) { }
            weapons.SetLevel(weapon, Build.LevelOf(weapon));
            OnBuildChanged?.Invoke();
        }

        /// <summary>Testing (the cheat panel): evolves an owned weapon now, whatever its level and passives.</summary>
        public bool CheatEvolve(WeaponDefinition weapon)
        {
            WeaponDefinition to = weapon != null ? weapon.Evolution : null;
            if (!Build.EvolveNow(weapon)) return false;
            weapons.Evolve(weapon, to);
            OnBuildChanged?.Invoke();
            return true;
        }

        /// <summary>Testing (the cheat panel): takes an owned weapon out of the build and off the hero, freeing its slot.</summary>
        public bool CheatRemoveWeapon(WeaponDefinition weapon)
        {
            if (!Build.RemoveWeapon(weapon)) return false;
            weapons.RemoveWeapon(weapon);
            OnBuildChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Testing (the cheat panel): sets a passive to <paramref name="stacks"/> (0 removes it), one stack at a time so
        /// each applies or takes back its effect as a card would. Stops at the cap or when no passive slot is free.
        /// </summary>
        public void CheatSetPassive(UpgradeDefinition passive, int stacks)
        {
            if (passive == null || !passive.IsPassive) return;
            while (Build.StacksOf(passive) < stacks && Build.AddStack(passive)) player.ApplyUpgrade(passive.Kind, passive.Amount);
            while (Build.StacksOf(passive) > Mathf.Max(0, stacks) && Build.RemoveStack(passive)) player.RemoveUpgrade(passive.Kind, passive.Amount);
            OnBuildChanged?.Invoke();
        }

        /// <summary>Times <paramref name="upgrade"/> is stacked in the build (a passive's level).</summary>
        public int StacksOf(UpgradeDefinition upgrade) => Build.StacksOf(upgrade);

        // Picks this level-up's cards: the build's candidates, or the fallbacks when none can appear.
        private void Draw()
        {
            Build.Candidates(session.Config.Upgrades, candidates);
            if (candidates.Count == 0) Build.Fallbacks(session.Config.Upgrades, candidates);
            WeightedPicker.PickDistinct(candidates, offerWeight, config.ChoicesPerLevel, session.Random, choices);
        }

        private void OfferChoices()
        {
            Draw();
            BanishMode = false;
            if (choices.Count == 0)
            {
                // Nothing at all to offer (no fallbacks in the pool): the levels pass silently.
                pendingLevels = 0;
                return;
            }

            if (!session.SetPhase(RunPhase.LevelUp))
            {
                choices.Clear();
                return;
            }
            openedAt = Time.unscaledTime;
            OnChoicesOffered?.Invoke(choices);
        }
    }
}
