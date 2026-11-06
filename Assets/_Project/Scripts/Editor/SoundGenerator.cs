using System;
using System.Collections.Generic;
using System.IO;
using BlockLeague.Core;
using BlockLeague.Data;
using BlockLeague.Sound;
using UnityEditor;
using UnityEngine;

namespace BlockLeague.Editor
{
    /// <summary>
    /// Synthesizes the fallback sound set (<see cref="SoundRecipes"/>) into the project, configures the importers and fills the
    /// <see cref="SoundLibrary"/>. A clip that is not under Audio/Generated (e.g. an approved CC0 file) is never replaced.
    /// Safe to run repeatedly: unchanged files stay untouched.
    /// </summary>
    public static class SoundGenerator
    {
        private const string ProjectAssets = "Assets/_Project/";
        private const string GeneratedFolder = "Audio/Generated/";
        private const string LibraryPath = ProjectAssets + "Audio/SoundLibrary.asset";

        private static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);

        private static string SoundPath(SoundId id) => GeneratedFolder + id + ".wav";
        private static string ComboPath(int step) => GeneratedFolder + "combo_" + step + ".wav";

        [MenuItem("Block League/Generate Sounds")]
        private static void Generate()
        {
            int n = Generate(ProjectRoot);
            Debug.Log(n < 0 ? "Sound generation failed, nothing was written." : $"Sounds generated, {n} file(s) written or changed.");
        }

        /// <summary>Entry point for <c>-executeMethod</c>: exits 0 on success, 1 when generation failed.</summary>
        public static void GenerateBatch()
        {
            int n;
            try { n = Generate(ProjectRoot); }
            catch (Exception e)
            {
                Debug.LogError("Sound generation failed: " + e);
                n = -1;
            }
            Debug.Log(n < 0 ? "Sound generation failed." : $"Sounds generated, {n} file(s) written or changed.");
            EditorApplication.Exit(n < 0 ? 1 : 0);
        }

        /// <summary>Returns the number of WAV files written or changed, or -1 when a recipe failed (nothing is written then).</summary>
        public static int Generate(string projectRoot)
        {
            // 1. Synthesize and encode everything first: a failing recipe must not leave half a run behind.
            var files = new List<KeyValuePair<string, byte[]>>();
            try
            {
                foreach (var id in SoundRecipes.All)
                    files.Add(new KeyValuePair<string, byte[]>(SoundPath(id), WavEncoder.Encode(SoundRecipes.Build(id))));
                for (int step = 1; step <= SoundLibrary.ComboSteps; step++)
                    files.Add(new KeyValuePair<string, byte[]>(ComboPath(step), WavEncoder.Encode(SoundRecipes.ComboNote(step))));
            }
            catch (Exception e)
            {
                Debug.LogError("Sound generation failed: " + e.Message);
                return -1;
            }

            // 2. Write only the files whose bytes differ.
            int changed = 0;
            foreach (var f in files)
            {
                string full = Path.Combine(projectRoot, ProjectAssets, f.Key);
                if (File.Exists(full) && BytesEqual(File.ReadAllBytes(full), f.Value)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(full));
                File.WriteAllBytes(full, f.Value);
                changed++;
            }
            AssetDatabase.Refresh();

            // 3. Importer settings, then the library.
            foreach (var f in files) ConfigureImporter(ProjectAssets + f.Key, f.Key == SoundPath(SoundId.Music) || f.Key == SoundPath(SoundId.MusicGame), UiIds.Contains(PathId(f.Key)));
            FillLibrary();
            ConfigureUiClips();

            AssetDatabase.SaveAssets();
            return changed;
        }

        private static bool BytesEqual(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        // The short UI sounds (a tap, a press, a popup, a piece pick-up/place): PCM so they start with no decode, which keeps the
        // tick right under the finger. Everything else short is Vorbis.
        private static readonly HashSet<SoundId> UiIds = new HashSet<SoundId>
        {
            SoundId.Tap, SoundId.ButtonDown, SoundId.ButtonUp, SoundId.PopupOpen, SoundId.PopupClose, SoundId.PickUp, SoundId.Invalid, SoundId.Place,
        };

        // The sound id of a generated file ("Audio/Generated/Tap.wav"), or Music for anything that is not a plain id (combo notes).
        private static SoundId PathId(string path)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            return Enum.TryParse(name, out SoundId id) ? id : SoundId.Music;
        }

        // The library's clips for the UI ids, whether generated or an approved CC0 file, get the same PCM settings.
        private static void ConfigureUiClips()
        {
            var library = AssetDatabase.LoadAssetAtPath<SoundLibrary>(LibraryPath);
            if (library == null) return;
            foreach (var id in UiIds)
            {
                foreach (var entry in library.entries)
                {
                    if (entry.id != id || entry.clips == null) continue;
                    foreach (var clip in entry.clips)
                        if (clip != null) ConfigureImporter(AssetDatabase.GetAssetPath(clip), false, true);
                }
            }
        }

