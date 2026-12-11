using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>The XP curve and the level-up offer. See <c>XpProgression</c> for the formula.</summary>
    [CreateAssetMenu(menuName = "Hordebreak/Progression Config", fileName = "ProgressionConfig")]
    public sealed class ProgressionConfig : ScriptableObject
    {
        [Tooltip("XP from level 1 to 2.")]
        [SerializeField, Min(1)] private int baseXp = 5;
        [Tooltip("XP added to the requirement per level.")]
        [SerializeField, Min(0)] private int linearGrowth = 6;
        [Tooltip("Multiplier applied per level on top of the linear growth (1 = none).")]
        [SerializeField, Min(1f)] private float exponentialGrowth = 1.03f;
        [Tooltip("Upgrades offered per level-up.")]
        [SerializeField, Range(1, 4)] private int choicesPerLevel = 3;

        [Header("Build (GDD: weapon levels, slots and evolutions)")]
        [Tooltip("Weapons the hero can own at once, the starting weapon included.")]
        [SerializeField, Min(1)] private int weaponSlots = 5;
        [Tooltip("Passives the hero can own at once.")]
        [SerializeField, Min(0)] private int passiveSlots = 5;
        [Tooltip("The most stacks of one passive (a passive's own max stacks can be lower).")]
        [SerializeField, Min(1)] private int passiveMaxLevel = 5;
        [Tooltip("Offer weight of a card that levels an owned weapon (new weapons and passives use their card's weight).")]
        [SerializeField, Min(0f)] private float weaponLevelWeight = 1.3f;

        [Header("Reroll, skip and banish (GDD)")]
        [Tooltip("Gold for skipping a level-up's cards.")]
        [SerializeField, Min(0)] private int skipGold = 10;
        [Tooltip("Seconds after a level-up opens before keys and buttons pick a card, so a key held while running cannot pick one by accident.")]
        [SerializeField, Min(0f)] private float choiceInputDelay = 0.25f;

        public int BaseXp => baseXp;
        public int SkipGold => skipGold;
        public float ChoiceInputDelay => choiceInputDelay;
        public int LinearGrowth => linearGrowth;
        public float ExponentialGrowth => exponentialGrowth;
        public int ChoicesPerLevel => choicesPerLevel;
        public int WeaponSlots => weaponSlots;
        public int PassiveSlots => passiveSlots;
        public int PassiveMaxLevel => passiveMaxLevel;
        public float WeaponLevelWeight => weaponLevelWeight;
    }
}
