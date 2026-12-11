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

        [Header("Ground warnings")]
        [Tooltip("The looping circle that marks where an attack will land (flat, sized to the attack).")]
        [SerializeField] private SpriteSheet telegraph;
        [Tooltip("The looping bar that marks a charge's path (flat, pivot at its start, stretched along the charge).")]
        [SerializeField] private SpriteSheet telegraphLine;

        [Header("Hit reaction (monsters)")]
        [Tooltip("Seconds a monster reacts to a hit: a white flash, a red flush and a squash that springs back.")]
        [SerializeField, Min(0.02f)] private float hitSeconds = 0.16f;
        [Tooltip("Share of the reaction drawn white before the red flush.")]
        [SerializeField, Range(0f, 1f)] private float hitWhiteShare = 0.35f;
        [Tooltip("How flat and wide a hit squashes a monster (0.2 = 20% shorter at the hit).")]
        [SerializeField, Range(0f, 0.6f)] private float hitSquash = 0.22f;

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
        public SpriteSheet Telegraph => telegraph;
        public SpriteSheet TelegraphLine => telegraphLine;
        public float HitSeconds => hitSeconds;
        public float HitWhiteShare => hitWhiteShare;
        public float HitSquash => hitSquash;
        public float HurtShake => hurtShake;
        public float BossShake => bossShake;
    }
}
