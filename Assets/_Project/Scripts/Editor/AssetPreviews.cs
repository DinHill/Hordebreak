using System.Collections.Generic;
using Hordebreak.Core;
using Hordebreak.Data;
using UnityEditor;
using UnityEngine;

namespace Hordebreak.EditorTools
{
    /// <summary>
    /// Pictures for the game's own assets, in the Inspector's preview pane and as Project tab thumbnails: enemies and
    /// bosses, heroes, voxel rigs and models are drawn in 3D from the stage camera's angle (drag to turn them);
    /// weapons, upgrades and meta upgrades show their icon; sprite sheets their first frame. Editor only: nothing here
    /// ships. A voxel asset with nothing to draw falls back to Unity's plain inspector.
    /// <code>
    /// Texture2D thumb = AssetPreviews.Render(enemy, 128, 128); // what the Project tab shows
    /// </code>
    /// </summary>
    public static class AssetPreviews
    {
        /// <summary>The stage camera looks down this far (CameraConfig's pitch), so previews match the game.</summary>
        private const float Pitch = 30f;
        /// <summary>A three-quarter turn, so a model shows its face and a side.</summary>
        private const float StartYaw = 150f;
        /// <summary>A hero card's turn: the face to the camera, a little of the right side.</summary>
        private const float PortraitYaw = -25f;
        private const float Margin = 1.08f;
        private static readonly int FocusId = Shader.PropertyToID("_HordebreakFocus");
        private static readonly Color Background = new Color(0.12f, 0.13f, 0.16f, 1f);

        private static PreviewRenderUtility utility;
        private static readonly List<(Mesh mesh, Matrix4x4 matrix, Material material)> parts =
            new List<(Mesh mesh, Matrix4x4 matrix, Material material)>();

        /// <summary>True when <paramref name="asset"/> has something to draw.</summary>
        public static bool CanDraw(Object asset)
        {
            if (Icon(asset) != null || Sheet(asset) != null) return true;
            Collect(asset);
            return parts.Count > 0;
        }

        /// <summary>Draws <paramref name="asset"/> into <paramref name="rect"/> of the GUI, turned <paramref name="yaw"/> degrees.</summary>
        public static void Draw(Object asset, Rect rect, float yaw)
        {
            if (Event.current.type != EventType.Repaint || rect.width < 2f || rect.height < 2f) return;
            Texture2D icon = Icon(asset);
            if (icon != null)
            {
                GUI.DrawTexture(Fit(rect, icon.width, icon.height), icon, ScaleMode.ScaleToFit);
                return;
            }
            SpriteSheet sheet = Sheet(asset);
            if (sheet != null)
            {
                GUI.DrawTextureWithTexCoords(Fit(rect, sheet.FrameWidth, sheet.FrameHeight), sheet.Texture, FirstFrame(sheet));
                return;
            }
            Collect(asset);
            if (parts.Count == 0) return;
            PreviewRenderUtility u = Utility();
            u.BeginPreview(rect, GUIStyle.none);
            RenderParts(u, yaw, rect.width / rect.height);
            GUI.DrawTexture(rect, u.EndPreview(), ScaleMode.StretchToFill, false);
        }

        /// <summary>A <paramref name="width"/> by <paramref name="height"/> picture of <paramref name="asset"/>; null if there is nothing to draw.</summary>
        public static Texture2D Render(Object asset, int width, int height)
        {
            Texture2D icon = Icon(asset);
            if (icon != null) return Copy(icon, new Rect(0f, 0f, 1f, 1f), icon.width, icon.height, width, height);
            SpriteSheet sheet = Sheet(asset);
            if (sheet != null) return Copy(sheet.Texture, FirstFrame(sheet), sheet.FrameWidth, sheet.FrameHeight, width, height);
            Collect(asset);
            if (parts.Count == 0) return null;
            PreviewRenderUtility u = Utility();
            u.BeginStaticPreview(new Rect(0f, 0f, width, height));
            RenderParts(u, StartYaw, width / (float)height);
            return u.EndStaticPreview();
        }

