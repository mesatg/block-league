using System;
using System.Collections.Generic;
using System.IO;
using BlockLeague.Art;
using BlockLeague.Data;
using BlockLeague.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace BlockLeague.Core.Tests
{
    public class ArtGeneratorTests
    {
        const string LibraryPath = "Assets/_Project/Art/ArtLibrary.asset";
        const string GameAtlasPath = "Assets/_Project/Art/Generated/GameAtlas.spriteatlasv2";
        const string UiAtlasPath = "Assets/_Project/Art/Generated/UiAtlas.spriteatlasv2";

        static string Root => Path.GetDirectoryName(Application.dataPath);

        static ArtLibrary LoadLibrary() => AssetDatabase.LoadAssetAtPath<ArtLibrary>(LibraryPath);

        static ArtLibrary MakeLibrary(params string[] keys)
        {
            var lib = ScriptableObject.CreateInstance<ArtLibrary>();
            var list = new List<ArtLibrary.Entry>();
            foreach (var key in keys)
            {
                var tex = new Texture2D(4, 4);
                list.Add(new ArtLibrary.Entry { key = key, sprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f)) });
            }
            lib.SetEntries(list);
            return lib;
        }

        [Test]
        public void Generate_WritesEveryFile_AndFillsLibrary()
        {
            Assert.GreaterOrEqual(ArtGenerator.Generate(Root), 0);
            var lib = LoadLibrary();
            Assert.IsNotNull(lib);
            foreach (var e in ArtManifest.Build(Palette.Sports))
            {
                Assert.IsTrue(File.Exists(Path.Combine(Root, "Assets/_Project", e.Path)), e.Path);
                if (e.Path.StartsWith("Art/Generated/"))
                    Assert.IsNotNull(lib.Get(e.Key), e.Key);
            }
            Assert.IsTrue(File.Exists(Path.Combine(Root, GameAtlasPath)));
            Assert.IsTrue(File.Exists(Path.Combine(Root, UiAtlasPath)));
        }

        [Test]
        public void Generate_Twice_IdenticalBytes()
        {
            ArtGenerator.Generate(Root);
            var before = new Dictionary<string, byte[]>();
            foreach (var e in ArtManifest.Build(Palette.Sports))
                before[e.Path] = File.ReadAllBytes(Path.Combine(Root, "Assets/_Project", e.Path));

            Assert.AreEqual(0, ArtGenerator.Generate(Root));

            foreach (var kv in before)
                CollectionAssert.AreEqual(kv.Value, File.ReadAllBytes(Path.Combine(Root, "Assets/_Project", kv.Key)), kv.Key);
        }

        [Test]
        public void Generate_PainterThrows_WritesNothing()
        {
            ArtGenerator.Generate(Root);
            var entries = new List<ArtEntry>(ArtManifest.Build(Palette.Sports));
            // An existing file would change, a new file would appear, and the last painter throws.
            var existing = entries.Find(e => e.Key == ArtKeys.Button("green"));
            existing.Paint = () => UiPainter.Circle();
            entries.Add(new ArtEntry
            {
                Key = "test/new", Path = "Art/Generated/Ui/zz_should_not_exist.png", Atlas = ArtAtlas.Ui,
                Paint = () => UiPainter.Panel(),
            });
            entries.Add(new ArtEntry
            {
                Key = "test/boom", Path = "Art/Generated/Ui/zz_boom.png", Atlas = ArtAtlas.Ui,
                Paint = () => throw new InvalidOperationException("boom"),
            });

            string existingFile = Path.Combine(Root, "Assets/_Project", existing.Path);
            string atlasFile = Path.Combine(Root, UiAtlasPath);
            var bytes = File.ReadAllBytes(existingFile);
            var time = File.GetLastWriteTimeUtc(existingFile);
            var atlasBytes = File.ReadAllBytes(atlasFile);
            var atlasTime = File.GetLastWriteTimeUtc(atlasFile);

            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("boom"));
            Assert.Less(ArtGenerator.Generate(Root, entries), 0);

            CollectionAssert.AreEqual(bytes, File.ReadAllBytes(existingFile));
            Assert.AreEqual(time, File.GetLastWriteTimeUtc(existingFile));
            CollectionAssert.AreEqual(atlasBytes, File.ReadAllBytes(atlasFile));
            Assert.AreEqual(atlasTime, File.GetLastWriteTimeUtc(atlasFile));
            Assert.IsFalse(File.Exists(Path.Combine(Root, "Assets/_Project/Art/Generated/Ui/zz_should_not_exist.png")));
            Assert.IsFalse(File.Exists(Path.Combine(Root, "Assets/_Project/Art/Generated/Ui/zz_boom.png")));
        }

        [Test]
        public void Generate_IncludesFxInGameAtlas()
        {
            ArtGenerator.Generate(Root);
            var atlas = AssetDatabase.LoadAssetAtPath<UnityEngine.U2D.SpriteAtlas>(GameAtlasPath);
            foreach (var name in EffectPainter.Names)
            {
                var sprite = LoadLibrary().Get(ArtKeys.Fx(name));
                Assert.IsNotNull(sprite, name);
                Assert.IsTrue(AssetDatabase.GetAssetPath(sprite).StartsWith("Assets/_Project/Art/Generated/Game/"), name);
                Assert.IsTrue(atlas.CanBindTo(sprite), name + " must pack into the GameAtlas");
            }
        }

        static Color32[] LoadPixels(string path, out int width, out int height)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Assert.IsTrue(ImageConversion.LoadImage(tex, File.ReadAllBytes(Path.Combine(Root, path)), false), path);
            width = tex.width;
            height = tex.height;
            var px = tex.GetPixels32();
            UnityEngine.Object.DestroyImmediate(tex);
            return px;
        }

        [Test]
        public void NoCrescentWordmark_CrescentBoxTransparent_RestUnchanged()
        {
            SplashWordmarkBuilder.Build();
            var src = LoadPixels(SplashWordmarkBuilder.SourcePath, out int w, out int h);
            var dst = LoadPixels(SplashWordmarkBuilder.OutputPath, out int w2, out int h2);
            Assert.AreEqual((w, h), (w2, h2));
            var box = BlockLeague.UI.SplashScreen.CrescentPixelBox(w, h, SplashWordmarkBuilder.Padding);
            Assert.Greater(box.width, 30);

            bool crescentWasThere = false;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var a = src[y * w + x];
                    var b = dst[y * w + x];
                    if (box.Contains(new Vector2Int(x, y)))
                    {
                        Assert.AreEqual(0, b.a, $"{x},{y} inside the crescent box");
                        if (a.a > 128 && a.r > 150 && a.g < 100) crescentWasThere = true;
                    }
                    else
                    {
                        Assert.AreEqual(a, b, $"{x},{y} outside the box must not change");
                        Assert.IsFalse(b.a > 128 && b.r > 150 && b.g < 100, $"{x},{y} red pixel left outside the box");
                    }
                }
            Assert.IsTrue(crescentWasThere, "the box must cover the red crescent of the source");
        }

        [Test]
        public void Importers_PackedSourcesUncompressed_FieldsAstc()
        {
            ArtGenerator.Generate(Root);
            foreach (var e in ArtManifest.Build(Palette.Sports))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath("Assets/_Project/" + e.Path);
                var android = importer.GetPlatformTextureSettings("Android");
                if (e.Path.StartsWith("Art/Generated/Fields/"))
                {
                    Assert.IsTrue(android.overridden, e.Path);
                    Assert.AreEqual(TextureImporterFormat.ASTC_6x6, android.format, e.Path);
                }
                else if (e.Atlas != ArtAtlas.None)
                {
                    Assert.AreEqual(TextureImporterCompression.Uncompressed, importer.textureCompression, e.Path);
                    Assert.IsFalse(android.overridden, e.Path);
                }
            }
        }

        [Test]
        public void Atlases_StillAstc()
        {
            ArtGenerator.Generate(Root);
            foreach (var path in new[] { GameAtlasPath, UiAtlasPath })
            {
                var importer = (UnityEditor.U2D.SpriteAtlasImporter)AssetImporter.GetAtPath(path);
                var android = importer.GetPlatformSettings("Android");
                Assert.IsTrue(android.overridden, path);
                Assert.AreEqual(TextureImporterFormat.ASTC_6x6, android.format, path);
            }
        }

        [Test]
        public void ButtonSprite_HasNineSliceBorder()
        {
            ArtGenerator.Generate(Root);
            var sprite = LoadLibrary().Get(ArtKeys.Button("green"));
            Assert.IsNotNull(sprite);
            Assert.AreEqual(new Vector4(48, 48, 48, 48), sprite.border);
            var pill = LoadLibrary().Get(ArtKeys.Pill);
            Assert.AreEqual(new Vector4(30, 0, 30, 0), pill.border);
        }

        [Test]
        public void Library_UnknownSkin_ReturnsClassic()
        {
            var lib = MakeLibrary(ArtKeys.Block("blocks_classic", 2), ArtKeys.Field("field_grass"));
            Assert.AreSame(lib.Get(ArtKeys.Block("blocks_classic", 2)), lib.Block("blocks_missing", 2));
            Assert.AreSame(lib.Get(ArtKeys.Field("field_grass")), lib.Field("field_unknown"));
            Assert.IsNull(lib.Block("blocks_neon", 4), "no sprite for the sport, not even classic");
        }

        [Test]
        public void Library_MissingKey_ReturnsNull()
        {
            var lib = MakeLibrary("a");
            Assert.IsNull(lib.Get("nope"));
            Assert.IsNull(lib.Get(null));
            Assert.IsNotNull(lib.Get("a"));
        }

        [Test]
        public void Library_Background_UsesPalette()
        {
            var lib = MakeLibrary();
            var c = Palette.FieldBackground("field_night");
            Assert.AreEqual(new Color32(c.R, c.G, c.B, 255), (Color32)lib.Background("field_night"));
            var navy = Palette.Navy;
            Assert.AreEqual(new Color32(navy.R, navy.G, navy.B, 255), (Color32)lib.Background("whatever"));
        }

        [Test]
        public void SportAssets_MatchPalette()
        {
            string[] names = { "Football", "Basketball", "Tennis", "Volleyball", "Baseball" };
            for (int i = 0; i < names.Length; i++)
            {
                var sport = AssetDatabase.LoadAssetAtPath<SportDefinition>($"Assets/_Project/Data/Sports/{names[i]}.asset");
                var expected = Palette.Sports[i];
                Assert.AreEqual(new Color32(expected.R, expected.G, expected.B, 255), (Color32)sport.color, names[i]);
            }
        }
    }
}
