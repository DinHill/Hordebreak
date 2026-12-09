using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hordebreak.Core
{
    /// <summary>What a <see cref="RigMotion"/> moves on its part.</summary>
    public enum RigChannel
    {
        /// <summary>Up and down, in world units.</summary>
        Lift = 0,
        /// <summary>Tips forward and back (around x), degrees: a leg's stride, a cape's flutter.</summary>
        Pitch = 1,
        /// <summary>Turns left and right (around y), degrees: a head looking about.</summary>
        Yaw = 2,
        /// <summary>Rolls side to side (around z), degrees: a wing's flap, a sway.</summary>
        Roll = 3,
        /// <summary>Stretches tall and thin (positive) or flat and wide (negative), keeping its volume: a slime's bounce.</summary>
        Squash = 4,
        /// <summary>Grows and shrinks evenly, as a share of its size: a flame's flicker, a heart's beat.</summary>
        Pulse = 5,
        /// <summary>Spins round y at a steady speed, degrees per second (amplitude): a gem, an orb.</summary>
        Spin = 6,
    }

    /// <summary>When a <see cref="RigMotion"/> plays: blended by how much the actor is moving (0 standing, 1 running).</summary>
    public enum RigGate
    {
        Always = 0,
        Moving = 1,
        Idle = 2,
    }

    /// <summary>
    /// One wave on one channel of a rig part: value = amplitude × sin(2π (frequency × time + phase)), or its absolute
    /// value when rectified (a bob that only rises, twice per stride). Plain data, authored in tools/voxelart/build.py.
    /// </summary>
    [Serializable]
    public struct RigMotion
    {
        public RigChannel Channel;
        public float Amplitude;
        /// <summary>Cycles per second.</summary>
        public float Frequency;
        /// <summary>Where in its cycle it starts, 0..1: 0.5 swings the other leg the other way.</summary>
        public float Phase;
        public RigGate Gate;
        public bool Rectify;

        public RigMotion(RigChannel channel, float amplitude, float frequency, float phase = 0f, RigGate gate = RigGate.Always, bool rectify = false)
        {
            Channel = channel;
            Amplitude = amplitude;
            Frequency = frequency;
            Phase = phase;
            Gate = gate;
            Rectify = rectify;
        }

        /// <summary>This motion's value at <paramref name="time"/> seconds, weighted by its gate.</summary>
        public float Evaluate(float time, float moving)
        {
            float weight = Gate == RigGate.Moving ? moving : Gate == RigGate.Idle ? 1f - moving : 1f;
            if (weight <= 0f) return 0f;
            if (Channel == RigChannel.Spin) return Amplitude * time * weight;
            float wave = Mathf.Sin(2f * Mathf.PI * (Frequency * time + Phase));
            return Amplitude * (Rectify ? Mathf.Abs(wave) : wave) * weight;
        }
    }

    /// <summary>
    /// One part of a rigged voxel character, in the actor's own space (x right, y up, front facing -z): where its joint
    /// sits on its parent's joint, and where its mesh hangs from the joint. Parents come before their children.
    /// </summary>
    public readonly struct RigJoint
    {
        /// <summary>Index of the parent part, or -1 for a part on the actor's root (its feet).</summary>
        public readonly int Parent;
        /// <summary>The joint, relative to the parent's joint (or the actor's feet), world units.</summary>
        public readonly Vector3 Joint;
        /// <summary>The mesh's origin (its bottom centre), relative to the joint: an arm hangs below its shoulder.</summary>
        public readonly Vector3 MeshOffset;
        public readonly IReadOnlyList<RigMotion> Motions;

        public RigJoint(int parent, Vector3 joint, Vector3 meshOffset, IReadOnlyList<RigMotion> motions = null)
        {
            Parent = parent;
            Joint = joint;
            MeshOffset = meshOffset;
            Motions = motions;
        }
    }

    /// <summary>
    /// Poses a voxel rig: for each part, the matrix from its mesh to the actor's feet at a moment in time. Children follow
    /// their parents (a hand swings with its arm). Pure and allocation-free, so the horde can pose hundreds of rigs a frame
    /// and EditMode tests cover it. Single-thread only (callers pass their own scratch arrays).
    /// <code>
    /// RigPose.Evaluate(joints, time, moving, meshMatrices, jointScratch);
    /// Matrix4x4 actor = Matrix4x4.TRS(position, Quaternion.Euler(0f, RigPose.YawToward(facing), 0f), Vector3.one);
    /// batch.Add(actor * meshMatrices[i]);
    /// </code>
    /// </summary>
    public static class RigPose
    {
        /// <summary>
        /// Fills <paramref name="meshMatrices"/>[i] with part i's mesh-to-actor matrix. <paramref name="jointScratch"/>
        /// holds the joints' matrices on the way; both must be at least as long as <paramref name="joints"/>.
        /// </summary>
        public static void Evaluate(IReadOnlyList<RigJoint> joints, float time, float moving, Matrix4x4[] meshMatrices, Matrix4x4[] jointScratch)
        {
            if (joints == null) throw new ArgumentNullException(nameof(joints));
            if (meshMatrices == null || meshMatrices.Length < joints.Count || jointScratch == null || jointScratch.Length < joints.Count)
                throw new ArgumentException("The output arrays must hold one matrix per part.");
            moving = Mathf.Clamp01(moving);

            for (int i = 0; i < joints.Count; i++)
            {
                RigJoint part = joints[i];
                if (part.Parent >= i) throw new ArgumentException($"Rig part {i} names part {part.Parent} as its parent: parents must come first.");

                float lift = 0f, pitch = 0f, yaw = 0f, roll = 0f, squash = 0f, pulse = 0f;
                if (part.Motions != null)
                {
                    for (int m = 0; m < part.Motions.Count; m++)
                    {
                        RigMotion motion = part.Motions[m];
                        float value = motion.Evaluate(time, moving);
                        switch (motion.Channel)
                        {
                            case RigChannel.Lift: lift += value; break;
                            case RigChannel.Pitch: pitch += value; break;
                            case RigChannel.Yaw:
                            case RigChannel.Spin: yaw += value; break;
                            case RigChannel.Roll: roll += value; break;
                            case RigChannel.Squash: squash += value; break;
                            case RigChannel.Pulse: pulse += value; break;
                        }
                    }
                }

                Vector3 scale = SquashScale(squash) * Mathf.Max(0f, 1f + pulse);
                Matrix4x4 local = Matrix4x4.TRS(part.Joint + new Vector3(0f, lift, 0f), Quaternion.Euler(pitch, yaw, roll), scale);
                Matrix4x4 joint = part.Parent < 0 ? local : jointScratch[part.Parent] * local;
                jointScratch[i] = joint;
                meshMatrices[i] = joint * Matrix4x4.Translate(part.MeshOffset);
            }
        }

        /// <summary>A stretch that keeps the volume: tall and thin for positive amounts, flat and wide for negative.</summary>
        public static Vector3 SquashScale(float amount)
        {
            float y = Mathf.Max(0.05f, 1f + amount);
            float xz = 1f / Mathf.Sqrt(y);
            return new Vector3(xz, y, xz);
        }

        /// <summary>
        /// The yaw (degrees, around y) that turns a rig's front (-z) to face <paramref name="direction"/> on the ground
        /// (x right, y away from the camera). A zero direction faces the camera.
        /// </summary>
        public static float YawToward(Vector2 direction)
        {
            if (direction.sqrMagnitude < 1e-8f) return 0f;
            return Mathf.Atan2(-direction.x, -direction.y) * Mathf.Rad2Deg;
        }
    }
}