        /// <summary>
        /// A hero card's picture: <paramref name="rig"/> at rest from the stage camera's angle on a clear background, at
        /// a fixed scale (<paramref name="viewHeight"/> world units fill the picture's height, see <see cref="ViewHeight"/>)
        /// so heroes keep their sizes side by side, feet at the bottom. Null if there is nothing to draw.
        /// </summary>
        public static Texture2D Portrait(VoxelRig rig, int width, int height, float viewHeight)
        {
            parts.Clear();
            AddRig(rig);
            if (parts.Count == 0) return null;
            PreviewRenderUtility u = Utility();
            Color background = u.camera.backgroundColor;
            RenderTexture target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            u.BeginStaticPreview(new Rect(0f, 0f, width, height));
            u.camera.backgroundColor = Color.clear;
            u.camera.targetTexture = target;
            RenderParts(u, PortraitYaw, width / (float)height, viewHeight);
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            var picture = new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            picture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            picture.Apply();
            RenderTexture.active = previous;
            u.camera.targetTexture = null;
            u.camera.backgroundColor = background;
            Object.DestroyImmediate(u.EndStaticPreview());
            RenderTexture.ReleaseTemporary(target);
            return picture;
        }

        /// <summary>How tall <paramref name="rig"/> at rest looks to the stage camera, in world units: the tallest hero's
        /// value given to <see cref="Portrait"/> draws every hero at one scale.</summary>
        public static float ViewHeight(VoxelRig rig)
        {
            parts.Clear();
            AddRig(rig);
            if (parts.Count == 0) return 0f;
            Camera camera = Utility().camera;
            camera.transform.rotation = Quaternion.Euler(Pitch, 0f, 0f);
            Extent(Matrix4x4.Rotate(Quaternion.Euler(0f, PortraitYaw, 0f)), camera, out Vector3 min, out Vector3 max);
            return max.y - min.y;
        }

        // ---------------- What each asset shows ----------------

        private static Texture2D Icon(Object asset)
        {
            switch (asset)
            {
                case WeaponDefinition weapon: return weapon.Icon;
                case UpgradeDefinition upgrade: return upgrade.Icon;
                case MetaUpgradeDefinition meta: return meta.Icon;
                default: return null;
            }
        }

        private static SpriteSheet Sheet(Object asset)
        {
            switch (asset)
            {
                case SpriteSheet sheet when sheet.Texture != null: return sheet;
                case EnemyDefinition enemy when enemy.Rig == null && enemy.Sprite != null && enemy.Sprite.Texture != null: return enemy.Sprite;
                default: return null;
            }
        }

        // The meshes of a voxel asset in its rest pose, into parts.
        private static void Collect(Object asset)
        {
            parts.Clear();
            switch (asset)
            {
                case EnemyDefinition enemy: AddRig(enemy.Rig); break;
                case HeroDefinition hero: AddRig(hero.Rig); break;
                case VoxelRig rig: AddRig(rig); break;
                case VoxelModel model: AddModel(model, Matrix4x4.identity, null); break;
            }
        }

        private static void AddRig(VoxelRig rig)
        {
            if (rig == null || rig.Parts.Count == 0) return;
            RigJoint[] joints = rig.BuildJoints();
            var meshMatrices = new Matrix4x4[joints.Length];
            var jointScratch = new Matrix4x4[joints.Length];
            RigPose.Evaluate(joints, 0f, 0f, meshMatrices, jointScratch);
            for (int i = 0; i < joints.Length; i++) AddModel(rig.Parts[i].Model, meshMatrices[i], rig.Material);
        }

        private static void AddModel(VoxelModel model, Matrix4x4 matrix, Material fallback)
        {
            if (model == null || model.Mesh == null) return;
            Material material = model.Material != null ? model.Material : fallback;
            if (material != null) parts.Add((model.Mesh, matrix, material));
        }

        // ---------------- Drawing ----------------

        private static PreviewRenderUtility Utility()
        {
            if (utility != null) return utility;
            utility = new PreviewRenderUtility();
            utility.camera.orthographic = true;
            utility.camera.clearFlags = CameraClearFlags.SolidColor;
            utility.camera.backgroundColor = Background;
            utility.lights[0].intensity = 1.2f;
            utility.lights[0].transform.rotation = Quaternion.Euler(50f, -40f, 0f);
            utility.lights[1].intensity = 0.4f;
            utility.ambientColor = new Color(0.35f, 0.38f, 0.48f);
            AssemblyReloadEvents.beforeAssemblyReload += Release;
            return utility;
        }

