using Hordebreak.Core;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>One card in the level-up offer.</summary>
    [CreateAssetMenu(menuName = "Hordebreak/Upgrade", fileName = "Upgrade")]
    public sealed class UpgradeDefinition : ScriptableObject
    {
        [SerializeField] private string title = "Upgrade";
        [SerializeField, TextArea] private string description = "";
        [SerializeField] private UpgradeKind kind = UpgradeKind.Damage;
        [Tooltip("Size of the change. Percent kinds take whole percents (10 = +10%).")]
        [SerializeField] private float amount = 10f;
        [Tooltip("How many times it can be taken in one run.")]
        [SerializeField, Min(1)] private int maxStacks = 5;
        [Tooltip("Relative chance of being offered. 0 = never.")]
        [SerializeField, Min(0f)] private float weight = 1f;
        [Tooltip("NewWeapon only: the weapon it grants.")]
        [SerializeField] private WeaponDefinition weapon;
        [Tooltip("The HUD and card icon (16 x 16 pixel art). NewWeapon cards use the weapon's.")]
        [SerializeField] private Texture2D icon;

        public string Title => title;
        public string Description => description;
        public UpgradeKind Kind => kind;
        public float Amount => amount;
        public int MaxStacks => maxStacks;
        public float Weight => weight;
        public WeaponDefinition Weapon => weapon;
        public Texture2D Icon => icon != null ? icon : weapon != null ? weapon.Icon : null;

        /// <summary>A passive: a stat the hero keeps in a passive slot (not a weapon card, not a fallback).</summary>
        public bool IsPassive => kind != UpgradeKind.NewWeapon && !IsFallback;

        /// <summary>A fallback card (Mend, Gold): offered only when nothing else can appear, and taking no slot.</summary>
        public bool IsFallback => kind == UpgradeKind.Heal || kind == UpgradeKind.Gold;
    }
}
