using System;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>
    /// One effect to play when something happens: a pixel art sheet (the energy: a flash, a blast, a bolt from the sky),
    /// a voxel effect (the solid bits: sparks, chunks, embers flying in 3D), or both together, with their size and
    /// placement. Lives inside other data (a weapon's impact, an enemy's death). An empty cue (neither) plays nothing.
    /// <code>
    /// var hit = new VfxCue(zapSparks, 1f, alignToDirection: true, sheet: zapSheet);
    /// float seconds = hit.Duration; // the longer of the two
    /// </code>
    /// </summary>
    [Serializable]
    public sealed class VfxCue
    {
        [Tooltip("The energy: a one-shot pixel art sheet that stands up to the camera (or lies flat, as the sheet says).")]
        [SerializeField] private SpriteSheet sheet;
        [Tooltip("The sheet's art pixel scale: 1 = its own size.")]
        [SerializeField, Min(0.25f)] private float sheetScale = 1f;
        [Tooltip("The solid bits: voxel pieces flying in 3D with the sheet.")]
        [SerializeField] private VoxelEffect effect;
        [Tooltip("Scales the voxel effect: how far its pieces fly and how big they are.")]
        [SerializeField, Min(0.1f)] private float scale = 1f;
        [Tooltip("Stays on the player as they move (level-up, hurt).")]
        [SerializeField] private bool followPlayer;
        [Tooltip("Aims at the way the hit came from, or the way the player faces: cones of sparks, a blade's sweep.")]
        [SerializeField] private bool alignToDirection;
        [Tooltip("Minimum seconds between two plays of this cue, so a busy frame doesn't stack dozens.")]
        [SerializeField, Min(0f)] private float minInterval;
        [Tooltip("Plays on real time, so it moves while the game is frozen (level-up menu).")]
        [SerializeField] private bool unscaledTime;

        public VfxCue() { }

        public VfxCue(VoxelEffect effect, float scale = 1f, bool followPlayer = false, bool alignToDirection = false,
            float minInterval = 0f, bool unscaledTime = false, SpriteSheet sheet = null, float sheetScale = 1f)
        {
            this.sheet = sheet;
            this.sheetScale = sheetScale;
            this.effect = effect;
            this.scale = scale;
            this.followPlayer = followPlayer;
            this.alignToDirection = alignToDirection;
            this.minInterval = minInterval;
            this.unscaledTime = unscaledTime;
        }

        public SpriteSheet Sheet => sheet;
        public float SheetScale => sheetScale;
        public VoxelEffect Effect => effect;
        public float Scale => scale;
        public bool FollowPlayer => followPlayer;
        public bool AlignToDirection => alignToDirection;
        public float MinInterval => minInterval;
        public bool UnscaledTime => unscaledTime;
        public bool IsEmpty => effect == null && sheet == null;

        /// <summary>
        /// Seconds the cue plays: the longest of its sheet (played once), the sheet's ground sheet and its voxel effect.
        /// 0 when empty.
        /// </summary>
        public float Duration => Mathf.Max(sheet != null ? sheet.Duration : 0f,
            sheet != null && sheet.GroundSheet != null ? sheet.GroundSheet.Duration : 0f, effect != null ? effect.Duration : 0f);
    }
}
