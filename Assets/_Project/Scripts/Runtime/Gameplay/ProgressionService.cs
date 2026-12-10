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
    /// once open one after another. Chests apply their items through <see cref="ApplyEffect"/> too.
    /// Design: GDD, "Upgrades and level-up", "XP and levelling" and "Weapon levels, slots and evolutions".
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
                for (int i = 0; i < choices.Count; i++)
                {
                    if (GameInput.ChoicePressed(i))
                    {
                        Choose(i);
                        break;
                    }
                }
                return;
            }

            if (session.IsRunning && pendingLevels > 0) OfferChoices();
        }

        /// <summary>Takes offer <paramref name="index"/>, applies it and resumes play. Ignored outside a level-up.</summary>
        public void Choose(int index)
        {
            if (session.Phase != RunPhase.LevelUp || index < 0 || index >= choices.Count) return;

            UpgradeOffer offer = choices[index];
            if (Build.Apply(offer)) ApplyEffect(offer);
            choices.Clear();
            pendingLevels = Mathf.Max(0, pendingLevels - 1);
            OnUpgradeChosen?.Invoke(offer);
            OnBuildChanged?.Invoke();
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

        /// <summary>Times <paramref name="upgrade"/> is stacked in the build (a passive's level).</summary>
        public int StacksOf(UpgradeDefinition upgrade) => Build.StacksOf(upgrade);

        private void OfferChoices()
        {
            Build.Candidates(session.Config.Upgrades, candidates);
            if (candidates.Count == 0) Build.Fallbacks(session.Config.Upgrades, candidates);
            WeightedPicker.PickDistinct(candidates, offerWeight, config.ChoicesPerLevel, session.Random, choices);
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
            OnChoicesOffered?.Invoke(choices);
        }
    }
}
