using System;
using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>How one layer of a voxel effect moves its pieces.</summary>
    public enum EffectMotionKind
    {
        /// <summary>Pieces fly out from the centre (all round, or in a cone round the effect's direction), rise, fall and
        /// spin: sparks, shards, smoke puffs.</summary>
        Burst,
        /// <summary>One flat ring per piece, spreading from the start reach to the end reach: shock waves.</summary>
        Ring,
        /// <summary>A pillar standing on the centre, growing from the start reach to the end reach in height: lightning,
        /// light from the sky.</summary>
        Column,
        /// <summary>Pieces swing round the centre at the reach, across the spread, starting at its near edge: a blade's
        /// sweep.</summary>
        Sweep
    }

    /// <summary>
    /// One layer of a voxel effect: what motion its pieces follow, how many, when, how far and how big. The model it draws
    /// lives with the caller (Data.VoxelEffect). Every value is in world units, seconds and degrees.
    /// </summary>
    [Serializable]
    public struct EffectMotion
    {
        public EffectMotionKind Kind;
        /// <summary>Pieces in the layer.</summary>
        public int Count;
        /// <summary>Seconds after the effect starts that the layer appears.</summary>
        public float Delay;
        /// <summary>Seconds the layer lasts.</summary>
        public float Duration;
        /// <summary>Burst: the slowest and fastest outward speed (units per second).</summary>
        public float SpeedMin;
        public float SpeedMax;
        /// <summary>Burst: the upward speed a piece starts with (a random share of it, from half to all).</summary>
        public float Lift;
        /// <summary>Burst: downward pull (units per second squared). Negative floats pieces up.</summary>
        public float Gravity;
        /// <summary>Burst: how fast outward speed dies away (per second); 0 keeps it.</summary>
        public float Drag;
        /// <summary>Burst and Sweep: degrees the pieces spread across, centred on the effect's direction. 360 = all round.</summary>
        public float Spread;
        /// <summary>Degrees per second a piece turns (Burst: tumbles, either way; Ring and Column: about the vertical).</summary>
        public float Spin;
        /// <summary>Height above the ground (units) a piece starts at.</summary>
        public float Height;
        /// <summary>A piece's size (its model's scale) at the start and the end.</summary>
        public float StartSize;
        public float EndSize;
        /// <summary>Ring: radius; Column: height; Sweep: distance from the centre. At the start and the end.</summary>
        public float StartReach;
        public float EndReach;
    }

    /// <summary>Where one piece of an effect is, and how it is turned and sized, at one moment.</summary>
    public struct EffectPose
    {
        public bool Visible;
        /// <summary>From the effect's centre on the ground, in world axes (y up).</summary>
        public Vector3 Offset;
        public Quaternion Rotation;
        public Vector3 Scale;
    }

    /// <summary>
    /// The voxel effects' motion: where piece <c>index</c> of a layer is at a given age, from the layer's numbers and the
    /// effect's seed alone. Nothing is stored per piece, so a burst of fifty sparks costs one struct, and the same seed
    /// always plays the same way. Pure: EditMode tests cover it. Design: design/game-brief.md, "Look and references".
    /// <code>
    /// EffectPose pose = EffectMath.Pose(layer.Motion, i, seed, age, directionDegrees);
    /// if (pose.Visible) batch.Add(Matrix4x4.TRS(centre + pose.Offset, pose.Rotation, pose.Scale));
    /// </code>
    /// </summary>
    public static class EffectMath
    {
        /// <summary>Spread at or above this many degrees means all round: the pieces share the circle evenly.</summary>
        public const float FullCircle = 360f;

        /// <summary>How long the layer runs from the effect's start: its delay plus its duration.</summary>
        public static float End(in EffectMotion motion) => Mathf.Max(0f, motion.Delay) + Mathf.Max(0f, motion.Duration);

        /// <summary>
        /// Piece <paramref name="index"/> of <paramref name="motion"/> at <paramref name="age"/> seconds into the effect,
        /// aimed at <paramref name="directionDegrees"/> (0 = +x on the ground, counter-clockwise from above).
        /// </summary>
        public static EffectPose Pose(in EffectMotion motion, int index, int seed, float age, float directionDegrees)
        {
            float t = age - motion.Delay;
            if (t < 0f || t > motion.Duration || motion.Duration <= 0f || index < 0 || index >= motion.Count)
                return new EffectPose { Visible = false, Rotation = Quaternion.identity, Scale = Vector3.zero };

            float u = t / motion.Duration;
            float size = Mathf.Lerp(motion.StartSize, motion.EndSize, u);
            float reach = Mathf.Lerp(motion.StartReach, motion.EndReach, EaseOut(u));
            switch (motion.Kind)
            {
                case EffectMotionKind.Ring:
                {
                    float yaw = index * (FullCircle / Mathf.Max(1, motion.Count)) + motion.Spin * t;
                    return Make(new Vector3(0f, motion.Height, 0f), Quaternion.Euler(0f, yaw, 0f), new Vector3(reach, size, reach));
                }
                case EffectMotionKind.Column:
                {
                    float yaw = index * (FullCircle / Mathf.Max(1, motion.Count)) + motion.Spin * t;
                    return Make(new Vector3(0f, motion.Height, 0f), Quaternion.Euler(0f, yaw, 0f), new Vector3(size, reach, size));
                }
                case EffectMotionKind.Sweep:
                {
                    float lag = motion.Count > 1 ? index / (float)(motion.Count - 1) * 0.25f : 0f; // trailing pieces lag
                    float swing = Mathf.Lerp(-motion.Spread * 0.5f, motion.Spread * 0.5f, EaseOut(Mathf.Clamp01(u - lag) / (1f - lag)));
                    float angle = directionDegrees + swing;
                    Vector2 at = Direction(angle) * reach;
                    // The piece's front (+z) points along the swing, so a blade model leads with its edge.
                    Quaternion face = Quaternion.LookRotation(new Vector3(-Mathf.Sin(angle * Mathf.Deg2Rad), 0f, Mathf.Cos(angle * Mathf.Deg2Rad)));
                    return Make(new Vector3(at.x, motion.Height, at.y), face, Vector3.one * size * (1f - lag));
                }
                default:
                    return Burst(motion, index, seed, t, size, directionDegrees);
            }
        }

        private static EffectPose Burst(in EffectMotion motion, int index, int seed, float t, float size, float directionDegrees)
        {
            float r1 = Hash01(seed, index, 1), r2 = Hash01(seed, index, 2), r3 = Hash01(seed, index, 3), r4 = Hash01(seed, index, 4);
            float angle;
            if (motion.Spread >= FullCircle)
                angle = directionDegrees + (index + (r1 - 0.5f) * 0.6f) * (FullCircle / Mathf.Max(1, motion.Count));
            else
            {
                float share = motion.Count > 1 ? index / (float)(motion.Count - 1) : 0.5f;
                angle = directionDegrees + (share - 0.5f) * motion.Spread + (r1 - 0.5f) * motion.Spread / Mathf.Max(1, motion.Count);
            }
            float speed = Mathf.Lerp(motion.SpeedMin, motion.SpeedMax, r2);
            float distance = motion.Drag > 0f ? speed * (1f - Mathf.Exp(-motion.Drag * t)) / motion.Drag : speed * t;
            Vector2 flat = Direction(angle) * distance;
            float lift = motion.Lift * (0.5f + 0.5f * r3);
            float y = Mathf.Max(0f, motion.Height + lift * t - 0.5f * motion.Gravity * t * t); // pieces land, never sink
            float tumble = motion.Spin * t * (r4 < 0.5f ? -1f : 1f);
            Quaternion rotation = Quaternion.Euler(tumble, r4 * FullCircle, tumble * 0.6f);
            float jitter = 0.75f + 0.5f * r3; // pieces differ a little in size
            return Make(new Vector3(flat.x, y, flat.y), rotation, Vector3.one * size * jitter);
        }

        /// <summary>A repeatable 0..1 from (seed, index, salt): the same piece of the same effect always draws the same.</summary>
        public static float Hash01(int seed, int index, int salt)
        {
            unchecked
            {
                uint h = (uint)seed * 0x9E3779B1u ^ (uint)index * 0x85EBCA77u ^ (uint)salt * 0xC2B2AE3Du;
                h ^= h >> 15;
                h *= 0x2C1B3C6Du;
                h ^= h >> 12;
                h *= 0x297A2D39u;
                h ^= h >> 15;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        /// <summary>Fast at first, settling at the end: 1 - (1 - u)^2.</summary>
        public static float EaseOut(float u)
        {
            u = Mathf.Clamp01(u);
            return 1f - (1f - u) * (1f - u);
        }

        private static Vector2 Direction(float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        }

        private static EffectPose Make(Vector3 offset, Quaternion rotation, Vector3 scale) =>
            new EffectPose { Visible = true, Offset = offset, Rotation = rotation, Scale = scale };
    }
}
