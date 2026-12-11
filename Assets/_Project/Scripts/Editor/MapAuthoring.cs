using System;
using System.Text;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hordebreak.EditorTools
{
    /// <summary>
    /// Places hand-made landmarks in the open Game.unity, under Environment/Landmarks: each is a voxel model or a sprite
    /// sheet on a GameObject, at a ground point snapped to the art pixel grid and at the right height. Built to be called
    /// from the Unity CLI (or any editor script) while the Editor is open. Scattered decor keeps clear of every
    /// landmark. Save with <see cref="Save"/>.
    /// <code>
    /// MapAuthoring.Place("Mausoleum", 0f, 6f);
    /// MapAuthoring.Place("Torch", -2.5f, 3.5f);
    /// MapAuthoring.Place("LightPool", -2.5f, 3.5f, layer: MapAuthoring.Layer.Light);
    /// MapAuthoring.Save();
    /// </code>
    /// </summary>
    public static class MapAuthoring
    {
        private const string EnvironmentName = "Environment";
        private const string LandmarksName = "Landmarks";

        /// <summary>Where a landmark draws.</summary>
        public enum Layer
        {
            /// <summary>Standing on the ground; the depth buffer sorts it with the player and enemies.</summary>
            Upright,
            /// <summary>Lying on the ground under everything.</summary>
            Decal,
            /// <summary>A light pool: on the ground, over decals, under shadows.</summary>
            Light
        }

        /// <summary>
        /// Adds one landmark. Returns it. <paramref name="name"/> defaults to the sheet name. A name with a voxel model
        /// (Art/Voxel, e.g. "Mausoleum", "Pillar") places the lit 3D model; otherwise the sprite sheet, standing up facing
        /// the camera or lying flat as its material says.
        /// </summary>
        public static GameObject Place(string sheetName, float x, float z, bool flip = false, Layer layer = Layer.Upright, string name = null)
        {
            VoxelModel model = FindModel(sheetName);
            SpriteSheet sheet = model == null ? FindSheet(sheetName) : null;
            Transform root = LandmarksRoot();
            var go = new GameObject(string.IsNullOrEmpty(name) ? sheetName : name);
            Undo.RegisterCreatedObjectUndo(go, "Place landmark");
            go.transform.SetParent(root, false);

            Vector2 at = PixelGrid.Snap(new Vector2(x, z));
            float height = layer switch
            {
                Layer.Decal => PixelGrid.DecalLayer,
                Layer.Light => PixelGrid.LightLayer,
                _ => PixelGrid.ActorLayer
            };
            go.isStatic = true;
            if (model != null)
            {
                // Models turn instead of mirroring: a negative scale would turn them inside out.
                go.transform.SetPositionAndRotation(new Vector3(at.x, 0f, at.y), Quaternion.Euler(0f, flip ? 180f : 0f, 0f));
                SurvivorContentBuilder.MeshVisual(go, model.Mesh, model.Material, receiveShadows: true, castShadows: true);
            }
            else
            {
                go.transform.SetPositionAndRotation(new Vector3(at.x, height, at.y), Quaternion.identity);
                go.transform.localScale = new Vector3(flip ? -1f : 1f, 1f, 1f);
                SurvivorContentBuilder.MeshVisual(go, sheet.Mesh, sheet.Material);
            }
            EditorSceneManager.MarkSceneDirty(go.scene);
            return go;
        }

        /// <summary>Removes every landmark. Returns how many there were.</summary>
        public static int Clear()
        {
            Transform root = LandmarksRoot();
            int n = root.childCount;
            for (int i = n - 1; i >= 0; i--) Undo.DestroyObjectImmediate(root.GetChild(i).gameObject);
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            return n;
        }

        /// <summary>One line per landmark: name, sheet, ground x and z.</summary>
        public static string List()
        {
            var text = new StringBuilder();
            foreach (Transform t in LandmarksRoot())
            {
                var filter = t.GetComponent<MeshFilter>();
                text.Append(t.name).Append(" (").Append(filter != null && filter.sharedMesh != null ? filter.sharedMesh.name : "?")
                    .Append(") at ").Append(t.position.x.ToString("0.##")).Append(", ").Append(t.position.z.ToString("0.##")).Append('\n');
            }
            return text.ToString();
        }

        /// <summary>The names of every sprite sheet that can be placed.</summary>
        public static string Sheets()
        {
            var text = new StringBuilder();
            foreach (string guid in AssetDatabase.FindAssets("t:SpriteSheet"))
                text.Append(System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid))).Append(' ');
            return text.ToString();
        }

        /// <summary>Saves the open scene.</summary>
        public static bool Save() => EditorSceneManager.SaveScene(SceneManager.GetActiveScene());

        private static Transform LandmarksRoot()
        {
            Scene scene = SceneManager.GetActiveScene();
            GameObject environment = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == EnvironmentName) environment = root;
            }
            if (environment == null) throw new InvalidOperationException("[Hordebreak] No Environment in the open scene. Open Game.unity and run Build Survivor Content.");
            Transform landmarks = environment.transform.Find(LandmarksName);
            if (landmarks == null)
            {
                landmarks = new GameObject(LandmarksName).transform;
                landmarks.SetParent(environment.transform, false);
            }
            return landmarks;
        }

        private static VoxelModel FindModel(string modelName)
        {
            var model = AssetDatabase.LoadAssetAtPath<VoxelModel>(VoxelModelLibrary.Folder + "/" + modelName + ".asset");
            return model != null && model.Mesh != null && model.Material != null ? model : null;
        }

        private static SpriteSheet FindSheet(string sheetName)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:SpriteSheet " + sheetName))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(path) != sheetName) continue;
                var sheet = AssetDatabase.LoadAssetAtPath<SpriteSheet>(path);
                if (sheet != null && sheet.Mesh != null && sheet.Material != null) return sheet;
            }
            throw new ArgumentException($"[Hordebreak] No built sprite sheet '{sheetName}'. Try: {Sheets()}");
        }
    }
}
