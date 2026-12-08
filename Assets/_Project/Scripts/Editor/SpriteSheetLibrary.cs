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
    /// material as sub-assets. Safe to run again: existing assets are updated in place, so references survive.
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

            SurvivorContentBuilder.Set(sheet,
                ("texture", texture), ("material", material), ("mesh", mesh),
                ("frameWidth", data.frameWidth), ("frameHeight", data.frameHeight), ("columns", data.columns),
                ("rows", data.rows), ("frameCount", data.frameCount), ("fps", data.fps), ("loop", data.loop),
                ("pivot", new Vector2(data.pivotX, data.pivotY)),
                ("renderMode", blend ? SpriteRenderMode.Blend : SpriteRenderMode.Cutout),
                ("animateByTime", data.animate), ("source", data.source ?? ""));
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
        /// A quad lying on the XZ ground, facing up (+y), one art pixel per 1/PixelsPerUnit units, with the pivot at the
        /// origin. uvRepeat tiles the texture across it (for the ground).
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
