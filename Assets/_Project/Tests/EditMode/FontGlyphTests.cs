using BlockLeague.Editor;
using NUnit.Framework;
using TMPro;
using UnityEngine.TextCore.LowLevel;
using UnityEditor;

namespace BlockLeague.Core.Tests
{
    public class FontGlyphTests
    {
        // U+20BA, U+20B9 and U+20BD are in none of the approved fonts (Lilita One, Nunito, Liberation Sans); see FontAssetBuilder.
        [TestCase(FontAssetBuilder.TitleAssetPath, "€4,99")]
        [TestCase(FontAssetBuilder.TitleAssetPath, "4\u202F900 ₩")]
        [TestCase(FontAssetBuilder.TitleAssetPath, "1\u00A0299,00\u00A0€ $1.99")]
        [TestCase(FontAssetBuilder.BodyAssetPath, "€4,99 ₩ 4\u202F900")]
        public void FontOrItsFallback_ResolvesEveryCharacter(string assetPath, string text)
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            Assert.IsNotNull(font, assetPath);
            Assert.IsTrue(font.HasCharacters(text, out var missing, true, false),
                "missing: " + (missing == null ? "" : string.Join(",", missing)));
        }

        [TestCase(FontAssetBuilder.TitleAssetPath)]
        [TestCase(FontAssetBuilder.BodyAssetPath)]
        public void FontAsset_IsStaticWithFallback(string assetPath)
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            Assert.AreEqual(AtlasPopulationMode.Static, font.atlasPopulationMode);
            Assert.IsNotNull(font.fallbackFontAssetTable);
            Assert.AreEqual(2, font.fallbackFontAssetTable.Count);
            Assert.AreEqual(FontAssetBuilder.FallbackAssetPath, AssetDatabase.GetAssetPath(font.fallbackFontAssetTable[0]));
            Assert.AreEqual(FontAssetBuilder.CurrencyAssetPath, AssetDatabase.GetAssetPath(font.fallbackFontAssetTable[1]));
        }
    }
}
