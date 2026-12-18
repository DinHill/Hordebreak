using System;
using System.Collections.Generic;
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
    /// Hybrid look (0.0.4): where a cue also plays a pixelfx sheet (hits, blasts, strikes, deaths, the level-up), the sheet
    /// is the flash, the ring and the light, and its voxel effect keeps only the solid bits that fly in 3D: sparks, ice
    /// chunks, embers, smoke. Casts and fizzles have no sheet and stay all voxel.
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
                Layer("Fx_Shard_White", Burst(5, 0.35f, 3f, 5f, lift: 2f, gravity: 9f, spin: 540f, startSize: 0.8f, endSize: 0.2f)));
            Effect("BossDeath",
                Layer("Fx_Shard_Fire", Burst(20, 1f, 4f, 9f, lift: 5f, gravity: 10f, spin: 720f, startSize: 2f, endSize: 0.3f)),
                Layer("Fx_Puff", Burst(10, 1.1f, 2f, 4f, lift: 1.5f, drag: 2f, spin: 60f, startSize: 2.2f)));
            Effect("BossPortal",
                Layer("Fx_Column_Violet", Column(0.6f, 6f, 0f, startSize: 2.5f, endSize: 0.5f, delay: 0.5f)),
                Layer("Fx_Shard_Violet", Burst(16, 1f, 1f, 2f, lift: 3f, gravity: -2f, spin: 360f, startSize: 1.4f)));

            // Weapon casts, hits and fizzles (0.0.4 projectile pass, after pixelfx's craft): every hit opens on one big,
            // very short star of light (Fx_Flash_*, the "white frame"), then sparks that differ in size and speed, a ring,
            // and something that lingers (embers, smoke, ice chunks that land). Casts throw one flash ahead of the player
            // (one piece, fast, heavy drag) with a few sparks in the firing direction. Fizzles let an unspent projectile
            // break up instead of vanishing.
            Effect("CastArc",
                Layer("Fx_Flash_Arc", Muzzle(1.04f)),
                Layer("Fx_Zap", Burst(3, 0.14f, 4f, 7f, spread: 70f, drag: 6f, spin: 900f, height: 0.5f, startSize: 0.9f)),
                Layer("Fx_Shard_Arc", Burst(4, 0.2f, 3f, 6f, spread: 60f, lift: 1f, gravity: 6f, height: 0.5f, startSize: 0.7f)));
            Effect("ZapHit",
                Layer("Fx_Shard_Arc", Burst(5, 0.3f, 2.5f, 6f, spread: 130f, lift: 1.5f, gravity: 8f, startSize: 0.8f)));
            Effect("FizzleArc",
                Layer("Fx_Zap", Burst(3, 0.22f, 1f, 2.5f, drag: 3f, spin: 720f, height: 0.5f, startSize: 0.8f)),
                Layer("Fx_Shard_Arc", Burst(4, 0.3f, 0.6f, 1.6f, lift: 1f, gravity: -1f, height: 0.5f, startSize: 0.6f)));

            Effect("ManaBurst",
                Layer("Fx_Shard_Gold", Burst(10, 0.45f, 4f, 7f, lift: 0.5f, drag: 2f, startSize: 1f, height: 0.5f)));
            Effect("SparkGold",
                Layer("Fx_Shard_Gold", Burst(4, 0.3f, 2.5f, 5.5f, spread: 120f, lift: 1.5f, gravity: 8f, startSize: 0.8f)));
            Effect("FizzleGold",
                Layer("Fx_Shard_Gold", Burst(5, 0.35f, 0.5f, 1.5f, lift: 1.2f, gravity: -1f, spin: 540f, height: 0.5f, startSize: 0.7f)));

            Effect("CastIce",
                Layer("Fx_Flash_Ice", Muzzle(1.04f)),
                Layer("Fx_Shard_Ice", Burst(6, 0.3f, 3f, 6f, spread: 60f, lift: 1f, gravity: 6f, spin: 720f, height: 0.5f, startSize: 0.8f)));
            Effect("SparkIce",
                Layer("Fx_IceChunk", Burst(4, 0.6f, 1.5f, 3.5f, lift: 3f, gravity: 16f, spin: 540f, height: 0.5f, startSize: 1.1f, endSize: 0.6f)),
                Layer("Fx_Shard_Ice", Burst(3, 0.35f, 2f, 5f, spread: 140f, lift: 2f, gravity: 10f, spin: 720f, startSize: 0.8f, endSize: 0.2f)));
            Effect("FizzleIce",
                Layer("Fx_IceChunk", Burst(4, 0.5f, 0.6f, 1.6f, lift: 2f, gravity: 14f, spin: 540f, height: 0.5f, startSize: 1.1f, endSize: 0.6f)),
                Layer("Fx_Shard_Ice", Burst(3, 0.3f, 0.5f, 1.2f, lift: 1f, gravity: 4f, height: 0.5f, startSize: 0.6f)));

            Effect("CastFire",
                Layer("Fx_Flash_Fire", Muzzle(1.28f)),
                Layer("Fx_Shard_Fire", Burst(6, 0.35f, 2f, 5f, spread: 70f, lift: 2f, gravity: 4f, spin: 540f, height: 0.5f, startSize: 0.9f)),
                Layer("Fx_Puff", Burst(3, 0.45f, 0.6f, 1.4f, spread: 90f, lift: 1f, drag: 2f, spin: 60f, height: 0.4f, startSize: 0.7f)));
            Effect("FireBlast",
                Layer("Fx_Shard_Fire", Burst(10, 0.55f, 2f, 6f, lift: 3f, gravity: 9f, spin: 540f, startSize: 1.2f, endSize: 0.2f)),
                Layer("Fx_Shard_Fire", Burst(5, 0.9f, 0.4f, 1.2f, lift: 1.5f, gravity: -0.8f, drag: 1.5f, spin: 360f, startSize: 0.7f, delay: 0.1f)));
            Effect("FizzleFire",
                Layer("Fx_Puff", Burst(4, 0.55f, 0.4f, 1f, lift: 1.4f, drag: 2f, spin: 60f, height: 0.5f, startSize: 0.9f)),
                Layer("Fx_Shard_Fire", Burst(5, 0.5f, 0.5f, 1.4f, lift: 1.6f, gravity: -0.6f, drag: 1.5f, height: 0.5f, startSize: 0.7f)));

            Effect("CastOrb",
                Layer("Fx_Flash_Teal", Flash(1.17f, 0.1f)),
                Layer("Fx_Ring_Teal", Ring(0.4f, 0.4f, 2.4f, startSize: 1.2f, height: 0.15f)),
                Layer("Fx_Shard_Teal", Burst(8, 0.6f, 0.8f, 1.8f, lift: 2f, gravity: -1.5f, spin: 360f, height: 0.3f, startSize: 0.8f)));
            Effect("OrbHit",
                Layer("Fx_Shard_Teal", Burst(4, 0.35f, 2f, 4.5f, spread: 150f, lift: 1.2f, gravity: 4f, startSize: 0.8f)));
            Effect("FizzleTeal",
                Layer("Fx_Flash_Teal", Flash(0.65f, 0.08f)),
                Layer("Fx_Shard_Teal", Burst(7, 0.6f, 0.5f, 1.4f, lift: 1.6f, gravity: -2f, spin: 360f, height: 0.5f, startSize: 0.8f)));

            Effect("LightningStrike",
                Layer("Fx_Shard_Arc", Burst(6, 0.4f, 2f, 4.5f, lift: 3f, gravity: 10f, startSize: 1f)),
                Layer("Fx_Shard_White", Burst(3, 0.3f, 1.5f, 3f, lift: 4f, gravity: 12f)));
            Effect("ScytheReap",
                Layer("Fx_Shard_Violet", Burst(6, 0.35f, 3f, 5f, spread: 140f, lift: 1f, drag: 3f, startSize: 0.8f, delay: 0.05f)));

            // Seeker Skulls (0.1): violet ghostfire. Its evolution, Will-o'-Wisps: pale blue-white spirit fire.
            Effect("CastSkull",
                Layer("Fx_Flash_Violet", Flash(0.85f, 0.08f)),
                Layer("Fx_Shard_Violet", Burst(6, 0.55f, 0.6f, 1.6f, lift: 1.4f, gravity: -1.5f, drag: 2f, spin: 360f, height: 0.4f, startSize: 0.7f)));
            Effect("SkullHit",
                Layer("Fx_Shard_Violet", Burst(6, 0.4f, 2.5f, 5f, spread: 200f, lift: 2f, gravity: 4f, spin: 540f, startSize: 0.9f)),
                Layer("Fx_Shard_White", Burst(3, 0.35f, 1f, 2.5f, lift: 1.5f, gravity: -1f, drag: 2f, startSize: 0.6f, delay: 0.04f)));
            Effect("FizzleViolet",
                Layer("Fx_Flash_Violet", Flash(0.65f, 0.08f)),
                Layer("Fx_Shard_Violet", Burst(7, 0.6f, 0.5f, 1.4f, lift: 1.6f, gravity: -2f, spin: 360f, height: 0.5f, startSize: 0.8f)));
            Effect("CastWisp",
                Layer("Fx_Flash_White", Flash(1.1f, 0.1f)),
                Layer("Fx_Ring_Ice", Ring(0.4f, 0.4f, 2.2f, startSize: 1.1f, height: 0.15f)),
                Layer("Fx_Shard_Ice", Burst(8, 0.6f, 0.8f, 1.8f, lift: 2f, gravity: -1.5f, spin: 360f, height: 0.3f, startSize: 0.8f)));
            Effect("WispHit",
                Layer("Fx_Shard_Ice", Burst(6, 0.4f, 2.5f, 5.5f, spread: 200f, lift: 2.5f, gravity: 4f, spin: 540f, startSize: 1f)),
                Layer("Fx_Shard_White", Burst(4, 0.45f, 1f, 2.5f, lift: 1.8f, gravity: -1.2f, drag: 2f, startSize: 0.7f, delay: 0.04f)));
            Effect("FizzleWisp",
                Layer("Fx_Flash_White", Flash(0.75f, 0.08f)),
                Layer("Fx_Shard_Ice", Burst(8, 0.65f, 0.5f, 1.5f, lift: 1.8f, gravity: -2f, spin: 360f, height: 0.5f, startSize: 0.8f)));

            // The player's own moments.
            Effect("LevelUp",
                Layer("Fx_Shard_Gold", Burst(12, 1f, 0.6f, 1.4f, lift: 3f, gravity: -1f, spin: 360f, startSize: 1.1f, height: 0.2f)));
            Effect("HurtFlash",
                Layer("Fx_Shard_Red", Burst(6, 0.3f, 3f, 5f, lift: 1.5f, gravity: 8f, startSize: 1f, height: 0.6f)));
            // Break the horde (0.0.6): a white flash, two shock rings racing out to the burst's 20-unit reach, and sparks.
            // Break the horde (0.1): a white flash, an arc pillar and a spray of ice and white shards at the hero; the
            // shockwave ring is drawn by BreakService at the front that kills, and the ice plasma blast is the cue's sheet.
            Effect("BreakBurst",
                Layer("Fx_Flash_White", Flash(3f, 0.18f)),
                Layer("Fx_Column_Arc", Column(0.45f, 0f, 6f, startSize: 2.2f, endSize: 0.4f)),
                Layer("Fx_Shard_White", Burst(40, 0.9f, 7f, 16f, lift: 4f, gravity: 8f, spin: 540f, startSize: 1.3f, endSize: 0.2f)),
                Layer("Fx_Shard_Ice", Burst(32, 1f, 5f, 12f, lift: 5f, gravity: 9f, spin: 720f, startSize: 1.1f, endSize: 0.1f, delay: 0.05f)));
            // The ash storm's ember landing (0.0.7): the EmberImpact sheet is the fire; burning cinders splash out and
            // bounce, a little ash puffs up and thins, and a scorch is left on the ground, its cracks glowing as it shrinks away.
            Effect("EmberImpact",
                Layer("Fx_Cinder", Burst(14, 0.75f, 2f, 5.5f, lift: 4.5f, gravity: 14f, spin: 720f, height: 0.3f, startSize: 1.8f, endSize: 0.5f)),
                Layer("Fx_AshPuff", Burst(4, 0.7f, 0.8f, 1.8f, lift: 1.8f, drag: 2.5f, spin: 40f, height: 0.2f, startSize: 0.8f, endSize: 0.05f, delay: 0.05f)),
                Layer("Fx_Scorch", Burst(1, 2.8f, 0f, 0f, spin: 0f, height: 0.03f, startSize: 0.85f, endSize: 0f)));
            // 0.0.10: dawn turns the horde to ash; a lantern shatters in sparks; the Vacuum's pull is a ring closing on the
            // hero; the Sexton steps out of grave smoke.
            Effect("DawnAsh",
                Layer("Fx_AshPuff", Burst(4, 1.1f, 0.4f, 1.2f, lift: 2.2f, gravity: -0.4f, drag: 1.5f, spin: 60f, height: 0.5f, startSize: 1.2f, endSize: 0.1f)),
                Layer("Fx_Cinder", Burst(5, 0.9f, 0.5f, 2f, lift: 2.5f, gravity: 1f, spin: 360f, height: 0.6f, startSize: 0.7f, endSize: 0f)));
            Effect("LanternBreak",
                Layer("Fx_Flash_Fire", Flash(1.6f, 0.15f, 0.9f)),
                Layer("Fx_Shard_Fire", Burst(9, 0.6f, 2f, 4.5f, lift: 3f, gravity: 9f, spin: 540f, height: 0.9f, startSize: 0.8f, endSize: 0.2f)),
                Layer("Fx_AshPuff", Burst(3, 0.8f, 0.4f, 1.2f, lift: 1.5f, drag: 2f, spin: 40f, height: 0.6f, startSize: 0.9f, endSize: 0.05f)));
            Effect("VacuumPull",
                Layer("Fx_Ring_Teal", Ring(0.7f, 14f, 0.6f, startSize: 0.6f, endSize: 2.2f, height: 0.2f)),
                Layer("Fx_Ring_Gold", Ring(0.8f, 10f, 0.4f, startSize: 0.4f, endSize: 1.6f, height: 0.15f, delay: 0.15f)),
                Layer("Fx_Shard_Teal", Burst(10, 0.6f, 1f, 3f, lift: 2.5f, gravity: -1f, startSize: 0.9f, height: 0.4f, delay: 0.5f)));
            Effect("SextonArrive",
                Layer("Fx_WispSmoke", Burst(8, 1.4f, 0.4f, 1.4f, lift: 1.6f, drag: 1.5f, spin: 40f, height: 0.3f, startSize: 1.6f, endSize: 0.2f)),
                Layer("Fx_Ring_Violet", Ring(0.9f, 0.5f, 4f, startSize: 1.8f, endSize: 0.3f, height: 0.1f)));
            // The ground's life (Version_0.1 map polish, TerrainFxService): a ripple opening round a wading foot, drops ringing
            // on water in the rain, ice chips spraying back from a slide, flames licking the feet of whoever stands in ash,
            // and embers with a breath of smoke rising off the ash fields.
            Effect("WadeRipple",
                Layer("Fx_Ring_Foam", Ring(0.85f, 0.12f, 0.85f, startSize: 1f, endSize: 0.2f, height: 0.03f)),
                Layer("Fx_Ring_Foam", Ring(0.7f, 0.08f, 0.5f, startSize: 1f, endSize: 0.2f, height: 0.03f, delay: 0.18f)));
            Effect("RainRing",
                Layer("Fx_Ring_Foam", Ring(0.5f, 0.04f, 0.32f, startSize: 1f, endSize: 0.1f, height: 0.03f)));
            Effect("IceSlide",
                Layer("Fx_IceChunk", Burst(3, 0.45f, 1.2f, 2.6f, spread: 70f, lift: 2f, gravity: 12f, spin: 540f, height: 0.1f, startSize: 0.6f, endSize: 0.3f)),
                Layer("Fx_Shard_Ice", Burst(3, 0.3f, 1.5f, 3f, spread: 80f, lift: 1.2f, gravity: 8f, spin: 720f, height: 0.1f, startSize: 0.5f)));
            Effect("AshBurn",
                Layer("Fx_Shard_Fire", Burst(4, 0.5f, 0.2f, 0.7f, lift: 2.2f, gravity: -1.5f, drag: 1.5f, spin: 360f, height: 0.1f, startSize: 0.8f)),
                Layer("Fx_Cinder", Burst(2, 0.7f, 0.3f, 0.9f, lift: 2.5f, gravity: 1f, spin: 360f, height: 0.2f, startSize: 0.5f)));
            Effect("AshEmber",
                Layer("Fx_Cinder", Burst(2, 1.6f, 0.1f, 0.4f, lift: 1.2f, gravity: -0.5f, drag: 0.5f, spin: 180f, height: 0.05f, startSize: 0.5f)),
                Layer("Fx_Shard_Fire", Burst(1, 1.2f, 0.05f, 0.2f, lift: 1.6f, gravity: -0.4f, spin: 240f, height: 0.05f, startSize: 0.35f)),
                Layer("Fx_AshPuff", Burst(1, 1.5f, 0f, 0.15f, lift: 0.7f, gravity: -0.2f, drag: 1f, spin: 30f, height: 0.1f, startSize: 0.3f, endSize: 0.8f)));
            Effect("CollectBurst",
                Layer("Fx_Shard_Teal", Burst(3, 0.3f, 1f, 2f, lift: 2f, gravity: -2f, startSize: 0.8f, height: 0.5f)));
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

        /// <summary>One star of light at the centre, popped big and gone in <paramref name="duration"/>: a hit's white frame.</summary>
        private static EffectMotion Flash(float size, float duration, float height = 0.45f) =>
            Burst(1, duration, 0f, 0f, spin: 0f, height: height, startSize: size, endSize: size * 0.2f);

        /// <summary>One star of light thrown half a unit ahead in the effect's direction and gone: a muzzle flash.</summary>
        private static EffectMotion Muzzle(float size) =>
            Burst(1, 0.1f, 12f, 12f, spread: 1f, drag: 20f, spin: 0f, height: 0.5f, startSize: size, endSize: size * 0.2f);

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

        private static void WriteMotion(SerializedProperty target, EffectMotion motion) => WriteFields(target, motion);
    }
}
