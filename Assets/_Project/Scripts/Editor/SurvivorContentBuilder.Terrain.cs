using System;
using System.Collections.Generic;
using System.Reflection;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEditor;

namespace Hordebreak.EditorTools
{
    /// <summary>
    /// 0.0.4 step 2: each new stage's hazard (its recipe's hazard line, GDD "Stages"). A TerrainConfig per stage says
    /// which patches its ground is laid with and how each is drawn; TerrainService lays them out at run time and the
    /// player and the horde feel them. The tuning (counts, sizes, damage, slow, grip) is written only when the asset is
    /// made or the build is asked to reset tuning, so it can be balanced in the Inspector; the tiles are wired every build.
    /// </summary>
    public static partial class SurvivorContentBuilder
    {
        /// <summary>Drowned Chapel: shallow pools, everyone 30% slower in them.</summary>
        private static TerrainRule[] DrownedTerrain() => new[]
        {
            Blob(TerrainKind.Water, count: 160, radiusMin: 2.5f, radiusMax: 6f, spacing: 9f),
        };

        /// <summary>Ossuary Hills: winding cliff ridges with passes between them.</summary>
        private static TerrainRule[] OssuaryTerrain() => new[]
        {
            new TerrainRule
            {
                Kind = TerrainKind.Cliff, Shape = TerrainShape.Ridge, Count = 150, RadiusMin = 1f, RadiusMax = 1.8f,
                LengthMin = 8f, LengthMax = 20f, Spacing = 12f,
            },
        };

        /// <summary>Ashen Abbey: smouldering ash fields that burn whoever stands in them.</summary>
        private static TerrainRule[] AshenTerrain() => new[]
        {
            Blob(TerrainKind.Ash, count: 130, radiusMin: 2f, radiusMax: 5f, spacing: 10f),
        };

        /// <summary>Frostfell Barrows: wide ice sheets that everyone slides on.</summary>
        private static TerrainRule[] FrostTerrain() => new[]
        {
            Blob(TerrainKind.Ice, count: 120, radiusMin: 3f, radiusMax: 7f, spacing: 12f),
        };

        private static TerrainRule Blob(TerrainKind kind, int count, float radiusMin, float radiusMax, float spacing) => new TerrainRule
        {
            Kind = kind, Shape = TerrainShape.Blob, Count = count, RadiusMin = radiusMin, RadiusMax = radiusMax, Spacing = spacing,
        };

        /// <summary>The voxel tiles for each kind (tools/voxelart: Terrain_Water1..3 and so on).</summary>
        private static readonly (TerrainKind kind, string tile)[] TerrainTiles =
        {
            (TerrainKind.Water, "Terrain_Water"), (TerrainKind.Cliff, "Terrain_Cliff"),
            (TerrainKind.Ash, "Terrain_Ash"), (TerrainKind.Ice, "Terrain_Ice"),
        };

        private const int TileVariants = 3;

        /// <summary>The edge rims for each flat kind (tools/voxelart: Terrain_WaterRim1..2 and so on); cliffs have none.</summary>
        private static readonly (TerrainKind kind, string rim)[] TerrainRims =
        {
            (TerrainKind.Water, "Terrain_WaterRim"), (TerrainKind.Ash, "Terrain_AshRim"), (TerrainKind.Ice, "Terrain_IceRim"),
        };

        private const int RimVariants = 2;

        /// <summary>The stage's TerrainConfig at Stages/&lt;id&gt;/TerrainConfig, or null for a stage of plain ground.</summary>
        private static TerrainConfig BuildTerrain(string dir, Func<TerrainRule[]> recipe)
        {
            if (recipe == null) return null;
            TerrainConfig terrain = Asset<TerrainConfig>(dir + "/TerrainConfig", a => WriteRules(a, recipe()));

            var so = new SerializedObject(terrain);
            SerializedProperty looks = so.FindProperty("looks");
            looks.arraySize = TerrainTiles.Length;
            for (int i = 0; i < TerrainTiles.Length; i++)
            {
                SerializedProperty look = looks.GetArrayElementAtIndex(i);
                look.FindPropertyRelative("kind").enumValueIndex = (int)TerrainTiles[i].kind;
                SerializedProperty tiles = look.FindPropertyRelative("tiles");
                tiles.arraySize = TileVariants;
                for (int v = 0; v < TileVariants; v++)
                    tiles.GetArrayElementAtIndex(v).objectReferenceValue = Model(TerrainTiles[i].tile + (v + 1));
                string rimName = null;
                foreach ((TerrainKind kind, string rim) r in TerrainRims)
                    if (r.kind == TerrainTiles[i].kind) rimName = r.rim;
                SerializedProperty rims = look.FindPropertyRelative("rims");
                rims.arraySize = rimName != null ? RimVariants : 0;
                for (int v = 0; rimName != null && v < RimVariants; v++)
                    rims.GetArrayElementAtIndex(v).objectReferenceValue = Model(rimName + (v + 1));
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            // The ground's life (TerrainFxService): wired every build, like the tiles. The wade, slide and burn have no
            // throttle of their own (0.1 fix): one shared throttle let the horde crowd out the hero's ripples. The hero
            // keeps its step, the horde its HordeFxGate.
            SetCue(terrain, "wadeVfx", new VfxCue(Fx("WadeRipple"), 1f));
            SetCue(terrain, "rainRingVfx", new VfxCue(Fx("RainRing"), 1f, minInterval: 0.02f));
            SetCue(terrain, "iceSlideVfx", new VfxCue(Fx("IceSlide"), 1f, alignToDirection: true));
            SetCue(terrain, "ashBurnVfx", new VfxCue(Fx("AshBurn"), 1f));
            SetCue(terrain, "ashEmberVfx", new VfxCue(Fx("AshEmber"), 1f));
            EditorUtility.SetDirty(terrain);
            return terrain;
        }

        private static void WriteRules(TerrainConfig terrain, IReadOnlyList<TerrainRule> rules)
        {
            var so = new SerializedObject(terrain);
            SerializedProperty list = so.FindProperty("rules");
            list.arraySize = rules.Count;
            for (int i = 0; i < rules.Count; i++) WriteFields(list.GetArrayElementAtIndex(i), rules[i]);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Copies every public field of a struct into its serialized form, so a new field can't be missed.</summary>
        private static void WriteFields<T>(SerializedProperty target, T value) where T : struct
        {
            foreach (FieldInfo field in typeof(T).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                SerializedProperty p = target.FindPropertyRelative(field.Name);
                if (p == null) throw new InvalidOperationException($"[Hordebreak] {typeof(T).Name} has no serialized field {field.Name}");
                switch (field.GetValue(value))
                {
                    case float f: p.floatValue = f; break;
                    case int n: p.intValue = n; break;
                    case bool b: p.boolValue = b; break;
                    case Enum e: p.enumValueIndex = Convert.ToInt32(e); break;
                    default: throw new InvalidOperationException($"[Hordebreak] Unsupported {typeof(T).Name} field {field.Name}");
                }
            }
        }
    }
}
