using System;
using System.IO;
using BlockLeague.Art;
using BlockLeague.UI;
using UnityEditor;
using UnityEngine;

namespace BlockLeague.Editor
{
    /// <summary>
    /// Writes the splash wordmark without its red crescent: the brand PNG with the crescent's bounding box made transparent,
    /// so the splash's own crescent overlay is the only one on screen until it pops in at 1.2 s.
    /// The company brand files are never touched; the output is deterministic.
    /// </summary>
    public static class SplashWordmarkBuilder
    {
        public const string SourcePath = "Assets/_Project/Art/Brand/dreamninja-wordmark-light-1024.png";
        public const string OutputPath = "Assets/_Project/Art/Brand/dreamninja-wordmark-light-nocrescent-1024.png";
        public const int Padding = 2;

        [MenuItem("Block League/Build Splash Wordmark")]
        public static void Build()
        {
            string root = Path.GetDirectoryName(Application.dataPath);
            Build(Path.Combine(root, SourcePath), Path.Combine(root, OutputPath));
            AssetDatabase.ImportAsset(OutputPath);
            Debug.Log("Splash wordmark written: " + OutputPath);
        }

        /// <summary>Entry point for <c>-executeMethod</c>: exits 0 on success, 1 on failure.</summary>
        public static void BuildBatch()
        {
            int code = 0;
            try { Build(); }
            catch (Exception e)
            {
                Debug.LogError("Splash wordmark failed: " + e);
                code = 1;
            }
            EditorApplication.Exit(code);
        }

        public static void Build(string sourceFile, string outputFile)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!ImageConversion.LoadImage(tex, File.ReadAllBytes(sourceFile), false))
                    throw new InvalidDataException("Cannot decode " + sourceFile);
                int w = tex.width, h = tex.height;
                var px = tex.GetPixels32(); // bottom-up rows
                var topDown = new byte[w * h * 4];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        var c = px[y * w + x];
                        int i = ((h - 1 - y) * w + x) * 4;
                        topDown[i] = c.r;
                        topDown[i + 1] = c.g;
                        topDown[i + 2] = c.b;
                        topDown[i + 3] = c.a;
                    }

                var canvas = RgbaCanvas.FromRgbaTopDown(topDown, w, h);
                var box = SplashScreen.CrescentPixelBox(w, h, Padding);
                canvas.ClearRect(box.x, box.y, box.width, box.height);
                File.WriteAllBytes(outputFile, PngEncoder.Encode(canvas));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }
    }
}
