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

        public int BaseXp => baseXp;
        public int LinearGrowth => linearGrowth;
        public float ExponentialGrowth => exponentialGrowth;
        public int ChoicesPerLevel => choicesPerLevel;
    }
}
