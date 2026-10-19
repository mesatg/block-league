using UnityEditor;
using UnityEngine;

namespace BlockLeague.Editor
{
    /// <summary>
    /// Everything under Assets/_Project/Art imports as a UI-ready sprite without mipmaps; generated art additionally
    /// clamps and filters bilinearly. App icons under Assets/_Project/AppIcon import as plain uncompressed textures.
    /// Sprite borders are set by <see cref="ArtGenerator"/>, not here.
    /// </summary>
    public sealed class ArtImportRules : AssetPostprocessor
    {
        private const string GeneratedFolder = "Assets/_Project/Art/Generated/";
        private const string AppIconFolder = "Assets/_Project/AppIcon/";

        private void OnPreprocessTexture()
        {
            var importer = (TextureImporter)assetImporter;

            if (assetPath.StartsWith(AppIconFolder))
            {
                importer.textureType = TextureImporterType.Default;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                return;
            }

            if (!assetPath.StartsWith("Assets/_Project/Art/")) return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;

            if (assetPath.StartsWith(GeneratedFolder))
            {
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.npotScale = TextureImporterNPOTScale.None;
            }
        }
    }
}
