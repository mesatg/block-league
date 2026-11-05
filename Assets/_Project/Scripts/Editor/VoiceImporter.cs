using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BlockLeague.Core;
using BlockLeague.Data;
using BlockLeague.Sound;
using UnityEditor;
using UnityEngine;

namespace BlockLeague.Editor
{
    /// <summary>
    /// Imports the developer's announcer recordings (<c>../voice-recordings/goal.wav</c>, <c>swish.wav</c>, ...): cleans each one
    /// (<see cref="VoiceProcessor"/>), writes it to Audio/Voice, configures the importer and assigns it to its voice <see cref="SoundId"/>
    /// in the <see cref="SoundLibrary"/>. Missing words, non-WAV files and unreadable files are reported, never fatal: the game plays
    /// without any voice.
    /// </summary>
    public static class VoiceImporter
    {
        public const string OutputFolder = "Assets/_Project/Audio/Voice";
        private const string LibraryPath = "Assets/_Project/Audio/SoundLibrary.asset";

        public sealed class Result
        {
            public readonly List<string> Imported = new List<string>();
            public readonly List<string> Missing = new List<string>();
            public readonly List<string> NonWav = new List<string>();
            public readonly List<string> Failed = new List<string>();
            public bool FolderFound;

            public string Summary()
            {
                var sb = new StringBuilder();
                sb.Append($"Voice import: {Imported.Count} of {VoiceCatalog.Names.Count} imported");
                if (Imported.Count > 0) sb.Append(" (" + string.Join(", ", Imported) + ")");
                if (!FolderFound) sb.Append(". The recordings folder does not exist yet: create it and put the WAV files in");
                if (Missing.Count > 0) sb.Append(". Missing: " + string.Join(", ", Missing));
                foreach (var f in NonWav) sb.Append($". {f}: convert to WAV (mp3/m4a are not read), skipped");
                foreach (var f in Failed) sb.Append(". Failed: " + f);
                return sb.ToString();
            }
        }

        private static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);

        /// <summary>The recordings folder, next to the repo: <c>../voice-recordings</c>.</summary>
        public static string RecordingsFolder => Path.GetFullPath(Path.Combine(ProjectRoot, "..", "voice-recordings"));

        [MenuItem("Block League/Import Voice Recordings")]
        private static void ImportMenu()
        {
            var library = AssetDatabase.LoadAssetAtPath<SoundLibrary>(LibraryPath);
            if (library == null)
            {
                Debug.LogError("Voice import: the SoundLibrary is missing, run Block League/Generate Sounds first.");
                return;
            }
            Debug.Log(Import(RecordingsFolder, OutputFolder, library).Summary());
        }

        /// <summary>Entry point for <c>-executeMethod</c>: exits 0 unless the library is missing or the import throws.</summary>
        public static void ImportBatch()
        {
            int code = 0;
            try
            {
                var library = AssetDatabase.LoadAssetAtPath<SoundLibrary>(LibraryPath);
                if (library == null) throw new InvalidOperationException("the SoundLibrary is missing, run SoundGenerator.GenerateBatch first");
                Debug.Log(Import(RecordingsFolder, OutputFolder, library).Summary());
            }
            catch (Exception e)
            {
                Debug.LogError("Voice import failed: " + e);
                code = 1;
            }
            EditorApplication.Exit(code);
        }

        /// <summary>
        /// Imports every recording found in <paramref name="recordingsFolder"/> into <paramref name="outputAssetFolder"/> (an "Assets/..." path)
        /// and assigns the clips in <paramref name="library"/>. Words without a usable recording keep whatever the library has for them.
        /// </summary>
        public static Result Import(string recordingsFolder, string outputAssetFolder, SoundLibrary library)
        {
            var result = new Result { FolderFound = Directory.Exists(recordingsFolder) };
            var files = new List<string>();
            if (result.FolderFound)
                foreach (var path in Directory.GetFiles(recordingsFolder)) files.Add(Path.GetFileName(path));

            foreach (var f in VoiceCatalog.NonWavTakes(files)) result.NonWav.Add(f);

            var assigned = new Dictionary<SoundId, AudioClip>();
            string outputFull = Path.Combine(ProjectRoot, outputAssetFolder);
            foreach (var name in VoiceCatalog.Names)
            {
                string take = VoiceCatalog.PickTake(name, files);
                if (take == null)
                {
                    result.Missing.Add(name);
                    continue;
                }
                try
                {
                    var samples = VoiceProcessor.Process(File.ReadAllBytes(Path.Combine(recordingsFolder, take)));
                    var bytes = WavEncoder.Encode(samples);
                    Directory.CreateDirectory(outputFull);
                    string full = Path.Combine(outputFull, name + ".wav");
                    if (!File.Exists(full) || !BytesEqual(File.ReadAllBytes(full), bytes)) File.WriteAllBytes(full, bytes);

                    string assetPath = outputAssetFolder + "/" + name + ".wav";
                    AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
                    ConfigureImporter(assetPath);
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
                    if (clip == null) throw new InvalidOperationException("Unity did not import " + assetPath + " as a clip");
                    assigned[VoiceCatalog.IdOf(name)] = clip;
                    result.Imported.Add(name);
                }
                catch (Exception e) when (e is FormatException || e is IOException || e is InvalidOperationException)
                {
                    result.Failed.Add($"{take}: {e.Message}");
                }
            }

            Assign(library, assigned);
            AssetDatabase.SaveAssets();
            return result;
        }

        private static void Assign(SoundLibrary library, Dictionary<SoundId, AudioClip> assigned)
        {
            if (assigned.Count == 0) return;
            var entries = new List<SoundLibrary.Entry>(library.entries);
            foreach (var kv in assigned)
            {
                int at = entries.FindIndex(e => e.id == kv.Key);
                var entry = at >= 0 ? entries[at] : new SoundLibrary.Entry { id = kv.Key, volume = 1f };
                entry.clips = new[] { kv.Value };
                if (entry.volume <= 0f) entry.volume = 1f;
                if (at >= 0) entries[at] = entry; else entries.Add(entry);
            }
            library.SetEntries(entries);
            EditorUtility.SetDirty(library);
        }

        // Voice clips: mono, Vorbis 0.7, decompressed on load so the word starts on time, no import normalisation.
        private static void ConfigureImporter(string assetPath)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
            if (importer == null) return;
            bool dirty = false;
            if (!importer.forceToMono) { importer.forceToMono = true; dirty = true; }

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
            want.loadType = AudioClipLoadType.DecompressOnLoad;
            want.compressionFormat = AudioCompressionFormat.Vorbis;
            want.quality = 0.7f;
            want.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            want.preloadAudioData = true;
            if (want.loadType != s.loadType || want.compressionFormat != s.compressionFormat
                || !Mathf.Approximately(want.quality, s.quality) || want.sampleRateSetting != s.sampleRateSetting
                || want.preloadAudioData != s.preloadAudioData)
            {
                importer.defaultSampleSettings = want;
                dirty = true;
            }
            if (dirty) importer.SaveAndReimport();
        }

        private static bool BytesEqual(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }
    }
}
