using System;
using System.Collections.Generic;
using System.IO;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hordebreak.EditorTools
{
    /// <summary>
    /// Turns the pixel art pipeline's output (Art/Pixel/**/&lt;name&gt;.png + &lt;name&gt;.sheet.json, written by
    /// tools/pixelart/build.mjs) into SpriteSheet assets next to them, each holding its quad mesh and PixelSprite
    /// material as sub-assets. It decides here which sheets stand up facing the camera and which lie flat. Safe to run again: existing assets are updated in place, so references survive.
    /// <code>
    /// Dictionary&lt;string, SpriteSheet&gt; sheets = SpriteSheetLibrary.ImportAll();
    /// SpriteSheet slime = sheets["Slime"];
    /// </code>
    /// </summary>
    public static class SpriteSheetLibrary
    {
        public const string ShaderName = "Hordebreak/PixelSprite";
        private const string SheetSuffix = ".sheet.json";
        private const int CutoutQueue = (int)RenderQueue.AlphaTest;
        private const int BlendQueue = (int)RenderQueue.Transparent;
        private const float Cutoff = 0.5f;

        /// <summary>Sheets that lie flat on the ground; every other sheet stands up facing the camera.</summary>
        private static readonly HashSet<string> FlatSheets = new HashSet<string>
        {
            "GroundTile", "Clearing", "LightPool", "Shadow",
            "HolyAura", "ManaBurst", // rings of light on the ground
            "EliteAura", "Telegraph", "TelegraphLine", "SlamImpact", // drawn top-down: an elite's ring, attack warnings, a slam's shockwave
            "EmberMark", "EmberImpact", // the ash storm's ember: its mark on the ground and its splash of fire
            "BreakWave", // Break the horde's shockwave ring (0.1)
            "KeeperRing", // a keeper's trial ring (0.0.8)
            "HeroRing", // the ring under the hero (0.1 readability)
            "GemGlow", "DropGlow", "ChestGlow", // the light pools under collectibles (0.1 readability)
            "GateSwirl", "GateVeil", // the lobby gates (0.1): the doorstep's ring, and the veil turned upright in its arch
            "StrikeGround", "BlastGround", "VoidGround", "LevelUpGround", "CloudGround", "PortalGround", // the floors of standing effects (GroundSheets)
            "ScytheReap" // the scythe's sweep is level with the ground, turned to the swing
        };

        /// <summary>
        /// Standing effects and the flat sheet that draws their floor (tools/pixelart/lib/ground.mjs): pixelfx draws the
        /// floor side-on, a squashed band that would stand up facing the camera, so build.mjs cuts it off the standing sheet.
        /// </summary>
        private static readonly Dictionary<string, string> GroundSheets = new Dictionary<string, string>
        {
            { "LightningStrike", "StrikeGround" }, { "FireBlast", "BlastGround" },
            { "BossDeath", "VoidGround" }, { "LevelUp", "LevelUpGround" },
            { "BossPortal", "PortalGround" },
            { "PoisonCloud", "CloudGround" } // a zone's loop: ZoneService lays it under the standing cloud (0.1)
        };

        /// <summary>
        /// Flat sheets whose art already draws the ground in perspective (the rune circle is an ellipse): turned to the
        /// screen and stretched along the view when drawn, so they look as drawn instead of squashed twice.
        /// </summary>
        private static readonly HashSet<string> PerspectiveSheets = new HashSet<string> { "HolyAura" };

        /// <summary>Smoke and shadowy effects: pale greys and dark purples that should never bloom.</summary>
        private static readonly HashSet<string> NoGlowSheets = new HashSet<string> { "Poof", "PoisonCloud", "CloudGround", "BossDeath" };

        /// <summary>
        /// Sheets tinted to sit in the moonlit night: pixelfx's death poof is near-white smoke, which glares in a crowd of
        /// kills, so it is cooled to the night's grey-blue and made a little see-through.
        /// </summary>
        private static readonly Dictionary<string, Color> SheetTints = new Dictionary<string, Color>
        {
            { "Poof", new Color(0.72f, 0.76f, 0.9f, 0.8f) }
        };

        /// <summary>The ground and the low cover on it: darkened where the voxel props' moon shadows fall.</summary>
        private static readonly HashSet<string> ShadowReceivers = new HashSet<string>
        {
            "GroundTile", "Clearing"
        };

        /// <summary>A stage's own ground tile (GroundTile_Frost): looks up as the graveyard's.</summary>
        private static string BaseLook(string sheetName) => sheetName.StartsWith("GroundTile_") ? "GroundTile" : sheetName;

        /// <summary>World units an upright body or prop is pulled toward the camera: just enough to clear the ground.</summary>
        private const float BodyDepthPull = 0.35f;
        /// <summary>Effects and projectiles are centred above the ground and soft: pulled further so the ground never cuts them.</summary>
        private const float EffectDepthPull = 1.5f;
        /// <summary>
        /// How far an effect's near-white core rises above white (the shader's _Glow), so bloom haloes it like the glowing
        /// voxels. Bodies, props and the ground get none.
        /// </summary>
        private const float EffectGlow = 0.7f;

        [Serializable]
        private sealed class SheetJson
        {
            public string name;
            public string source;
            public int frameWidth, frameHeight, columns, rows, frameCount;
            public float fps;
            public bool loop;
            public float pivotX, pivotY;
            public string render;
            public bool animate;
        }

        /// <summary>Imports or updates every sheet under Art/Pixel. Returns them by name.</summary>
        public static Dictionary<string, SpriteSheet> ImportAll()
        {
            AssetDatabase.Refresh();
            var result = new Dictionary<string, SpriteSheet>();
            string root = PixelArtTextureImporter.PixelFolder.TrimEnd('/');
            if (!AssetDatabase.IsValidFolder(root))
                throw new InvalidOperationException("[Hordebreak] " + root + " is missing. Run: node tools/pixelart/build.mjs");

            Shader shader = Shader.Find(ShaderName);
            if (shader == null) throw new InvalidOperationException("[Hordebreak] Shader not found: " + ShaderName);

            foreach (string file in Directory.GetFiles(root, "*" + SheetSuffix, SearchOption.AllDirectories))
            {
                string jsonPath = file.Replace('\\', '/');
                string baseName = jsonPath.Substring(0, jsonPath.Length - SheetSuffix.Length);
                var data = JsonUtility.FromJson<SheetJson>(File.ReadAllText(jsonPath));
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(baseName + ".png");
                if (texture == null)
                {
                    Debug.LogError("[Hordebreak] No texture for " + jsonPath);
                    continue;
                }
                if (result.ContainsKey(data.name)) throw new InvalidOperationException("[Hordebreak] Two sheets are called " + data.name);
                result.Add(data.name, Import(baseName + ".asset", data, texture, shader));
            }
            foreach (KeyValuePair<string, SpriteSheet> pair in result)
            {
                SpriteSheet ground = null;
                if (GroundSheets.TryGetValue(pair.Key, out string groundName) && !result.TryGetValue(groundName, out ground))
                    Debug.LogError("[Hordebreak] " + pair.Key + " has no ground sheet " + groundName + ". Run: node tools/pixelart/build.mjs Vfx Zones");
                SurvivorContentBuilder.Set(pair.Value, ("groundSheet", ground));
            }
            AssetDatabase.SaveAssets();
            return result;
        }

        private static SpriteSheet Import(string assetPath, SheetJson data, Texture2D texture, Shader shader)
        {
            var sheet = AssetDatabase.LoadAssetAtPath<SpriteSheet>(assetPath);
            if (sheet == null)
            {
                sheet = ScriptableObject.CreateInstance<SpriteSheet>();
                AssetDatabase.CreateAsset(sheet, assetPath);
            }

            Mesh mesh = SubAsset<Mesh>(sheet, () => new Mesh());
            mesh.name = data.name + "_Quad";
            FillQuad(mesh, data.frameWidth, data.frameHeight, new Vector2(data.pivotX, data.pivotY));

            bool blend = data.render == "blend";
            Material material = SubAsset<Material>(sheet, () => new Material(shader));
            material.shader = shader;
            material.name = data.name + "_Mat";
            ConfigureMaterial(material, texture, data.columns, data.rows, data.frameCount, data.fps, data.animate, blend);
            bool effect = blend || assetPath.Contains("/Vfx/") || assetPath.Contains("/Weapons/") || assetPath.Contains("/Zones/");
            ConfigureFacing(material, !FlatSheets.Contains(BaseLook(data.name)), ShadowReceivers.Contains(BaseLook(data.name)),
                effect ? EffectDepthPull : BodyDepthPull);
            material.SetFloat("_Glow", effect && blend && !NoGlowSheets.Contains(data.name) ? EffectGlow : 0f);
            material.SetColor("_Tint", SheetTints.TryGetValue(data.name, out Color tint) ? tint : Color.white);

            SurvivorContentBuilder.Set(sheet,
                ("texture", texture), ("material", material), ("mesh", mesh),
                ("frameWidth", data.frameWidth), ("frameHeight", data.frameHeight), ("columns", data.columns),
                ("rows", data.rows), ("frameCount", data.frameCount), ("fps", data.fps), ("loop", data.loop),
                ("pivot", new Vector2(data.pivotX, data.pivotY)),
                ("renderMode", blend ? SpriteRenderMode.Blend : SpriteRenderMode.Cutout),
                ("animateByTime", data.animate), ("drawnInPerspective", PerspectiveSheets.Contains(data.name)),
                ("source", data.source ?? ""));
            EditorUtility.SetDirty(mesh);
            EditorUtility.SetDirty(material);
            EditorUtility.SetDirty(sheet);
            return sheet;
        }

        /// <summary>Sets a PixelSprite material up for a sheet: cutout (hard, depth-sorted) or blend (soft, on top).</summary>
        public static void ConfigureMaterial(Material material, Texture texture, int columns, int rows, int frames, float fps, bool animate, bool blend)
        {
            material.SetTexture("_MainTex", texture);
            material.SetVector("_Sheet", new Vector4(columns, rows, frames, fps));
            material.SetFloat("_AnimateByTime", animate ? 1f : 0f);
            material.SetFloat("_Cutoff", Cutoff);
            material.SetColor("_Tint", Color.white);
            material.SetFloat("_AlphaClip", blend ? 0f : 1f);
            material.SetFloat("_SrcBlend", (float)(blend ? BlendMode.SrcAlpha : BlendMode.One));
            material.SetFloat("_DstBlend", (float)(blend ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            material.SetFloat("_ZWrite", blend ? 0f : 1f);
            if (blend) material.DisableKeyword("_ALPHATEST_ON");
            else material.EnableKeyword("_ALPHATEST_ON");
            material.SetOverrideTag("RenderType", blend ? "Transparent" : "TransparentCutout");
            material.renderQueue = blend ? BlendQueue : CutoutQueue;
            material.enableInstancing = true;
        }

        /// <summary>
        /// Sets how a PixelSprite material faces: standing up toward the camera (pulled <paramref name="depthPull"/> units
        /// toward it so the ground never cuts it) or flat on the ground, and whether it darkens in the moon's shadows.
        /// </summary>
        public static void ConfigureFacing(Material material, bool upright, bool receiveShadows, float depthPull)
        {
            material.SetFloat("_Billboard", upright ? 1f : 0f);
            material.SetFloat("_DepthPull", upright ? depthPull : 0f);
            material.SetFloat("_ReceiveShadows", receiveShadows ? 1f : 0f);
            if (receiveShadows) material.EnableKeyword("_RECEIVE_SHADOWS");
            else material.DisableKeyword("_RECEIVE_SHADOWS");
        }

        /// <summary>
        /// A quad lying on the XZ ground, facing up (+y), one art pixel per 1/PixelsPerUnit units, with the pivot at the
        /// origin: the sprite's right is +x and its up is +z. An upright material stands it up in the shader. uvRepeat
        /// tiles the texture across it (for the ground).
        /// </summary>
        public static void FillQuad(Mesh mesh, float widthPixels, float heightPixels, Vector2 pivotPixels, Vector2? uvRepeat = null)
        {
            float ppu = PixelGrid.PixelsPerUnit;
            float x0 = -pivotPixels.x / ppu, x1 = (widthPixels - pivotPixels.x) / ppu;
            float z0 = -pivotPixels.y / ppu, z1 = (heightPixels - pivotPixels.y) / ppu;
            Vector2 uv = uvRepeat ?? Vector2.one;
            mesh.Clear();
            mesh.vertices = new[] { new Vector3(x0, 0f, z0), new Vector3(x0, 0f, z1), new Vector3(x1, 0f, z1), new Vector3(x1, 0f, z0) };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, uv.y), new Vector2(uv.x, uv.y), new Vector2(uv.x, 0f) };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            // An upright sprite stands where the flat quad lies: grow the bounds upward too, so a landmark's renderer is
            // not culled while its top is still on screen.
            Bounds bounds = mesh.bounds;
            bounds.Encapsulate(new Vector3(x0, Mathf.Max(0f, z1), z0));
            bounds.Encapsulate(new Vector3(x1, Mathf.Min(0f, z0), z1));
            mesh.bounds = bounds;
        }

        private static T SubAsset<T>(ScriptableObject owner, Func<T> create) where T : UnityEngine.Object
        {
            string path = AssetDatabase.GetAssetPath(owner);
            foreach (UnityEngine.Object o in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (o is T found) return found;
            }
            T made = create();
            AssetDatabase.AddObjectToAsset(made, owner);
            return made;
        }
    }
}
