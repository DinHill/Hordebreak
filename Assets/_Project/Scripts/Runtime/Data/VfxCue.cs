using System;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>
    /// One effect to play when something happens: a one-shot sheet, its size and placement. Lives inside other data
    /// (a weapon's impact, an enemy's death). An empty cue (no sheet) plays nothing.
    /// </summary>
    [Serializable]
    public sealed class VfxCue
    {
        [SerializeField] private SpriteSheet sheet;
        [Tooltip("Whole numbers keep the pixels square.")]
        [SerializeField, Min(1f)] private float scale = 1f;
        [Tooltip("Stays on the player as they move (level-up, hurt).")]
        [SerializeField] private bool followPlayer;
        [Tooltip("Turns to face the way the hit came from (sheets that face right).")]
        [SerializeField] private bool alignToDirection;
        [Tooltip("Minimum seconds between two plays of this cue, so a busy frame doesn't stack dozens.")]
        [SerializeField, Min(0f)] private float minInterval;
        [Tooltip("Plays on real time, so it moves while the game is frozen (level-up menu).")]
        [SerializeField] private bool unscaledTime;

        public VfxCue() { }

        public VfxCue(SpriteSheet sheet, float scale = 1f, bool followPlayer = false, bool alignToDirection = false,
            float minInterval = 0f, bool unscaledTime = false)
        {
            this.sheet = sheet;
            this.scale = scale;
            this.followPlayer = followPlayer;
            this.alignToDirection = alignToDirection;
            this.minInterval = minInterval;
            this.unscaledTime = unscaledTime;
        }

        public SpriteSheet Sheet => sheet;
        public float Scale => scale;
        public bool FollowPlayer => followPlayer;
        public bool AlignToDirection => alignToDirection;
        public float MinInterval => minInterval;
        public bool UnscaledTime => unscaledTime;
        public bool IsEmpty => sheet == null;
    }
}