        private static void Release()
        {
            utility?.Cleanup();
            utility = null;
        }

        // Every part's own corners as the camera sees them: x right, y up, z into the view.
        private static void Extent(Matrix4x4 turn, Camera camera, out Vector3 min, out Vector3 max)
        {
            Vector3 right = camera.transform.right, up = camera.transform.up, forward = camera.transform.forward;
            min = Vector3.one * float.MaxValue;
            max = Vector3.one * float.MinValue;
            foreach ((Mesh mesh, Matrix4x4 matrix, Material _) in parts)
            {
                Bounds local = mesh.bounds;
                Matrix4x4 m = turn * matrix;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 corner = m.MultiplyPoint3x4(local.center + Vector3.Scale(local.extents,
                        new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1)));
                    var onView = new Vector3(Vector3.Dot(corner, right), Vector3.Dot(corner, up), Vector3.Dot(corner, forward));
                    min = Vector3.Min(min, onView);
                    max = Vector3.Max(max, onView);
                }
            }
        }

        // viewHeight above 0: a fixed scale, feet at the bottom (Portrait); else the frame fits the model.
        private static void RenderParts(PreviewRenderUtility u, float yaw, float aspect, float viewHeight = 0f)
        {
            // The model turns on the spot; the camera keeps the stage's angle. The frame fits every part's own corners
            // as the camera sees them, so a tall model fills the height and a wide one the width.
            Matrix4x4 turn = Matrix4x4.Rotate(Quaternion.Euler(0f, yaw, 0f));
            Camera camera = u.camera;
            camera.transform.rotation = Quaternion.Euler(Pitch, 0f, 0f);
            Vector3 right = camera.transform.right, up = camera.transform.up, forward = camera.transform.forward;
            Extent(turn, camera, out Vector3 min, out Vector3 max);
            Vector3 middle = (min + max) * 0.5f;
            float halfWidth = (max.x - min.x) * 0.5f, halfHeight = (max.y - min.y) * 0.5f;
            if (viewHeight > 0f)
            {
                camera.orthographicSize = viewHeight * 0.5f * Margin;
                middle.y = min.y - viewHeight * (Margin - 1f) * 0.25f + camera.orthographicSize;
            }
            else camera.orthographicSize = Mathf.Max(0.05f, Mathf.Max(halfHeight, halfWidth / Mathf.Max(0.1f, aspect))) * Margin;
            Vector3 centre = right * middle.x + up * middle.y + forward * middle.z;
            float depth = Mathf.Max(0.1f, max.z - min.z);
            camera.transform.position = centre - forward * depth * 2f;
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = depth * 4f;

            foreach ((Mesh mesh, Matrix4x4 matrix, Material material) in parts)
                for (int s = 0; s < mesh.subMeshCount; s++) u.DrawMesh(mesh, turn * matrix, material, s);

            // The voxel shader cuts a see-through hole round the hero; a value left over from Play mode must not cut
            // into the preview. Fog is off in previews. Shaders compile at once here, or the first picture of a
            // session comes out blank while they compile in the background.
            Vector4 focus = Shader.GetGlobalVector(FocusId);
            Shader.SetGlobalVector(FocusId, Vector4.zero);
            bool fog = RenderSettings.fog;
            Unsupported.SetRenderSettingsUseFogNoDirty(false);
            bool async = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            u.Render(true, false);
            ShaderUtil.allowAsyncCompilation = async;
            Unsupported.SetRenderSettingsUseFogNoDirty(fog);
            Shader.SetGlobalVector(FocusId, focus);
        }

        // Frames run left to right, top row first; texture v runs bottom up (as in SH_Sprite_PixelSprite).
        private static Rect FirstFrame(SpriteSheet sheet)
        {
            float w = 1f / Mathf.Max(1, sheet.Columns), h = 1f / Mathf.Max(1, sheet.Rows);
            return new Rect(0f, 1f - h, w, h);
        }

        // The largest rect inside area with the picture's aspect, centred, in whole multiples of its pixels when it fits.
        private static Rect Fit(Rect area, float pixelsWide, float pixelsHigh)
        {
            float scale = Mathf.Min(area.width / pixelsWide, area.height / pixelsHigh);
            if (scale >= 1f) scale = Mathf.Floor(scale);
            float w = pixelsWide * scale, h = pixelsHigh * scale;
            return new Rect(area.x + (area.width - w) * 0.5f, area.y + (area.height - h) * 0.5f, w, h);
        }

        // A copy of part of a texture (unreadable ones too), fitted into a width by height picture, pixel-hard.
        private static Texture2D Copy(Texture2D source, Rect uv, float pixelsWide, float pixelsHigh, int width, int height)
        {
            Rect fit = Fit(new Rect(0f, 0f, width, height), pixelsWide, pixelsHigh);
            int w = Mathf.Max(1, Mathf.RoundToInt(fit.width)), h = Mathf.Max(1, Mathf.RoundToInt(fit.height));
            RenderTexture target = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            FilterMode filter = source.filterMode;
            source.filterMode = FilterMode.Point;
            Graphics.Blit(source, target, uv.size, uv.position);
            source.filterMode = filter;

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            var result = new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var clear = new Color32[width * height];
            result.SetPixels32(clear);
            result.ReadPixels(new Rect(0, 0, w, h), Mathf.RoundToInt(fit.x), Mathf.RoundToInt(fit.y));
            result.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            return result;
        }
    }

    /// <summary>
    /// The preview pane and Project thumbnail for the game's assets (see <see cref="AssetPreviews"/>). Drag the preview
    /// to turn a voxel model.
    /// </summary>
    public abstract class AssetPreviewEditor : UnityEditor.Editor
    {
        private const float DegreesPerPixel = 0.6f;
        private float yaw = 150f;

        public override bool HasPreviewGUI() => target != null && AssetPreviews.CanDraw(target);

        public override GUIContent GetPreviewTitle() => new GUIContent(target != null ? target.name : "Preview");

        public override void OnInteractivePreviewGUI(Rect r, GUIStyle background)
        {
            Event e = Event.current;
            int id = GUIUtility.GetControlID(FocusType.Passive);
            if (e.type == EventType.MouseDown && r.Contains(e.mousePosition))
            {
                GUIUtility.hotControl = id;
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && GUIUtility.hotControl == id)
            {
                yaw -= e.delta.x * DegreesPerPixel;
                e.Use();
                Repaint();
            }
            else if (e.type == EventType.MouseUp && GUIUtility.hotControl == id)
            {
                GUIUtility.hotControl = 0;
                e.Use();
            }
            AssetPreviews.Draw(target, r, yaw);
        }

        public override void OnPreviewGUI(Rect r, GUIStyle background) => AssetPreviews.Draw(target, r, yaw);

        public override Texture2D RenderStaticPreview(string assetPath, Object[] subAssets, int width, int height) =>
            AssetPreviews.Render(target, width, height);
    }

    [CustomEditor(typeof(EnemyDefinition)), CanEditMultipleObjects] public sealed class EnemyPreviewEditor : AssetPreviewEditor { }
    [CustomEditor(typeof(HeroDefinition)), CanEditMultipleObjects] public sealed class HeroPreviewEditor : AssetPreviewEditor { }
    [CustomEditor(typeof(VoxelRig)), CanEditMultipleObjects] public sealed class VoxelRigPreviewEditor : AssetPreviewEditor { }
    [CustomEditor(typeof(VoxelModel)), CanEditMultipleObjects] public sealed class VoxelModelPreviewEditor : AssetPreviewEditor { }
    [CustomEditor(typeof(WeaponDefinition)), CanEditMultipleObjects] public sealed class WeaponPreviewEditor : AssetPreviewEditor { }
    [CustomEditor(typeof(UpgradeDefinition)), CanEditMultipleObjects] public sealed class UpgradePreviewEditor : AssetPreviewEditor { }
    [CustomEditor(typeof(MetaUpgradeDefinition)), CanEditMultipleObjects] public sealed class MetaUpgradePreviewEditor : AssetPreviewEditor { }
    [CustomEditor(typeof(SpriteSheet)), CanEditMultipleObjects] public sealed class SpriteSheetPreviewEditor : AssetPreviewEditor { }
}
