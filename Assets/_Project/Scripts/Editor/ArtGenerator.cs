using System;
using System.Collections.Generic;
using System.IO;
using BlockLeague.Art;
using BlockLeague.Data;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.U2D;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.U2D;
using Object = UnityEngine.Object;

namespace BlockLeague.Editor
{
    /// <summary>
    /// Paints every sprite from <see cref="ArtManifest"/> into the project, builds the two Sprite Atlases,
    /// fills the <see cref="ArtLibrary"/> and sets the app icons. Safe to run repeatedly: unchanged files stay untouched.
    /// </summary>
    public static class ArtGenerator
    {
        private const string ProjectAssets = "Assets/_Project/";
        private const string LibraryPath = ProjectAssets + "Art/ArtLibrary.asset";
        private const string GameAtlasPath = ProjectAssets + "Art/Generated/GameAtlas.spriteatlasv2";
        private const string UiAtlasPath = ProjectAssets + "Art/Generated/UiAtlas.spriteatlasv2";
        private const string AllStarPath = ProjectAssets + "Data/Modes/AllStar.asset";
        private const string GeneratedPrefix = "Art/Generated/";

        private static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);

        [MenuItem("Block League/Generate Art")]
        private static void Generate()
        {
            int n = Generate(ProjectRoot);
            Debug.Log(n < 0 ? "Art generation failed, nothing was written." : $"Art generated, {n} file(s) written or changed.");
        }

        /// <summary>Entry point for <c>-executeMethod</c>: exits 0 on success, 1 when generation failed.</summary>
        public static void GenerateBatch()
        {
            int n;
            try { n = Generate(ProjectRoot); }
            catch (Exception e)
            {
                Debug.LogError("Art generation failed: " + e);
                n = -1;
            }
            Debug.Log(n < 0 ? "Art generation failed." : $"Art generated, {n} file(s) written or changed.");
            EditorApplication.Exit(n < 0 ? 1 : 0);
        }

        /// <summary>Returns the number of PNG files written or changed, or -1 when a painter failed (nothing is written then).</summary>
        public static int Generate(string projectRoot) => Generate(projectRoot, ArtManifest.Build(ReadSportColors()));

