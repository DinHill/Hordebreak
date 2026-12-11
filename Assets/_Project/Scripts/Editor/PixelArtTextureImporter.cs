using UnityEditor;
using UnityEngine;

namespace Hordebreak.EditorTools
{
    /// <summary>
    /// Imports every texture under Art/Pixel as pixel art: point filtering, no compression, no mipmaps, full size,
    /// clamped (the ground tile repeats). Without this a sheet blurs, bleeds between frames and loses colors.
    /// </summary>
    public sealed class PixelArtTextureImporter : AssetPostprocessor
    {
        /// <summary>Textures in this folder (and below) are pixel art.</summary>
        public const string PixelFolder = "Assets/_Project/Art/Pixel/";

        /// <summary>Textures whose file name starts with this tile across the ground.</summary>
        public const string TiledPrefix = "Ground";

        private const int MaxSize = 8192;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(PixelFolder)) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.isReadable = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = MaxSize;
            bool tiled = System.IO.Path.GetFileName(assetPath).StartsWith(TiledPrefix);
            importer.wrapMode = tiled ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        }
    }
}
