using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>The run's shared effects (the ones that belong to no weapon or enemy) and the effect budget.</summary>
    [CreateAssetMenu(menuName = "Hordebreak/Vfx Config", fileName = "VfxConfig")]
    public sealed class VfxConfig : ScriptableObject
    {
        [Tooltip("Effects alive at once; past it, new ones are skipped. Pooled before play.")]
        [SerializeField, Min(1)] private int maxEffects = 256;
        [Tooltip("Pieces of one voxel model (a kind of spark, ring or puff) drawn at once; past it, the extra pieces are skipped.")]
        [SerializeField, Min(1)] private int maxPiecesPerModel = 2048;
        [SerializeField] private VfxCue levelUp = new VfxCue();
        [SerializeField] private VfxCue playerHurt = new VfxCue();
        [SerializeField] private VfxCue gemCollected = new VfxCue();

        [Header("Camera shake")]
        [Tooltip("Art pixels (1/24 unit) the camera jolts when the player is hit.")]
        [SerializeField, Min(0f)] private float hurtShake = 3f;
        [Tooltip("Art pixels (1/24 unit) the camera jolts when a boss arrives or dies.")]
        [SerializeField, Min(0f)] private float bossShake = 6f;

        public int MaxEffects => maxEffects;
        public int MaxPiecesPerModel => maxPiecesPerModel;
        public VfxCue LevelUp => levelUp;
        public VfxCue PlayerHurt => playerHurt;
        public VfxCue GemCollected => gemCollected;
        public float HurtShake => hurtShake;
        public float BossShake => bossShake;
    }
}