        public static int Generate(string projectRoot, IReadOnlyList<ArtEntry> entries)
        {
            // 1. Paint and encode everything first: a failing painter must not leave half a run behind.
            var encoded = new byte[entries.Count][];
            for (int i = 0; i < entries.Count; i++)
            {
                try { encoded[i] = PngEncoder.Encode(entries[i].Paint()); }
                catch (Exception e)
                {
                    Debug.LogError($"Art generation failed painting '{entries[i].Key}': {e.Message}");
                    return -1;
                }
            }

            // 2. Write only the files whose bytes differ.
            int changed = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                string full = Path.Combine(projectRoot, ProjectAssets, entries[i].Path);
                if (File.Exists(full) && BytesEqual(File.ReadAllBytes(full), encoded[i])) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(full));
                File.WriteAllBytes(full, encoded[i]);
                changed++;
            }
            AssetDatabase.Refresh();

            // 3. Importer settings, atlases, library, icons.
            foreach (var e in entries)
                if (e.Path.StartsWith(GeneratedPrefix)) ConfigureImporter(e);

            EnsureAtlas(GameAtlasPath, ProjectAssets + "Art/Generated/Game");
            EnsureAtlas(UiAtlasPath, ProjectAssets + "Art/Generated/Ui");
            FillLibrary(entries);
            SetAppIcons();

            AssetDatabase.SaveAssets();
            return changed;
        }

        private static IReadOnlyList<ArtColor> ReadSportColors()
        {
            var mode = AssetDatabase.LoadAssetAtPath<ModeDefinition>(AllStarPath);
            if (mode == null || mode.sports == null || mode.sports.Length != 5)
                throw new InvalidOperationException("AllStar mode with five sports not found; run Block League > Build Default Data.");
            var colors = new ArtColor[5];
            for (int i = 0; i < 5; i++)
            {
                Color32 c = mode.sports[i].color;
                colors[i] = new ArtColor(c.r, c.g, c.b);
            }
            return colors;
        }

        private static bool BytesEqual(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        private static void ConfigureImporter(ArtEntry e)
        {
            var importer = AssetImporter.GetAtPath(ProjectAssets + e.Path) as TextureImporter;
            if (importer == null) return;
            bool dirty = false;

            var border = new Vector4(e.BorderLeft, e.BorderBottom, e.BorderRight, e.BorderTop);
            if (importer.spriteBorder != border)
            {
                importer.spriteBorder = border;
                dirty = true;
            }

            var android = importer.GetPlatformTextureSettings("Android");
            if (e.Atlas != ArtAtlas.None)
            {
                // Packed sprites ship only inside their atlas, which applies ASTC once; a compressed source would be compressed twice.
                if (importer.textureCompression != TextureImporterCompression.Uncompressed)
                {
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    dirty = true;
                }
                if (android.overridden)
                {
                    android.overridden = false;
                    importer.SetPlatformTextureSettings(android);
                    dirty = true;
                }
            }
            else if (!android.overridden || android.format != TextureImporterFormat.ASTC_6x6)
            {
                android.name = "Android";
                android.overridden = true;
                android.format = TextureImporterFormat.ASTC_6x6;
                android.maxTextureSize = 2048;
                importer.SetPlatformTextureSettings(android);
                dirty = true;
            }

            if (dirty) importer.SaveAndReimport();
        }

        private static void EnsureAtlas(string atlasPath, string folderPath)
        {
            var folder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(folderPath);
            if (folder == null) throw new InvalidOperationException("Missing folder " + folderPath);

            bool exists = File.Exists(Path.Combine(ProjectRoot, atlasPath));
            var asset = exists ? SpriteAtlasAsset.Load(atlasPath) : new SpriteAtlasAsset();
            bool assetDirty = !exists;

            bool hasFolder = false;
            var loaded = exists ? AssetDatabase.LoadAssetAtPath<SpriteAtlas>(atlasPath) : null;
            if (loaded != null)
                foreach (var p in loaded.GetPackables())
                    if (p == folder) hasFolder = true;
            if (!hasFolder)
            {
                asset.Add(new Object[] { folder });
                assetDirty = true;
            }
            if (!asset.IsIncludeInBuild())
            {
                asset.SetIncludeInBuild(true);
                assetDirty = true;
            }
            if (assetDirty)
            {
                SpriteAtlasAsset.Save(asset, atlasPath);
                AssetDatabase.ImportAsset(atlasPath);
            }

            var importer = (SpriteAtlasImporter)AssetImporter.GetAtPath(atlasPath);
            bool dirty = false;

            var packing = importer.packingSettings;
            if (packing.padding != 4 || packing.enableRotation || packing.enableTightPacking)
            {
                packing.padding = 4;
                packing.enableRotation = false;
                packing.enableTightPacking = false;
                importer.packingSettings = packing;
                dirty = true;
            }

            var tex = importer.textureSettings;
            if (tex.generateMipMaps || tex.filterMode != FilterMode.Bilinear)
            {
                tex.generateMipMaps = false;
                tex.filterMode = FilterMode.Bilinear;
                importer.textureSettings = tex;
                dirty = true;
            }

            var android = importer.GetPlatformSettings("Android");
            if (!android.overridden || android.format != TextureImporterFormat.ASTC_6x6)
            {
                android.name = "Android";
                android.overridden = true;
                android.format = TextureImporterFormat.ASTC_6x6;
                android.maxTextureSize = 2048;
                importer.SetPlatformSettings(android);
                dirty = true;
            }

            if (dirty) importer.SaveAndReimport();
        }

        private static void FillLibrary(IReadOnlyList<ArtEntry> entries)
        {
            var library = AssetDatabase.LoadAssetAtPath<ArtLibrary>(LibraryPath);
            bool created = library == null;
            if (created) library = ScriptableObject.CreateInstance<ArtLibrary>();

            var wanted = new List<ArtLibrary.Entry>();
            foreach (var e in entries)
            {
                if (!e.Path.StartsWith(GeneratedPrefix)) continue;
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ProjectAssets + e.Path);
                if (sprite == null)
                {
                    Debug.LogWarning($"Art '{e.Key}' did not import as a sprite ({e.Path}).");
                    continue;
                }
                wanted.Add(new ArtLibrary.Entry { key = e.Key, sprite = sprite });
            }

            bool same = !created && library.entries.Count == wanted.Count;
            for (int i = 0; same && i < wanted.Count; i++)
                same = library.entries[i].key == wanted[i].key && library.entries[i].sprite == wanted[i].sprite;

            if (created)
            {
                library.SetEntries(wanted);
                AssetDatabase.CreateAsset(library, LibraryPath);
            }
            else if (!same)
            {
                library.SetEntries(wanted);
                EditorUtility.SetDirty(library);
            }
        }

        private static void SetAppIcons()
        {
            var ios = LoadTexture("AppIcon/ios.png");
            var foreground = LoadTexture("AppIcon/android_foreground.png");
            var background = LoadTexture("AppIcon/android_background.png");
            if (ios == null || foreground == null || background == null)
            {
                Debug.LogWarning("App icon textures are missing; icons were not set.");
                return;
            }

            // iOS: every icon slot (application, spotlight, settings, notification, marketing) shows the same square art.
            var iosTarget = NamedBuildTarget.iOS;
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(iosTarget))
                AssignIcons(iosTarget, kind, ios, null);

            // Android: adaptive layers (background, foreground); legacy and round use the full square art.
            var androidTarget = NamedBuildTarget.Android;
            AssignIcons(androidTarget, AndroidPlatformIconKind.Adaptive, background, foreground);
            AssignIcons(androidTarget, AndroidPlatformIconKind.Round, ios, null);
            AssignIcons(androidTarget, AndroidPlatformIconKind.Legacy, ios, null);
        }

        // One texture per slot, or (first, second) for two-layer adaptive slots.
        private static void AssignIcons(NamedBuildTarget target, PlatformIconKind kind, Texture2D first, Texture2D second)
        {
            var icons = PlayerSettings.GetPlatformIcons(target, kind);
            bool changed = false;
            foreach (var icon in icons)
            {
                for (int layer = 0; layer < icon.maxLayerCount; layer++)
                {
                    var want = layer == 0 ? first : (second != null ? second : null);
                    if (want == null) continue;
                    if (icon.GetTexture(layer) == want) continue;
                    icon.SetTexture(want, layer);
                    changed = true;
                }
            }
            if (changed) PlayerSettings.SetPlatformIcons(target, kind, icons);
        }

        private static Texture2D LoadTexture(string path) =>
            AssetDatabase.LoadAssetAtPath<Texture2D>(ProjectAssets + path);
    }
}
