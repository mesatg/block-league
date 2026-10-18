using UnityEditor;

namespace BlockLeague.Editor
{
    /// <summary>Everything under Assets/_Project/Art imports as a UI-ready sprite without mipmaps.</summary>
    public sealed class ArtImportRules : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/_Project/Art/")) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
        }
    }
}
