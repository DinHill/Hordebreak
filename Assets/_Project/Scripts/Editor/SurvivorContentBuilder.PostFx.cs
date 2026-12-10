using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Hordebreak.EditorTools
{
    /// <summary>
    /// 0.0.4, full 3D: the camera's bloom, so glowing voxels (lanterns, embers, flames, spells; see the Voxel shader's
    /// _GlowIntensity) shine. One night profile for every scene: only light brighter than white blooms, so the moonlit
    /// palette is left as it is. The renderer gets URP's post-processing data, the camera HDR and post-processing.
    /// </summary>
    public static partial class SurvivorContentBuilder
    {
        private const string PostFxDir = Root + "/Art/PostFx";
        private const string PostFxProfilePath = PostFxDir + "/PF_Night.asset";
        private const string RendererPath = "Assets/Settings/URP_Renderer.asset";
        private const string PostProcessDataPath = "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset";

        /// <summary>Makes or updates the night profile (bloom) and turns post-processing on in the renderer.</summary>
        private static void BuildPostFx()
        {
            EnsureFolder(PostFxDir);
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostFxProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, PostFxProfilePath);
            }
            if (!profile.TryGet(out Bloom bloom))
            {
                bloom = profile.Add<Bloom>(true);
                bloom.name = "Bloom";
                AssetDatabase.AddObjectToAsset(bloom, profile);
            }
            bloom.active = true;
            bloom.threshold.Override(1.2f); // only glow (HDR, well above white) blooms, not a brightly lit face
            bloom.intensity.Override(1.1f);
            bloom.scatter.Override(0.62f);
            bloom.highQualityFiltering.Override(false);
            EditorUtility.SetDirty(bloom);

            // 0.0.3 Phase B's vignette: the screen's corners sink into the night, so the eye stays on the hero.
            if (!profile.TryGet(out Vignette vignette))
            {
                vignette = profile.Add<Vignette>(true);
                vignette.name = "Vignette";
                AssetDatabase.AddObjectToAsset(vignette, profile);
            }
            vignette.active = true;
            vignette.color.Override(new Color(0.02f, 0.015f, 0.04f));
            vignette.intensity.Override(0.34f);
            vignette.smoothness.Override(0.42f);
            vignette.rounded.Override(false);
            EditorUtility.SetDirty(vignette);
            EditorUtility.SetDirty(profile);

            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (renderer == null)
            {
                Debug.LogWarning("[Hordebreak] No URP renderer at " + RendererPath + ": bloom stays off.");
                return;
            }
            if (renderer.postProcessData == null)
            {
                renderer.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(PostProcessDataPath);
                if (renderer.postProcessData == null) Debug.LogWarning("[Hordebreak] URP's PostProcessData was not found: bloom stays off.");
                EditorUtility.SetDirty(renderer);
            }
        }

        /// <summary>A global volume with the night profile, and a camera that renders HDR with post-processing.</summary>
        private static void WirePostFx(Scene scene, Camera camera)
        {
            camera.allowHDR = true;
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.None;
            EditorUtility.SetDirty(data);

            GameObject root = FindOrCreateRoot(scene, "Post Processing");
            Volume volume = GetOrAdd<Volume>(root);
            volume.isGlobal = true;
            volume.priority = 0f;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostFxProfilePath);
            EditorUtility.SetDirty(volume);
        }
    }
}
