using System;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>
    /// One effect to play when something happens: a voxel effect, its size and placement. Lives inside other data
    /// (a weapon's impact, an enemy's death). An empty cue (no effect) plays nothing.
    /// </summary>
    [Serializable]
    public sealed class VfxCue
    {
        [SerializeField] private VoxelEffect effect;
        [Tooltip("Scales the whole effect: how far its pieces fly and how big they are.")]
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
            float minInterval = 0f, bool unscaledTime = false)
        {
            this.effect = effect;
            this.scale = scale;
            this.followPlayer = followPlayer;
            this.alignToDirection = alignToDirection;
            this.minInterval = minInterval;
            this.unscaledTime = unscaledTime;
        }

        public VoxelEffect Effect => effect;
        public float Scale => scale;
        public bool FollowPlayer => followPlayer;
        public bool AlignToDirection => alignToDirection;
        public float MinInterval => minInterval;
        public bool UnscaledTime => unscaledTime;
        public bool IsEmpty => effect == null;
    }
}
