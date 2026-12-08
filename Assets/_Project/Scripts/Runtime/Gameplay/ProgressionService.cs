using System;
using System.Collections.Generic;
using Hordebreak.Bootstrap;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Gameplay
{
    /// <summary>
    /// XP and level-ups. Collected XP fills <see cref="XpProgression"/>; each level gained opens a
    /// level-up (time frozen) offering upgrades rolled by <see cref="WeightedPicker"/>. The player picks
    /// one with the number keys or a click; several levels gained at once open one after another.
    /// Design: design/game-brief.md, "XP and level-ups".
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

        private readonly List<UpgradeDefinition> choices = new List<UpgradeDefinition>(4);
        private readonly Dictionary<UpgradeDefinition, int> stacks = new Dictionary<UpgradeDefinition, int>();
        private Func<UpgradeDefinition, float> offerWeight;

        public int StartPriority => startPriority;
        public int TickPriority => tickPriority;

        public int Level => xp.Level;
        public int Xp => xp.Xp;
        public int XpToNext => xp.XpToNext;
        public float XpFraction => xp.Fraction;

        /// <summary>The upgrades on offer now; empty unless the phase is <see cref="RunPhase.LevelUp"/>.</summary>
        public IReadOnlyList<UpgradeDefinition> Choices => choices;

        /// <summary>Raised with the offer when a level-up opens.</summary>
        public event Action<IReadOnlyList<UpgradeDefinition>> OnChoicesOffered;

        /// <summary>Raised with the upgrade taken when a level-up closes.</summary>
        public event Action<UpgradeDefinition> OnUpgradeChosen;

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
            stacks.Clear();
            offerWeight = OfferWeight;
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

            UpgradeDefinition upgrade = choices[index];
            stacks[upgrade] = StacksOf(upgrade) + 1;

            if (upgrade.Kind == UpgradeKind.NewWeapon) weapons.AddWeapon(upgrade.Weapon);
            else player.ApplyUpgrade(upgrade.Kind, upgrade.Amount);

            choices.Clear();
            pendingLevels = Mathf.Max(0, pendingLevels - 1);
            OnUpgradeChosen?.Invoke(upgrade);
            session.SetPhase(RunPhase.Playing);
        }

        /// <summary>Times <paramref name="upgrade"/> was taken this run.</summary>
        public int StacksOf(UpgradeDefinition upgrade) => upgrade != null && stacks.TryGetValue(upgrade, out int n) ? n : 0;

        private void OfferChoices()
        {
            WeightedPicker.PickDistinct(session.Config.Upgrades, offerWeight, config.ChoicesPerLevel, session.Random, choices);
            if (choices.Count == 0)
            {
                // Every upgrade is maxed out: nothing to offer, so the levels pass silently.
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

        private float OfferWeight(UpgradeDefinition upgrade)
        {
            if (upgrade == null || StacksOf(upgrade) >= upgrade.MaxStacks) return 0f;
            if (upgrade.Kind == UpgradeKind.NewWeapon && (upgrade.Weapon == null || weapons.Has(upgrade.Weapon))) return 0f;
            return upgrade.Weight;
        }
    }
}
