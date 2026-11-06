using System;
using System.Collections.Generic;
using System.IO;
using BlockLeague.Core;
using BlockLeague.Data;
using BlockLeague.Editor;
using BlockLeague.Sound;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BlockLeague.Core.Tests
{
    public class SoundGeneratorTests
    {
        const string LibraryPath = "Assets/_Project/Audio/SoundLibrary.asset";

        static string Root => Path.GetDirectoryName(Application.dataPath);

        static SoundLibrary LoadLibrary() => AssetDatabase.LoadAssetAtPath<SoundLibrary>(LibraryPath);

        static string GeneratedPath(string file) => "Assets/_Project/Audio/Generated/" + file;

        [Test]
        public void Generate_WritesEverySound_AndFillsLibrary()
        {
            Assert.GreaterOrEqual(SoundGenerator.Generate(Root), 0);
            var lib = LoadLibrary();
            Assert.IsNotNull(lib);
            foreach (var id in SoundRecipes.All)
            {
                Assert.IsTrue(File.Exists(Path.Combine(Root, GeneratedPath(id + ".wav"))), id.ToString());
                Assert.IsNotNull(lib.Pick(id), id.ToString());
            }
            for (int step = 1; step <= 8; step++)
            {
                Assert.IsTrue(File.Exists(Path.Combine(Root, GeneratedPath("combo_" + step + ".wav"))), "combo " + step);
                Assert.IsNotNull(lib.ComboNote(step), "combo " + step);
            }
        }

        [Test]
        public void Generate_Twice_NoChanges()
        {
            SoundGenerator.Generate(Root);
            var before = new Dictionary<string, byte[]>();
            foreach (var id in SoundRecipes.All)
                before[id + ".wav"] = File.ReadAllBytes(Path.Combine(Root, GeneratedPath(id + ".wav")));

            Assert.AreEqual(0, SoundGenerator.Generate(Root));

            foreach (var kv in before)
                CollectionAssert.AreEqual(kv.Value, File.ReadAllBytes(Path.Combine(Root, GeneratedPath(kv.Key))), kv.Key);
        }

        [Test]
        public void Generate_KeepsNonGeneratedClip()
        {
            SoundGenerator.Generate(Root);
            var lib = LoadLibrary();
            var own = AudioClip.Create("own", 100, 1, 44100, false);
            var original = lib.entries.FindIndex(e => e.id == SoundId.Tap);
            var saved = lib.entries[original];
            var list = new List<SoundLibrary.Entry>(lib.entries);
            list[original] = new SoundLibrary.Entry { id = SoundId.Tap, clips = new[] { own }, volume = 0.5f };
            lib.SetEntries(list);

            try
            {
                SoundGenerator.Generate(Root);
                // An in-memory clip has no asset path, so it counts as non-generated and stays.
                Assert.AreSame(own, LoadLibrary().Pick(SoundId.Tap));
                Assert.AreEqual(0.5f, LoadLibrary().Volume(SoundId.Tap));
            }
            finally
            {
                var restore = new List<SoundLibrary.Entry>(lib.entries);
                restore[original] = saved;
                lib.SetEntries(restore);
                SoundGenerator.Generate(Root);
            }
        }

        static readonly SoundId[] Cc0Ids =
        {
            SoundId.Tap, SoundId.ButtonDown, SoundId.ButtonUp, SoundId.PopupOpen, SoundId.PopupClose, SoundId.PickUp, SoundId.Invalid,
            SoundId.Place, SoundId.Clear1, SoundId.Clear2, SoundId.Clear3, SoundId.Clear4, SoundId.NoSpace, SoundId.Spike,
            SoundId.Coins, SoundId.Fanfare, SoundId.Praise, SoundId.Revive,
        };

        [Test]
        public void Generate_KeepsCc0Entries()
        {
            SoundGenerator.Generate(Root);
            var lib = LoadLibrary();
            foreach (var id in Cc0Ids)
            {
                var clip = lib.Pick(id);
                Assert.IsNotNull(clip, id.ToString());
                StringAssert.StartsWith("Assets/_Project/Audio/CC0/", AssetDatabase.GetAssetPath(clip), id.ToString());
            }
            Assert.AreEqual(0, SoundGenerator.Generate(Root));
            foreach (var id in Cc0Ids)
                StringAssert.StartsWith("Assets/_Project/Audio/CC0/", AssetDatabase.GetAssetPath(LoadLibrary().Pick(id)), id.ToString());
        }

        [Test]
        public void Generate_GivesBothMusicTracks_AClipEach_StreamedVorbis()
        {
            SoundGenerator.Generate(Root);
            var lib = LoadLibrary();
            var menu = lib.Pick(SoundId.Music);
            var game = lib.Pick(SoundId.MusicGame);
            Assert.IsNotNull(menu);
            Assert.IsNotNull(game);
            Assert.AreNotSame(menu, game);
            foreach (var clip in new[] { menu, game })
            {
                var importer = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip));
                var s = importer.defaultSampleSettings;
                Assert.AreEqual(AudioClipLoadType.Streaming, s.loadType, clip.name);
                Assert.AreEqual(AudioCompressionFormat.Vorbis, s.compressionFormat, clip.name);
                Assert.IsTrue(importer.forceToMono, clip.name);
                Assert.IsFalse(NormalizeOn(importer), clip.name);
            }
            Assert.Greater(menu.length, 25f);
            Assert.Greater(game.length, 30f);
        }

        [Test]
        public void Library_MissingId_ReturnsNull()
        {
            var lib = ScriptableObject.CreateInstance<SoundLibrary>();
            Assert.IsNull(lib.Pick(SoundId.Whistle));
            Assert.IsNull(lib.ComboNote(3));
            Assert.AreEqual(1f, lib.Volume(SoundId.Whistle));
            lib.SetEntries(new[] { new SoundLibrary.Entry { id = SoundId.Tap, clips = new AudioClip[] { null }, volume = 0.4f } });
            Assert.IsNull(lib.Pick(SoundId.Tap), "only null clips");
            Assert.AreEqual(0.4f, lib.Volume(SoundId.Tap));
        }

        static bool NormalizeOn(AudioImporter importer) =>
            new SerializedObject(importer).FindProperty("m_Normalize").boolValue;

        [Test]
        public void GeneratedImport_MusicStreams_SfxDecompressOnLoad()
        {
            SoundGenerator.Generate(Root);
            foreach (var id in SoundRecipes.All)
            {
                var importer = (AudioImporter)AssetImporter.GetAtPath(GeneratedPath(id + ".wav"));
                var s = importer.defaultSampleSettings;
                Assert.IsTrue(importer.forceToMono, id.ToString());
                Assert.IsFalse(NormalizeOn(importer), id + " keeps its headroom");
                Assert.AreEqual(System.Array.IndexOf(UiIds, id) >= 0 ? AudioCompressionFormat.PCM : AudioCompressionFormat.Vorbis, s.compressionFormat, id.ToString());
                Assert.AreEqual(id == SoundId.Music || id == SoundId.MusicGame ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad, s.loadType, id.ToString());
            }
        }

        static readonly SoundId[] UiIds =
        {
            SoundId.Tap, SoundId.ButtonDown, SoundId.ButtonUp, SoundId.PopupOpen, SoundId.PopupClose, SoundId.PickUp, SoundId.Invalid, SoundId.Place,
        };

        [Test]
        public void UiClips_ImportAsPcm_DecompressOnLoad_Mono_NoNormalize()
        {
            SoundGenerator.Generate(Root);
            var lib = LoadLibrary();
            foreach (var id in UiIds)
            {
                var importer = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(lib.Pick(id)));
                var s = importer.defaultSampleSettings;
                Assert.AreEqual(AudioCompressionFormat.PCM, s.compressionFormat, id + " is PCM for the lowest start latency");
                Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, s.loadType, id.ToString());
                Assert.IsTrue(importer.forceToMono, id.ToString());
                Assert.IsFalse(NormalizeOn(importer), id.ToString());
            }
            Assert.AreEqual(0, SoundGenerator.Generate(Root), "a second run changes nothing");
        }

        [Test]
        public void AudioManager_UsesBestLatencyDspBuffer()
        {
            var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/AudioManager.asset")[0]);
            Assert.AreEqual(256, so.FindProperty("m_DSPBufferSize").intValue);
        }
    }
}
