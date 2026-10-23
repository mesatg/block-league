using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace BlockLeague.Editor
{
    /// <summary>
    /// Creates the two TMP font assets from the TTFs in Art/Fonts: Lilita One (titles, buttons, score) and Nunito
    /// ExtraBold (body). Static atlases, so builds do not need the source font. Run:
    /// <c>-executeMethod BlockLeague.Editor.FontAssetBuilder.Build</c>.
    /// </summary>
    public static class FontAssetBuilder
    {
        public const string FontFolder = "Assets/_Project/Art/Fonts";
        public const string TitleAssetPath = FontFolder + "/LilitaOne SDF.asset";
        public const string BodyAssetPath = FontFolder + "/Nunito SDF.asset";
        /// <summary>TMP's default font: the fallback for glyphs the two display fonts lack.</summary>
        public const string FallbackAssetPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        /// <summary>Static fallback holding the currency signs that Liberation Sans SDF (Latin-1 and euro only) lacks.</summary>
        public const string CurrencyAssetPath = FontFolder + "/Currency Fallback SDF.asset";
        // TMP Essentials' LiberationSans.ttf.
        private const string LiberationFontGuid = "e3265ab4bf004d28a9537516768c1c75";

        private const string TitleFontPath = FontFolder + "/LilitaOne-Regular.ttf";
        private const string BodyFontPath = FontFolder + "/Nunito-ExtraBold.ttf";

        private const int SamplingSize = 90;
        private const int Padding = 9;
        // 1024 wide, 2048 high: the 90 pt glyphs of the whole Latin-1 range do not fit one 1024 x 1024 atlas.
        private const int AtlasWidth = 1024;
        private const int AtlasHeight = 2048;

        [MenuItem("Block League/Build Font Assets")]
        public static void Build()
        {
            CreateAsset(AssetDatabase.GUIDToAssetPath(LiberationFontGuid), CurrencyAssetPath, CurrencyCharacters(), fallbacks: false, atlas: 512);
            CreateAsset(TitleFontPath, TitleAssetPath, Characters());
            CreateAsset(BodyFontPath, BodyAssetPath, Characters());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Block League font assets built.");
        }

        /// <summary>U+0020-U+007E, U+00A0-U+00FF and the few symbols the UI uses (currency signs for store prices).</summary>
        public static uint[] Characters()
        {
            var list = new List<uint>();
            for (uint c = 0x20; c <= 0x7E; c++) list.Add(c);
            for (uint c = 0xA0; c <= 0xFF; c++) list.Add(c);
            list.AddRange(new uint[] { 0x2022, 0x00D7, 0x2190, 0x2192 }); // bullet, multiplication sign, arrows
            list.AddRange(new uint[] { 0x20AC, 0x20BA, 0x20B9, 0x20BD, 0x20A9, 0x202F }); // euro, lira, rupee, ruble, won, narrow no-break space
            return list.ToArray();
        }

        /// <summary>The currency signs and the narrow no-break space.</summary>
        public static uint[] CurrencyCharacters() => new uint[] { 0x20AC, 0x20BA, 0x20B9, 0x20BD, 0x20A9, 0x202F };

        private static void CreateAsset(string fontPath, string assetPath, uint[] characters, bool fallbacks = true, int atlas = 0)
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(fontPath);
            if (font == null) throw new System.InvalidOperationException($"Font not found: {fontPath}");

            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath) != null) AssetDatabase.DeleteAsset(assetPath);

            var asset = TMP_FontAsset.CreateFontAsset(font, SamplingSize, Padding, GlyphRenderMode.SDFAA,
                atlas > 0 ? atlas : AtlasWidth, atlas > 0 ? atlas : AtlasHeight, AtlasPopulationMode.Dynamic, false);
            if (asset == null) throw new System.InvalidOperationException($"Could not create a font asset from {fontPath}");

            asset.name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            AssetDatabase.CreateAsset(asset, assetPath);
            asset.material.name = asset.name + " Material";
            asset.atlasTexture.name = asset.name + " Atlas";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            AssetDatabase.AddObjectToAsset(asset.atlasTexture, asset);

            asset.TryAddCharacters(characters, out var missing);
            if (missing != null && missing.Length > 0)
                Debug.LogWarning($"{asset.name}: {missing.Length} characters not in the font ({new string(System.Array.ConvertAll(missing, m => (char)m))}).");

            if (fallbacks)
            {
                // Glyphs a display font lacks fall back to Liberation Sans, then to the currency signs it lacks too.
                var liberation = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FallbackAssetPath);
                var currency = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(CurrencyAssetPath);
                if (liberation == null) throw new System.InvalidOperationException($"Fallback font not found: {FallbackAssetPath}");
                if (currency == null) throw new System.InvalidOperationException($"Fallback font not found: {CurrencyAssetPath}");
                asset.fallbackFontAssetTable = new List<TMP_FontAsset> { liberation, currency };
            }

            asset.atlasPopulationMode = AtlasPopulationMode.Static; // build needs no source font
            // The celebration texts switch outlines on at run time (UiFactory.Outline); the shader variant has to be in the build.
            asset.material.EnableKeyword("OUTLINE_ON");
            EditorUtility.SetDirty(asset);
            EditorUtility.SetDirty(asset.material);
            EditorUtility.SetDirty(asset.atlasTexture);
            AssetDatabase.SaveAssetIfDirty(asset);
        }
    }
}
