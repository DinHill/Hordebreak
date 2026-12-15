using Hordebreak.Core;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>
    /// A playable hero: a starting weapon, a bonus on top of the shared base stats (PlayerConfig), a voxel rig and the
    /// goal that unlocks them. The id in the save file is the asset name. Balance sheet: Characters tab. Design: GDD,
    /// "Characters".
    /// </summary>
    [CreateAssetMenu(menuName = "Hordebreak/Hero", fileName = "Hero")]
    public sealed class HeroDefinition : ScriptableObject
    {
        [SerializeField] private string displayName = "Hero";
        [SerializeField, TextArea(1, 3)] private string description = "";
        [Tooltip("The bonus line on the hero's card.")]
        [SerializeField] private string bonusText = "";
        [Tooltip("Fills the first weapon slot at level 1. Empty: the run's starting weapon.")]
        [SerializeField] private WeaponDefinition startingWeapon;
        [Tooltip("The 3D voxel hero. Empty: the PlayerConfig's rig.")]
        [SerializeField] private VoxelRig rig;
        [Tooltip("The hero select card's picture: the rig, drawn by Build Survivor Content into Art/Pixel/Portraits. Empty: the starting weapon's icon.")]
        [SerializeField] private Texture2D portrait;

        [Header("Bonus")]
        [SerializeField] private float maxHealthBonus;
        [Tooltip("Whole percents: -10 = 10% slower.")]
        [SerializeField] private float moveSpeedPercent;
        [Tooltip("Health regenerated per second.")]
        [SerializeField, Min(0f)] private float regenerationBonus;
        [SerializeField, Min(0)] private int rerolls;
        [Tooltip("Whole percents of extra size for the area weapons only (the Ashwitch: 15). Adds with Breadth cards.")]
        [SerializeField] private float areaPercent;

        [Header("Unlock")]
        [SerializeField] private HeroGoal goal = HeroGoal.None;
        [SerializeField, Min(1)] private int goalAmount = 1;
        [Tooltip("The goal as the locked card shows it (\"Defeat a Warden\").")]
        [SerializeField] private string goalText = "";

        public string Id => name;
        public string DisplayName => displayName;
        public string Description => description;
        public string BonusText => bonusText;
        public WeaponDefinition StartingWeapon => startingWeapon;
        public VoxelRig Rig => rig;
        public Texture2D Portrait => portrait;
        public float MaxHealthBonus => maxHealthBonus;
        public float MoveSpeedPercent => moveSpeedPercent;
        public float RegenerationBonus => regenerationBonus;
        public int Rerolls => rerolls;
        public float AreaPercent => areaPercent;
        public HeroGoal Goal => goal;
        public int GoalAmount => goalAmount;
        public string GoalText => goalText;
    }
}
