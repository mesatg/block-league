using System;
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
    public class VoiceImporterTests
    {
        const string TestAssets = "Assets/_Project/Audio/VoiceImportTest";

        string _recordings;

        [SetUp]
        public void SetUp()
        {
            _recordings = Path.Combine(Path.GetTempPath(), "bl-voice-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_recordings);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_recordings)) Directory.Delete(_recordings, true);
            AssetDatabase.DeleteAsset(TestAssets);
        }

        static byte[] Recording(float hz, int rate = 22050)
        {
            // 0.2 s of quiet room, a 0.3 s word, 0.2 s of quiet room
            var s = new float[(int)(0.7f * rate)];
            for (int i = (int)(0.2f * rate); i < (int)(0.5f * rate); i++) s[i] = 0.3f * Mathf.Sin(2 * Mathf.PI * hz * i / rate);
            return WavEncoder.Encode(s, rate);
        }

        [Test]
        public void Import_TwoRecordings_AssignsThoseIdsAndLeavesTheRestEmpty()
        {
            File.WriteAllBytes(Path.Combine(_recordings, "goal.wav"), Recording(400f));
            File.WriteAllBytes(Path.Combine(_recordings, "new_best_1.wav"), Recording(600f));
            File.WriteAllBytes(Path.Combine(_recordings, "new_best_2.wav"), Recording(900f));
            File.WriteAllBytes(Path.Combine(_recordings, "swish.mp3"), new byte[] { 1, 2, 3 });
            var library = ScriptableObject.CreateInstance<SoundLibrary>();

            var result = VoiceImporter.Import(_recordings, TestAssets, library);

            CollectionAssert.AreEquivalent(new[] { "goal", "new_best" }, result.Imported);
            CollectionAssert.Contains(result.Missing, "swish");
            CollectionAssert.DoesNotContain(result.Missing, "goal");
            CollectionAssert.AreEqual(new[] { "swish.mp3" }, result.NonWav);
            StringAssert.Contains("swish.mp3: convert to WAV", result.Summary());
            Assert.IsEmpty(result.Failed);

            Assert.IsNotNull(library.Pick(SoundId.VoiceGoal));
            Assert.IsNotNull(library.Pick(SoundId.VoiceNewBest));
            foreach (var id in new[] { SoundId.VoiceSwish, SoundId.VoiceAce, SoundId.VoiceSpike, SoundId.VoiceHomeRun, SoundId.VoicePerfect,
                SoundId.VoiceCleanSheet, SoundId.VoiceNicePlay, SoundId.VoiceGreatShot, SoundId.VoiceUnstoppable })
                Assert.IsNull(library.Pick(id), id.ToString());

            var clip = library.Pick(SoundId.VoiceGoal);
            Assert.AreEqual(AssetDatabase.GetAssetPath(clip), TestAssets + "/goal.wav");
            Assert.AreEqual(44100, clip.frequency);
            Assert.AreEqual(1, clip.channels);
            // 0.3 s word + two 20 ms pads + 0.6 s reverb tail
            Assert.AreEqual(0.94f, clip.length, 0.03f);
            Assert.IsTrue(File.Exists(Path.Combine(_recordings, "swish.mp3")), "source files are never touched");
        }

        [Test]
        public void Import_ConfiguresMonoVorbisDecompressOnLoadNoNormalize()
        {
            File.WriteAllBytes(Path.Combine(_recordings, "ace.wav"), Recording(500f));
            var library = ScriptableObject.CreateInstance<SoundLibrary>();
            VoiceImporter.Import(_recordings, TestAssets, library);

            var importer = (AudioImporter)AssetImporter.GetAtPath(TestAssets + "/ace.wav");
            var s = importer.defaultSampleSettings;
            Assert.IsTrue(importer.forceToMono);
            Assert.AreEqual(AudioCompressionFormat.Vorbis, s.compressionFormat);
            Assert.AreEqual(0.7f, s.quality, 1e-3f);
            Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, s.loadType);
            Assert.IsFalse(new SerializedObject(importer).FindProperty("m_Normalize").boolValue);
        }

        [Test]
        public void Import_Twice_KeepsTheFileAndTheAssignment()
        {
            File.WriteAllBytes(Path.Combine(_recordings, "spike.wav"), Recording(450f));
            var library = ScriptableObject.CreateInstance<SoundLibrary>();
            VoiceImporter.Import(_recordings, TestAssets, library);
            string full = Path.Combine(Path.GetDirectoryName(Application.dataPath), TestAssets, "spike.wav");
            var first = File.ReadAllBytes(full);

            VoiceImporter.Import(_recordings, TestAssets, library);

            CollectionAssert.AreEqual(first, File.ReadAllBytes(full), "deterministic output");
            Assert.AreEqual(1, library.entries.FindAll(e => e.id == SoundId.VoiceSpike).Count, "no duplicate entry");
            Assert.IsNotNull(library.Pick(SoundId.VoiceSpike));
        }

        [Test]
        public void Import_PrefersTheBestTake()
        {
            File.WriteAllBytes(Path.Combine(_recordings, "perfect_1.wav"), Recording(300f));
            File.WriteAllBytes(Path.Combine(_recordings, "perfect_best.wav"), Recording(1200f));
            var library = ScriptableObject.CreateInstance<SoundLibrary>();
            VoiceImporter.Import(_recordings, TestAssets, library);

            var clip = library.Pick(SoundId.VoicePerfect);
            var data = new float[clip.samples];
            clip.GetData(data, 0);
            int crossings = 0;
            for (int i = 1; i < data.Length; i++) if ((data[i - 1] < 0f) != (data[i] < 0f)) crossings++;
            // 0.3 s at 1200 Hz is 720 crossings; the 300 Hz take would give 180.
            Assert.Greater(crossings, 500);
        }

        [Test]
        public void Import_MissingFolderAndSilentFile_ReportButDoNotFail()
        {
            var library = ScriptableObject.CreateInstance<SoundLibrary>();
            var none = VoiceImporter.Import(Path.Combine(_recordings, "nope"), TestAssets, library);
            Assert.IsFalse(none.FolderFound);
            Assert.AreEqual(VoiceCatalog.Names.Count, none.Missing.Count);
            Assert.IsEmpty(none.Imported);
            StringAssert.Contains("does not exist yet", none.Summary());

            File.WriteAllBytes(Path.Combine(_recordings, "goal.wav"), WavEncoder.Encode(new float[44100]));
            File.WriteAllBytes(Path.Combine(_recordings, "ace.wav"), new byte[] { 1, 2, 3, 4 });
            var bad = VoiceImporter.Import(_recordings, TestAssets, library);
            Assert.AreEqual(2, bad.Failed.Count);
            Assert.IsEmpty(bad.Imported);
            Assert.IsNull(library.Pick(SoundId.VoiceGoal));
        }
    }
}
