using System;
using System.Collections.Generic;
using System.Reflection;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEditor;

namespace Hordebreak.EditorTools
{
    /// <summary>
    /// The voxel effects (0.0.4 Phase D): every hit spark, death puff, cast, pickup, level-up, hurt burst and boss entrance,
    /// made from the small glowing pieces tools/voxelart/build.py writes (Fx_Shard_*, Fx_Ring_*, Fx_Column_*, Fx_Puff,
    /// Fx_Crescent). Each recipe is a few layers; EffectMath moves the pieces. Rings are one unit across the radius and
    /// columns one unit tall, so a layer's reach is in world units. Rebuilt in place on every run of the builder.
    /// </summary>
    public static partial class SurvivorContentBuilder
    {
        private const string EffectsDir = "Vfx";

        private static Dictionary<string, VoxelEffect> effects;

        /// <summary>A built effect by name (Poof, ZapHit, ...). Build them first with <see cref="BuildEffects"/>.</summary>
        private static VoxelEffect Fx(string name)
        {
            if (effects != null && effects.TryGetValue(name, out VoxelEffect effect)) return effect;
            throw new InvalidOperationException($"[Hordebreak] No voxel effect '{name}'.");
        }

        private static void BuildEffects()
        {
            effects = new Dictionary<string, VoxelEffect>();

            // Deaths and the boss.
            Effect("Poof",
                Layer("Fx_Puff", Burst(6, 0.45f, 1.2f, 2.2f, lift: 1f, drag: 3f, spin: 90f, height: 0.3f, startSize: 1.2f)),
                Layer("Fx_Shard_White", Burst(6, 0.35f, 3f, 5f, lift: 2f, gravity: 9f, spin: 540f, endSize: 0.2f)));
            Effect("BossDeath",
                Layer("Fx_Ring_Gold", Ring(0.6f, 0.5f, 5f, startSize: 2f)),
                Layer("Fx_Column_Gold", Column(0.7f, 0f, 8f, startSize: 3f)),
                Layer("Fx_Shard_Fire", Burst(20, 1f, 4f, 9f, lift: 5f, gravity: 10f, spin: 720f, startSize: 2f, endSize: 0.3f)),
                Layer("Fx_Puff", Burst(12, 1.1f, 2f, 4f, lift: 1.5f, drag: 2f, spin: 60f, startSize: 2.5f)),
                Layer("Fx_Ring_Fire", Ring(0.6f, 0.5f, 3.5f, startSize: 1.5f, delay: 0.2f)));
            Effect("BossPortal",
                Layer("Fx_Ring_Violet", Ring(1f, 4f, 0.5f, startSize: 1f, endSize: 2.5f, count: 2, spin: 90f)),
                Layer("Fx_Column_Violet", Column(0.6f, 6f, 0f, startSize: 2.5f, endSize: 0.5f, delay: 0.5f)),
                Layer("Fx_Shard_Violet", Burst(16, 1f, 1f, 2f, lift: 3f, gravity: -2f, spin: 360f, startSize: 1.4f)));

            // Weapon casts and hits.
            Effect("ZapHit",
                Layer("Fx_Shard_Arc", Burst(6, 0.25f, 3f, 6f, spread: 120f, lift: 1f, gravity: 6f)),
                Layer("Fx_Ring_Arc", Ring(0.2f, 0.1f, 0.6f, height: 0.4f)));
            Effect("ManaBurst",
                Layer("Fx_Ring_Gold", Ring(0.35f, 0.3f, 2.6f, startSize: 1.5f, height: 0.1f)),
                Layer("Fx_Shard_Gold", Burst(10, 0.4f, 4f, 6f, lift: 0.5f, drag: 2f, startSize: 1.2f, height: 0.5f)));
            Effect("SparkGold",
                Layer("Fx_Shard_Gold", Burst(5, 0.25f, 2.5f, 5f, spread: 110f, lift: 1.5f, gravity: 8f)));
            Effect("SparkIce",
                Layer("Fx_Shard_Ice", Burst(6, 0.35f, 2f, 4.5f, spread: 120f, lift: 2f, gravity: 10f, spin: 720f, startSize: 1.2f, endSize: 0.2f)));
            Effect("FireBlast",
                Layer("Fx_Ring_Fire", Ring(0.35f, 0.2f, 1.6f, startSize: 1.5f)),
                Layer("Fx_Shard_Fire", Burst(14, 0.55f, 2f, 5f, lift: 3f, gravity: 9f, spin: 540f, startSize: 1.4f, endSize: 0.2f)),
                Layer("Fx_Puff", Burst(6, 0.6f, 0.8f, 1.6f, lift: 1.2f, drag: 2f, spin: 60f, startSize: 1.4f, delay: 0.1f)));
            Effect("OrbHit",
                Layer("Fx_Shard_Teal", Burst(5, 0.3f, 2f, 4f, spread: 140f, lift: 1f, gravity: 5f)),
                Layer("Fx_Ring_Teal", Ring(0.25f, 0.1f, 0.7f, height: 0.4f)));
            Effect("LightningStrike",
                Layer("Fx_Column_Arc", Column(0.3f, 9f, 9f, startSize: 2.2f)),
                Layer("Fx_Ring_Arc", Ring(0.35f, 0.2f, 1.3f, startSize: 1.5f)),
                Layer("Fx_Shard_Arc", Burst(8, 0.4f, 2f, 4.5f, lift: 3f, gravity: 10f, startSize: 1.2f)),
                Layer("Fx_Shard_White", Burst(4, 0.3f, 1.5f, 3f, lift: 4f, gravity: 12f)));
            Effect("ScytheReap",
                Layer("Fx_Crescent", Sweep(3, 0.28f, 140f, 1.6f, 1.9f, startSize: 1.6f, endSize: 0.8f, height: 0.45f)),
                Layer("Fx_Shard_Violet", Burst(8, 0.35f, 3f, 5f, spread: 140f, lift: 1f, drag: 3f, delay: 0.05f)));
            Effect("MissileHit",
                Layer("Fx_Shard_Fire", Burst(7, 0.35f, 2.5f, 5f, spread: 160f, lift: 2f, gravity: 9f, startSize: 1.1f)),
                Layer("Fx_Puff", Burst(3, 0.45f, 0.5f, 1f, lift: 1f, drag: 2f, spin: 60f)),
                Layer("Fx_Ring_Fire", Ring(0.2f, 0.1f, 0.7f, height: 0.3f)));

            // The player's own moments.
            Effect("LevelUp",
                Layer("Fx_Column_Gold", Column(0.9f, 0f, 5f, startSize: 1.6f)),
                Layer("Fx_Ring_Gold", Ring(0.8f, 0.2f, 2.5f, startSize: 2f, count: 2, spin: 120f)),
                Layer("Fx_Ring_Gold", Ring(0.7f, 0.2f, 2f, startSize: 1.5f, delay: 0.3f)),
                Layer("Fx_Shard_Gold", Burst(14, 1f, 0.6f, 1.4f, lift: 3f, gravity: -1f, spin: 360f, startSize: 1.3f, height: 0.2f)));
            Effect("HurtFlash",
                Layer("Fx_Shard_Red", Burst(8, 0.3f, 3f, 5f, lift: 1.5f, gravity: 8f, startSize: 1.1f, height: 0.6f)),
                Layer("Fx_Ring_Red", Ring(0.25f, 0.3f, 1.2f, startSize: 1.2f, height: 0.1f)));
            Effect("CollectBurst",
                Layer("Fx_Shard_Teal", Burst(4, 0.3f, 1f, 2f, lift: 2f, gravity: -2f, startSize: 0.9f, height: 0.5f)));
        }

