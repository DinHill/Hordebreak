using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using FontAsset = UnityEngine.TextCore.Text.FontAsset;

namespace Hordebreak.EditorTools
{
    /// <summary>
    /// Builds the interface font asset (UI/Fonts/PixelifySans.asset) from PixelifySans.ttf, with the font's own
    /// features (ligatures, kerning) left out. Pixelify Sans's "fi" and "fl" ligatures draw as a wrong glyph in UI
    /// Toolkit, so the USS points at this asset instead of the TTF. Run from Tools > Hordebreak > Build UI Font, or as
    /// part of Build Survivor Content.
    /// </summary>
    public static class UiFontBuilder
    {
        private const string FontPath = "Assets/_Project/UI/Fonts/PixelifySans.ttf";
        private const string AssetPath = "Assets/_Project/UI/Fonts/PixelifySans.asset";
        private const int SamplingPointSize = 48;
        private const int AtlasPadding = 4;
        private const int AtlasSize = 1024;

        /// <summary>Creates the font asset if it is missing; returns it, or null when the TTF is missing.</summary>
        [MenuItem("Tools/Hordebreak/Build UI Font")]
        public static FontAsset Build()
        {
            var existing = AssetDatabase.LoadAssetAtPath<FontAsset>(AssetPath);
            if (existing != null) return existing;

            var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            if (font == null)
            {
                Debug.LogWarning($"[Hordebreak] No UI font at {FontPath}.");
                return null;
            }

            FontAsset asset = FontAsset.CreateFontAsset(font, SamplingPointSize, AtlasPadding, GlyphRenderMode.SDFAA,
                AtlasSize, AtlasSize);
            asset.name = "PixelifySans";
            asset.getFontFeatures = false;

            AssetDatabase.CreateAsset(asset, AssetPath);
            asset.atlasTextures[0].name = "PixelifySans Atlas";
            AssetDatabase.AddObjectToAsset(asset.atlasTextures[0], asset);
            asset.material.name = "PixelifySans Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Hordebreak] Built the UI font asset at {AssetPath} (no ligatures).");
            return asset;
        }
    }
}