        // Short sounds: decompressed on load, forced mono (PCM for the UI set, Vorbis otherwise). Music: Vorbis, streamed.
        private static void ConfigureImporter(string assetPath, bool music, bool pcm)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
            if (importer == null) return;
            bool dirty = false;

            if (!importer.forceToMono) { importer.forceToMono = true; dirty = true; }

            // Unity normalises mono clips to full scale on import by default; that would undo the recipes' headroom and the music/effects balance.
            // AudioImporter has no public property for it, so it goes through the serialized field.
            var so = new SerializedObject(importer);
            var normalize = so.FindProperty("m_Normalize");
            if (normalize != null && normalize.boolValue)
            {
                normalize.boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
                dirty = true;
            }

            var s = importer.defaultSampleSettings;
            var want = s;
            want.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            want.compressionFormat = pcm ? AudioCompressionFormat.PCM : AudioCompressionFormat.Vorbis;
            want.quality = music ? 0.4f : 0.6f;
            want.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            want.preloadAudioData = !music;
            if (want.loadType != s.loadType || want.compressionFormat != s.compressionFormat
                || !Mathf.Approximately(want.quality, s.quality) || want.sampleRateSetting != s.sampleRateSetting
                || want.preloadAudioData != s.preloadAudioData)
            {
                importer.defaultSampleSettings = want;
                dirty = true;
            }

            if (dirty) importer.SaveAndReimport();
        }

        private static bool IsGenerated(AudioClip clip)
        {
            if (clip == null) return false;
            return AssetDatabase.GetAssetPath(clip).StartsWith(ProjectAssets + GeneratedFolder);
        }

        // A clip counts as "own" (kept) when it is assigned and is not one of the generated files.
        private static bool HasOwnClip(AudioClip[] clips)
        {
            if (clips == null) return false;
            foreach (var c in clips)
                if (c != null && !IsGenerated(c)) return true;
            return false;
        }

        private static void FillLibrary()
        {
            var library = AssetDatabase.LoadAssetAtPath<SoundLibrary>(LibraryPath);
            bool created = library == null;
            if (created) library = ScriptableObject.CreateInstance<SoundLibrary>();

            var wanted = new List<SoundLibrary.Entry>();
            foreach (var id in SoundRecipes.All)
            {
                SoundLibrary.Entry existing = default;
                foreach (var e in library.entries)
                    if (e.id == id) { existing = e; break; }

                if (HasOwnClip(existing.clips))
                {
                    wanted.Add(existing); // an approved file takes precedence over the generated one
                    continue;
                }
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectAssets + SoundPath(id));
                if (clip == null)
                {
                    Debug.LogWarning($"Sound '{id}' did not import as a clip ({SoundPath(id)}).");
                    wanted.Add(existing.clips == null ? new SoundLibrary.Entry { id = id, volume = 1f } : existing);
                    continue;
                }
                wanted.Add(new SoundLibrary.Entry { id = id, clips = new[] { clip }, volume = existing.volume > 0f ? existing.volume : 1f });
            }

            // The announcer voices have no recipe; their entries belong to the voice importer and stay as they are.
            foreach (var e in library.entries)
                if (SoundRecipes.IsVoice(e.id)) wanted.Add(e);

            var combo = new AudioClip[SoundLibrary.ComboSteps];
            for (int i = 0; i < combo.Length; i++)
            {
                var current = library.comboNotes != null && i < library.comboNotes.Length ? library.comboNotes[i] : null;
                combo[i] = current != null && !IsGenerated(current)
                    ? current
                    : AssetDatabase.LoadAssetAtPath<AudioClip>(ProjectAssets + ComboPath(i + 1));
            }

            bool same = !created && library.entries.Count == wanted.Count
                && library.comboNotes != null && library.comboNotes.Length == combo.Length;
            for (int i = 0; same && i < wanted.Count; i++)
                same = EntryEquals(library.entries[i], wanted[i]);
            for (int i = 0; same && i < combo.Length; i++)
                same = library.comboNotes[i] == combo[i];

            if (created)
            {
                library.SetEntries(wanted);
                library.comboNotes = combo;
                AssetDatabase.CreateAsset(library, LibraryPath);
            }
            else if (!same)
            {
                library.SetEntries(wanted);
                library.comboNotes = combo;
                EditorUtility.SetDirty(library);
            }
        }

        private static bool EntryEquals(SoundLibrary.Entry a, SoundLibrary.Entry b)
        {
            if (a.id != b.id || !Mathf.Approximately(a.volume, b.volume)) return false;
            int la = a.clips == null ? 0 : a.clips.Length, lb = b.clips == null ? 0 : b.clips.Length;
            if (la != lb) return false;
            for (int i = 0; i < la; i++)
                if (a.clips[i] != b.clips[i]) return false;
            return true;
        }
    }
}