        // ---------------- Recipes ----------------

        private static (string model, EffectMotion motion) Layer(string model, EffectMotion motion) => (model, motion);

        private static EffectMotion Burst(int count, float duration, float speedMin, float speedMax, float spread = EffectMath.FullCircle,
            float lift = 0f, float gravity = 0f, float drag = 0f, float spin = 360f, float height = 0.4f, float startSize = 1f,
            float endSize = 0f, float delay = 0f) => new EffectMotion
        {
            Kind = EffectMotionKind.Burst, Count = count, Delay = delay, Duration = duration, SpeedMin = speedMin, SpeedMax = speedMax,
            Lift = lift, Gravity = gravity, Drag = drag, Spread = spread, Spin = spin, Height = height, StartSize = startSize,
            EndSize = endSize
        };

        private static EffectMotion Ring(float duration, float startReach, float endReach, float startSize = 1f, float endSize = 0f,
            float height = 0.05f, int count = 1, float spin = 0f, float delay = 0f) => new EffectMotion
        {
            Kind = EffectMotionKind.Ring, Count = count, Delay = delay, Duration = duration, StartReach = startReach, EndReach = endReach,
            StartSize = startSize, EndSize = endSize, Height = height, Spin = spin
        };

        private static EffectMotion Column(float duration, float startReach, float endReach, float startSize = 1f, float endSize = 0f,
            float delay = 0f) => new EffectMotion
        {
            Kind = EffectMotionKind.Column, Count = 1, Delay = delay, Duration = duration, StartReach = startReach, EndReach = endReach,
            StartSize = startSize, EndSize = endSize
        };

        private static EffectMotion Sweep(int count, float duration, float spread, float startReach, float endReach,
            float startSize = 1f, float endSize = 1f, float height = 0.4f) => new EffectMotion
        {
            Kind = EffectMotionKind.Sweep, Count = count, Duration = duration, Spread = spread, StartReach = startReach,
            EndReach = endReach, StartSize = startSize, EndSize = endSize, Height = height
        };

        // ---------------- Writing the assets ----------------

        /// <summary>Makes or rewrites ScriptableObjects/Vfx/&lt;name&gt;.asset with these layers.</summary>
        private static void Effect(string name, params (string model, EffectMotion motion)[] layers)
        {
            VoxelEffect effect = Asset<VoxelEffect>(EffectsDir + "/" + name, _ => { });
            var so = new SerializedObject(effect);
            SerializedProperty list = so.FindProperty("layers");
            list.arraySize = layers.Length;
            for (int i = 0; i < layers.Length; i++)
            {
                SerializedProperty element = list.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("model").objectReferenceValue = Model(layers[i].model);
                WriteMotion(element.FindPropertyRelative("motion"), layers[i].motion);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(effect);
            effects[name] = effect;
        }

        /// <summary>Copies every public field of the motion into its serialized struct, so a new field can't be missed.</summary>
        private static void WriteMotion(SerializedProperty target, EffectMotion motion)
        {
            foreach (FieldInfo field in typeof(EffectMotion).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                SerializedProperty p = target.FindPropertyRelative(field.Name);
                if (p == null) throw new InvalidOperationException("[Hordebreak] EffectMotion has no serialized field " + field.Name);
                object value = field.GetValue(motion);
                switch (value)
                {
                    case float f: p.floatValue = f; break;
                    case int n: p.intValue = n; break;
                    case Enum e: p.enumValueIndex = Convert.ToInt32(e); break;
                    default: throw new InvalidOperationException("[Hordebreak] Unsupported EffectMotion field " + field.Name);
                }
            }
        }
    }
}
