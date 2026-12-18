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
    /// Turns the voxel art pipeline's output (Art/Voxel/&lt;name&gt;.png slice strips + &lt;name&gt;.voxel.json, written by
    /// tools/voxelart/build.py with the sprite-stacking skill) into VoxelModel assets next to them: each strip is meshed
    /// by <see cref="VoxelMesher"/> into a sub-asset mesh, and every model shares one Hordebreak/Voxel material, so the
    /// whole forest draws in one SRP Batcher-friendly material. Safe to run again: assets update in place.
    /// <code>
    /// Dictionary&lt;string, VoxelModel&gt; models = VoxelModelLibrary.ImportAll();
    /// VoxelModel pine = models["Pine1"];
    /// </code>
    /// </summary>
    public static class VoxelModelLibrary
    {
        public const string Folder = "Assets/_Project/Art/Voxel";
        public const string ShaderName = "Hordebreak/Voxel";
        private const string MaterialPath = Folder + "/M_Env_Voxel.mat";
        private const string FlashMaterialPath = Folder + "/M_Voxel_Flash.mat";
        private const string HurtMaterialPath = Folder + "/M_Voxel_Hurt.mat";
        private const string ActorMaterialPath = Folder + "/M_Actor_Voxel.mat";
        private const string SwayMaterialPath = Folder + "/M_Env_Voxel_Sway.mat";
        private const string FlickerMaterialPath = Folder + "/M_Env_Voxel_Flicker.mat";
        private const string DriftMaterialPath = Folder + "/M_Env_Voxel_Drift.mat";
        private const string PulseMaterialPath = Folder + "/M_Env_Voxel_Pulse.mat";
        private const string TwinkleMaterialPath = Folder + "/M_Env_Voxel_Twinkle.mat";
        private const string SilhouetteMaterialPath = Folder + "/M_Actor_Silhouette.mat";
        public const string SilhouetteShaderName = "Hordebreak/ActorSilhouette";

        /// <summary>The stencil value the character materials write: the silhouette is never drawn over it.</summary>
        private const float CharacterStencil = 1f;
        // Share of a character's pixels dithered away under the HUD's top plates (0.1 polish): enough that the timer and
        // the boss bar read over a monster, not so much that a monster vanishes there.
        private const float CharacterHudFade = 0.65f;

        /// <summary>How bright glowing voxels shine (the shader's _GlowIntensity): just past white, so they bloom but keep their colour.</summary>
        private const float GlowIntensity = 1.6f;
        private const string MetaSuffix = ".voxel.json";

        [Serializable]
        private sealed class VoxelJson
        {
            public string name;
            public int slices, width, depth, pixelsPerVoxel;
            public string source;
            public string motion = "";  // "", "sway", "flicker", "drift", "pulse" or "twinkle": picks the material
            public bool shadow = true;
        }

        /// <summary>
        /// How each motion looks: the shader's motion values on its material. Grass leans a little in a slow breeze; flames
        /// lick fast at the tip; fireflies and wisps circle slowly and bob. Tune here, then rebuild.
        /// </summary>
        private static readonly (string motion, string path, string name, (string property, float value)[] values)[] Motions =
        {
            ("sway", SwayMaterialPath, "M_Env_Voxel_Sway", new[] { ("_SwayAmount", 0.12f), ("_SwaySpeed", 1.6f) }),
            ("flicker", FlickerMaterialPath, "M_Env_Voxel_Flicker",
                new[] { ("_FlickerAmount", 0.035f), ("_FlickerStretch", 0.07f), ("_FlickerSpeed", 11f) }),
            ("drift", DriftMaterialPath, "M_Env_Voxel_Drift", new[] { ("_DriftRadius", 0.45f), ("_DriftBob", 0.18f), ("_DriftSpeed", 0.9f) }),
            // Molten cracks (Ashen Abbey ash): a slow, deep swell travelling over the crust, a little out of step per pixel.
            ("pulse", PulseMaterialPath, "M_Env_Voxel_Pulse",
                new[] { ("_GlowPulse", 0.6f), ("_GlowPulseSpeed", 1.7f), ("_GlowPulseScatter", 0.2f), ("_GlowPulseTravel", 0.4f), ("_GlowPulseSharp", 1f) }),
            // Glints on water and ice: each art pixel flashes on its own, briefly, and rests on its moonlit colour.
            ("twinkle", TwinkleMaterialPath, "M_Env_Voxel_Twinkle",
                new[] { ("_GlowPulse", 1f), ("_GlowPulseSpeed", 2.4f), ("_GlowPulseScatter", 1f), ("_GlowPulseTravel", 0f), ("_GlowPulseSharp", 6f) }),
        };

        private static readonly string[] MotionProperties =
            { "_SwayAmount", "_SwaySpeed", "_FlickerAmount", "_FlickerStretch", "_FlickerSpeed", "_DriftRadius", "_DriftBob", "_DriftSpeed",
              "_GlowPulse", "_GlowPulseSpeed", "_GlowPulseScatter", "_GlowPulseTravel", "_GlowPulseSharp" };

        /// <summary>Imports or updates every model under Art/Voxel. Returns them by name; empty if the folder is missing.</summary>
        public static Dictionary<string, VoxelModel> ImportAll()
        {
            var result = new Dictionary<string, VoxelModel>();
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                Debug.LogWarning("[Hordebreak] " + Folder + " is missing, so the map has no 3D props. Run: python tools/voxelart/build.py");
                return result;
            }
            var materials = new Dictionary<string, Material> { { "", SharedMaterial() } };
            foreach (var m in Motions) materials.Add(m.motion, MotionMaterial(m.path, m.name, m.values));
            foreach (string file in Directory.GetFiles(Folder, "*" + MetaSuffix))
            {
                string jsonPath = file.Replace('\\', '/');
                string baseName = jsonPath.Substring(0, jsonPath.Length - MetaSuffix.Length);
                var data = JsonUtility.FromJson<VoxelJson>(File.ReadAllText(jsonPath));
                string pngPath = baseName + ".png";
                if (!File.Exists(pngPath))
                {
                    Debug.LogError("[Hordebreak] No slice strip for " + jsonPath);
                    continue;
                }
                if (result.ContainsKey(data.name)) throw new InvalidOperationException("[Hordebreak] Two voxel models are called " + data.name);
                if (!materials.TryGetValue(data.motion ?? "", out Material material))
                    throw new InvalidOperationException($"[Hordebreak] Voxel model {data.name} has an unknown motion '{data.motion}'.");
                result.Add(data.name, Import(baseName + ".asset", pngPath, data, material));
            }
            AssetDatabase.SaveAssets();
            return result;
        }

        /// <summary>
        /// Reads a slice strip: `slices` top-down slices of width x depth, left to right from the ground up, the model's
        /// front facing down the image. Unity's texture rows run bottom up, so texture row t is depth t from the front.
        /// </summary>
        public static VoxelGrid ReadStrip(Texture2D strip, int slices, int width, int depth)
        {
            if (strip.width != slices * width || strip.height != depth)
                throw new InvalidOperationException($"[Hordebreak] Strip is {strip.width}x{strip.height}, expected {slices * width}x{depth}. Rebuild with tools/voxelart/build.py.");
            Color32[] pixels = strip.GetPixels32();
            var grid = new VoxelGrid(width, slices, depth);
            for (int y = 0; y < slices; y++)
            {
                for (int z = 0; z < depth; z++)
                {
                    for (int x = 0; x < width; x++) grid.Set(x, y, z, pixels[z * strip.width + y * width + x]);
                }
            }
            return grid;
        }

        private static VoxelModel Import(string assetPath, string pngPath, VoxelJson data, Material material)
        {
            var strip = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!strip.LoadImage(File.ReadAllBytes(pngPath))) throw new InvalidOperationException("[Hordebreak] Could not read " + pngPath);
                VoxelGrid grid = ReadStrip(strip, data.slices, data.width, data.depth);
                float voxelSize = Mathf.Max(1, data.pixelsPerVoxel) / (float)PixelGrid.PixelsPerUnit;
                VoxelMeshData meshData = VoxelMesher.Build(grid, voxelSize);

                var model = AssetDatabase.LoadAssetAtPath<VoxelModel>(assetPath);
                if (model == null)
                {
                    model = ScriptableObject.CreateInstance<VoxelModel>();
                    AssetDatabase.CreateAsset(model, assetPath);
                }
                Mesh mesh = SubAsset(model, () => new Mesh());
                mesh.Clear();
                mesh.name = data.name + "_Voxels";
                mesh.indexFormat = meshData.Vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.SetVertices(meshData.Vertices);
                mesh.SetNormals(meshData.Normals);
                mesh.SetColors(meshData.Colors);
                mesh.SetUVs(0, meshData.Uvs); // x: glow
                mesh.SetTriangles(meshData.Triangles, 0);
                mesh.RecalculateBounds();
                mesh.UploadMeshData(false);

                float halfW = data.width * voxelSize * 0.5f, halfD = data.depth * voxelSize * 0.5f;
                SurvivorContentBuilder.Set(model,
                    ("mesh", mesh), ("material", material), ("castsShadow", data.shadow),
                    ("footprintRadius", Mathf.Sqrt(halfW * halfW + halfD * halfD)),
                    ("height", data.slices * voxelSize),
                    ("source", data.source ?? ""));
                EditorUtility.SetDirty(mesh);
                Debug.Log($"[Hordebreak] Voxel model {data.name}: {grid.SolidCount} voxels, {meshData.QuadCount} quads.");
                return model;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(strip);
            }
        }

        /// <summary>
        /// The characters' material (the hero, the monsters): the voxel shader with a warmer, brighter fill light, so
        /// they read clearly against the moonlit props, and no see-through hole (that is for trees in front of the hero).
        /// </summary>
        public static Material ActorMaterial()
        {
            Material actor = Variant(ActorMaterialPath, "M_Actor_Voxel");
            actor.SetColor("_Ambient", new Color(0.46f, 0.34f, 0.3f, 1f)); // warm: offsets the cold moon so reds stay red
            actor.SetFloat("_Wrap", 0.4f);
            actor.SetColor("_ShadowTint", new Color(0.7f, 0.72f, 0.9f, 1f));
            actor.SetFloat("_SeeThrough", 0f);
            actor.SetFloat("_StencilRef", CharacterStencil); // marks the characters: their silhouettes never cover them
            actor.SetFloat("_StencilPass", (float)StencilOp.Replace);
            actor.SetFloat("_HudFade", CharacterHudFade); // fades where it passes under the HUD's top plates
            EditorUtility.SetDirty(actor);
            return actor;
        }

        /// <summary>
        /// The see-through shape of the hero and the bosses (SH_Actor_Silhouette): pale moonlight on a pixel dither, drawn
        /// where a cliff or a tree hides them.
        /// </summary>
        public static Material SilhouetteMaterial()
        {
            Shader shader = Shader.Find(SilhouetteShaderName);
            if (shader == null) throw new InvalidOperationException("[Hordebreak] Shader not found: " + SilhouetteShaderName);
            var material = AssetDatabase.LoadAssetAtPath<Material>(SilhouetteMaterialPath);
            if (material == null)
            {
                material = new Material(shader) { name = "M_Actor_Silhouette" };
                AssetDatabase.CreateAsset(material, SilhouetteMaterialPath);
            }
            material.shader = shader;
            material.SetColor("_SilhouetteColor", new Color(0.78f, 0.88f, 1f, 0.6f));
            material.SetFloat("_CheckerShare", 0.75f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>The hit-flash material: the characters' material drawn white (_Flash = 1). A monster just hit draws with it.</summary>
        public static Material FlashMaterial()
        {
            Material actor = ActorMaterial();
            Material flash = Variant(FlashMaterialPath, "M_Voxel_Flash");
            flash.CopyPropertiesFromMaterial(actor);
            flash.SetFloat("_Flash", 1f);
            EditorUtility.SetDirty(flash);
            return flash;
        }

        /// <summary>The hit-reaction material after the flash: the characters' material flushed red. A monster still reacting draws with it.</summary>
        public static Material HurtMaterial()
        {
            Material actor = ActorMaterial();
            Material hurt = Variant(HurtMaterialPath, "M_Voxel_Hurt");
            hurt.CopyPropertiesFromMaterial(actor);
            hurt.SetFloat("_Flash", 0.6f);
            hurt.SetColor("_FlashColor", new Color(1.5f, 0.2f, 0.16f, 1f)); // above 1: the flush reads in the moonlight, under the bloom threshold
            EditorUtility.SetDirty(hurt);
            return hurt;
        }

        /// <summary>The still material with one motion's values set: what a swaying, flickering or drifting model draws with.</summary>
        private static Material MotionMaterial(string path, string name, (string property, float value)[] values)
        {
            Material material = Variant(path, name);
            material.CopyPropertiesFromMaterial(SharedMaterial());
            foreach (string property in MotionProperties) material.SetFloat(property, 0f);
            foreach ((string property, float value) in values) material.SetFloat(property, value);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>A material on the voxel shader at <paramref name="path"/>, made from the shared one if missing.</summary>
        private static Material Variant(string path, string name)
        {
            Material shared = SharedMaterial();
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shared) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shared.shader;
            material.SetFloat("_GlowIntensity", GlowIntensity);
            material.SetFloat("_Flash", 0f);
            material.enableInstancing = true;
            return material;
        }

        private static Material SharedMaterial()
        {
            Shader shader = Shader.Find(ShaderName);
            if (shader == null) throw new InvalidOperationException("[Hordebreak] Shader not found: " + ShaderName);
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(shader) { name = "M_Env_Voxel" };
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            material.shader = shader;
            material.SetFloat("_GlowIntensity", GlowIntensity);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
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
