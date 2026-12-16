using System;
using System.Collections.Generic;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>What a card or a chest item does to the build.</summary>
    public enum OfferKind
    {
        /// <summary>A weapon the hero does not own yet: takes a weapon slot at level 1.</summary>
        NewWeapon,
        /// <summary>One level for an owned weapon.</summary>
        WeaponLevel,
        /// <summary>A passive the hero does not own yet: takes a passive slot at one stack.</summary>
        NewPassive,
        /// <summary>One more stack of an owned passive.</summary>
        PassiveLevel,
        /// <summary>Mend or Gold: shown only when nothing else can appear; takes no slot.</summary>
        Fallback,
        /// <summary>A top-level weapon with its partner passive turns into its evolution (boss chests only).</summary>
        Evolution
    }

    /// <summary>One card on offer, or one chest item.</summary>
    public readonly struct UpgradeOffer
    {
        public readonly OfferKind Kind;
        /// <summary>The card's upgrade: the passive, the fallback or the weapon's unlock card. Null for weapon levels and evolutions.</summary>
        public readonly UpgradeDefinition Upgrade;
        /// <summary>The weapon it grants, levels or evolves into. Null for passives and fallbacks.</summary>
        public readonly WeaponDefinition Weapon;
        /// <summary>The weapon an evolution replaces.</summary>
        public readonly WeaponDefinition From;
        /// <summary>The level or stack count it brings the item to (1 for something new).</summary>
        public readonly int Level;
        /// <summary>The item's top level or stack count.</summary>
        public readonly int MaxLevel;
        public readonly float Weight;

        public UpgradeOffer(OfferKind kind, UpgradeDefinition upgrade, WeaponDefinition weapon, int level, int maxLevel, float weight,
            WeaponDefinition from = null)
        {
            Kind = kind;
            Upgrade = upgrade;
            Weapon = weapon;
            From = from;
            Level = level;
            MaxLevel = maxLevel;
            Weight = weight;
        }

        public bool IsWeapon => Weapon != null;

        public string Title => Weapon != null ? Weapon.DisplayName : Upgrade != null ? Upgrade.Title : "";

        /// <summary>The card text: what a new item is, or what this level adds.</summary>
        public string Description
        {
            get
            {
                switch (Kind)
                {
                    case OfferKind.NewWeapon: return Weapon.Description;
                    case OfferKind.WeaponLevel: return WeaponLevels.Describe(Weapon.Levels, Level);
                    case OfferKind.Evolution: return $"{From.DisplayName} evolves: {Weapon.Description}";
                    default: return Upgrade != null ? Upgrade.Description : "";
                }
            }
        }

        public Texture2D Icon => Weapon != null ? Weapon.Icon : Upgrade != null ? Upgrade.Icon : null;
    }

    /// <summary>
    /// The hero's build for one run: owned weapons and their levels, owned passives and their stacks, within the slot
    /// limits. It answers which cards may appear on a level-up, which items a chest can give and which weapons are ready
    /// to evolve, and it records each choice. It changes no stats itself: the services apply the effects. Pure, so
    /// tests cover it. Design: GDD, "Weapon levels, slots and evolutions" and "Chests and rewards".
    /// <code>
    /// var build = new RunBuild(5, 5, 5, 1.3f);
    /// build.AddWeapon(startingWeapon);
    /// build.Candidates(run.Upgrades, offers);   // then pick three by weight
    /// build.Apply(offers[chosen]);
    /// </code>
    /// </summary>
    public sealed class RunBuild
    {
        private readonly List<WeaponDefinition> weapons = new List<WeaponDefinition>(8);
        private readonly List<int> weaponLevels = new List<int>(8);
        private readonly List<UpgradeDefinition> passives = new List<UpgradeDefinition>(8);
        private readonly List<int> passiveStacks = new List<int>(8);
        private readonly HashSet<ScriptableObject> banished = new HashSet<ScriptableObject>();

        public int WeaponSlots { get; }
        public int PassiveSlots { get; }
        public int PassiveMaxLevel { get; }
        public float WeaponLevelWeight { get; }

        public IReadOnlyList<WeaponDefinition> Weapons => weapons;
        public IReadOnlyList<UpgradeDefinition> Passives => passives;
        public bool WeaponSlotsFull => weapons.Count >= WeaponSlots;
        public bool PassiveSlotsFull => passives.Count >= PassiveSlots;

        public RunBuild(int weaponSlots, int passiveSlots, int passiveMaxLevel, float weaponLevelWeight)
        {
            WeaponSlots = Math.Max(1, weaponSlots);
            PassiveSlots = Math.Max(0, passiveSlots);
            PassiveMaxLevel = Math.Max(1, passiveMaxLevel);
            WeaponLevelWeight = Math.Max(0f, weaponLevelWeight);
        }

        public bool HasWeapon(WeaponDefinition weapon) => weapon != null && weapons.Contains(weapon);

        /// <summary>Weapons and passives banished this run.</summary>
        public int BanishedCount => banished.Count;

        /// <summary>True if <paramref name="item"/> (a weapon or a passive) was banished this run.</summary>
        public bool IsBanished(ScriptableObject item) => item != null && banished.Contains(item);

        /// <summary>A card that can be banished: a weapon or a passive, new or a level. Fallbacks and evolutions cannot.</summary>
        public static bool CanBanish(UpgradeOffer offer) =>
            offer.Kind != OfferKind.Fallback && offer.Kind != OfferKind.Evolution && (offer.Weapon != null || offer.Upgrade != null);

        /// <summary>
        /// Removes the card's weapon or passive from the rest of the run: it never shows on a level-up or in a chest again.
        /// An owned item keeps its slot and level. False if the card cannot be banished (see <see cref="CanBanish"/>).
        /// </summary>
        public bool Banish(UpgradeOffer offer)
        {
            if (!CanBanish(offer)) return false;
            return banished.Add(offer.Weapon != null ? offer.Weapon : (ScriptableObject)offer.Upgrade);
        }

        /// <summary>The weapon's level, or 0 if it is not owned.</summary>
        public int LevelOf(WeaponDefinition weapon)
        {
            int i = weapon != null ? weapons.IndexOf(weapon) : -1;
            return i >= 0 ? weaponLevels[i] : 0;
        }

        /// <summary>The passive's stacks, or 0 if it is not owned.</summary>
        public int StacksOf(UpgradeDefinition passive)
        {
            int i = passive != null ? passives.IndexOf(passive) : -1;
            return i >= 0 ? passiveStacks[i] : 0;
        }

        /// <summary>The most stacks the passive can reach: its own max, at most the build's passive cap.</summary>
        public int PassiveCap(UpgradeDefinition passive) => passive == null ? 0 : Math.Min(passive.MaxStacks, PassiveMaxLevel);

        public static int MaxLevelOf(WeaponDefinition weapon) => weapon == null ? 0 : WeaponLevels.MaxLevel(weapon.Levels);

        /// <summary>Adds a weapon at level 1. False if owned, null or every weapon slot is full.</summary>
        public bool AddWeapon(WeaponDefinition weapon)
        {
            if (weapon == null || HasWeapon(weapon) || WeaponSlotsFull) return false;
            weapons.Add(weapon);
            weaponLevels.Add(1);
            return true;
        }

        /// <summary>Raises an owned weapon one level. False if not owned or already at its top level.</summary>
        public bool LevelWeapon(WeaponDefinition weapon)
        {
            int i = weapon != null ? weapons.IndexOf(weapon) : -1;
            if (i < 0 || weaponLevels[i] >= MaxLevelOf(weapon)) return false;
            weaponLevels[i]++;
            return true;
        }

        /// <summary>Adds one stack of a passive, taking a slot if it is new. False if capped, full or not a passive.</summary>
        public bool AddStack(UpgradeDefinition passive)
        {
            if (passive == null || !passive.IsPassive) return false;
            int i = passives.IndexOf(passive);
            if (i < 0)
            {
                if (PassiveSlotsFull || PassiveCap(passive) < 1) return false;
                passives.Add(passive);
                passiveStacks.Add(1);
                return true;
            }
            if (passiveStacks[i] >= PassiveCap(passive)) return false;
            passiveStacks[i]++;
            return true;
        }

        /// <summary>
        /// Replaces <paramref name="from"/> with its evolution in the same slot. False if it is not ready (see
        /// <see cref="IsReadyToEvolve"/>).
        /// </summary>
        public bool Evolve(WeaponDefinition from)
        {
            if (!IsReadyToEvolve(from)) return false;
            int i = weapons.IndexOf(from);
            weapons[i] = from.Evolution;
            weaponLevels[i] = 1;
            return true;
        }

        /// <summary>
        /// Testing (the cheat panel): replaces <paramref name="from"/> with its evolution whatever its level and passives.
        /// False if it is not owned, has no evolution or the evolution is already owned.
        /// </summary>
        public bool EvolveNow(WeaponDefinition from)
        {
            int i = from != null ? weapons.IndexOf(from) : -1;
            if (i < 0 || from.Evolution == null || HasWeapon(from.Evolution)) return false;
            weapons[i] = from.Evolution;
            weaponLevels[i] = 1;
            return true;
        }

        /// <summary>Testing (the cheat panel): takes an owned weapon out, freeing its slot. False if it is not owned.</summary>
        public bool RemoveWeapon(WeaponDefinition weapon)
        {
            int i = weapon != null ? weapons.IndexOf(weapon) : -1;
            if (i < 0) return false;
            weapons.RemoveAt(i);
            weaponLevels.RemoveAt(i);
            return true;
        }

        /// <summary>
        /// Testing (the cheat panel): takes one stack off an owned passive; its last stack frees the slot. False if it
        /// is not owned.
        /// </summary>
        public bool RemoveStack(UpgradeDefinition passive)
        {
            int i = passive != null ? passives.IndexOf(passive) : -1;
            if (i < 0) return false;
            if (--passiveStacks[i] <= 0)
            {
                passives.RemoveAt(i);
                passiveStacks.RemoveAt(i);
            }
            return true;
        }

        /// <summary>Formula (GDD): weapon level = top level and partner passive stacks >= 1, and it has an evolution not yet owned.</summary>
        public bool IsReadyToEvolve(WeaponDefinition weapon) =>
            weapon != null && weapon.Evolution != null && !HasWeapon(weapon.Evolution) && LevelOf(weapon) >= MaxLevelOf(weapon) &&
            weapon.Partner != null && StacksOf(weapon.Partner) >= 1;

        /// <summary>
        /// Clears <paramref name="results"/> and adds every card that may appear on a level-up now, each with its weight:
        /// new weapons while a weapon slot is free, levels for owned weapons below their top, new passives while a passive
        /// slot is free, stacks for owned passives below their cap. Banished items and fallbacks are left out (see
        /// <see cref="Fallbacks"/>).
        /// </summary>
        public void Candidates(IReadOnlyList<UpgradeDefinition> pool, List<UpgradeOffer> results)
        {
            results.Clear();
            if (pool != null)
            {
                for (int i = 0; i < pool.Count; i++)
                {
                    UpgradeDefinition u = pool[i];
                    if (u == null || u.Weight <= 0f || u.IsFallback) continue;
                    if (u.Kind == UpgradeKind.NewWeapon)
                    {
                        if (u.Weapon == null || HasWeapon(u.Weapon) || WeaponSlotsFull || OwnsEvolutionOf(u.Weapon) || IsBanished(u.Weapon)) continue;
                        results.Add(new UpgradeOffer(OfferKind.NewWeapon, u, u.Weapon, 1, MaxLevelOf(u.Weapon), u.Weight));
                    }
                    else if (StacksOf(u) == 0 && !IsBanished(u))
                    {
                        if (!PassiveSlotsFull && PassiveCap(u) >= 1)
                            results.Add(new UpgradeOffer(OfferKind.NewPassive, u, null, 1, PassiveCap(u), u.Weight));
                    }
                }
            }
            Upgradables(results, false, pool);
        }

        /// <summary>
        /// Adds a level for every owned weapon below its top level and a stack for every owned passive below its cap: what
        /// a chest can give; banished items are left out. Clears <paramref name="results"/> first when <paramref name="clear"/>.
        /// </summary>
        public void Upgradables(List<UpgradeOffer> results, bool clear = true, IReadOnlyList<UpgradeDefinition> pool = null)
        {
            if (clear) results.Clear();
            for (int i = 0; i < weapons.Count; i++)
            {
                WeaponDefinition w = weapons[i];
                int max = MaxLevelOf(w);
                if (weaponLevels[i] >= max || IsBanished(w)) continue;
                results.Add(new UpgradeOffer(OfferKind.WeaponLevel, UnlockCard(w, pool), w, weaponLevels[i] + 1, max, WeaponLevelWeight));
            }
            for (int i = 0; i < passives.Count; i++)
            {
                UpgradeDefinition p = passives[i];
                int cap = PassiveCap(p);
                if (passiveStacks[i] >= cap || IsBanished(p)) continue;
                results.Add(new UpgradeOffer(OfferKind.PassiveLevel, p, null, passiveStacks[i] + 1, cap, Math.Max(0.05f, p.Weight)));
            }
        }

        /// <summary>Clears <paramref name="results"/> and adds the fallback cards (Mend, Gold) in the pool.</summary>
        public void Fallbacks(IReadOnlyList<UpgradeDefinition> pool, List<UpgradeOffer> results)
        {
            results.Clear();
            if (pool == null) return;
            for (int i = 0; i < pool.Count; i++)
            {
                UpgradeDefinition u = pool[i];
                if (u != null && u.IsFallback) results.Add(new UpgradeOffer(OfferKind.Fallback, u, null, 1, 1, 1f));
            }
        }

        /// <summary>Clears <paramref name="results"/> and adds an evolution item for every owned weapon ready to evolve.</summary>
        public void ReadyEvolutions(List<UpgradeOffer> results)
        {
            results.Clear();
            for (int i = 0; i < weapons.Count; i++)
            {
                WeaponDefinition w = weapons[i];
                if (IsReadyToEvolve(w)) results.Add(new UpgradeOffer(OfferKind.Evolution, null, w.Evolution, 1, 1, 1f, w));
            }
        }

        /// <summary>Records <paramref name="offer"/> in the build. False if it no longer fits (taken twice in one chest, say).</summary>
        public bool Apply(UpgradeOffer offer)
        {
            switch (offer.Kind)
            {
                case OfferKind.NewWeapon: return AddWeapon(offer.Weapon);
                case OfferKind.WeaponLevel: return LevelWeapon(offer.Weapon);
                case OfferKind.NewPassive:
                case OfferKind.PassiveLevel: return AddStack(offer.Upgrade);
                case OfferKind.Evolution: return Evolve(offer.From);
                default: return true; // fallbacks take no slot
            }
        }

        private bool OwnsEvolutionOf(WeaponDefinition weapon) => weapon.Evolution != null && HasWeapon(weapon.Evolution);

        private static UpgradeDefinition UnlockCard(WeaponDefinition weapon, IReadOnlyList<UpgradeDefinition> pool)
        {
            if (pool == null) return null;
            for (int i = 0; i < pool.Count; i++)
                if (pool[i] != null && pool[i].Weapon == weapon) return pool[i];
            return null;
        }
    }
}
