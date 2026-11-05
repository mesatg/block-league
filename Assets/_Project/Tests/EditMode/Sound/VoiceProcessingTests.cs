using System;
using System.Collections.Generic;
using BlockLeague.Core;
using NUnit.Framework;

namespace BlockLeague.Sound.Tests
{
    public class VoiceProcessingTests
    {
        const int Rate = Synth.SampleRate;

        // Builds a WAV file: channels interleaved, 16- or 24-bit PCM, optionally with the WAVE_FORMAT_EXTENSIBLE header and an extra chunk.
        static byte[] MakeWav(int rate, int bits, float[][] channels, bool extensible = false, bool extraChunk = false)
        {
            int ch = channels.Length, frames = channels[0].Length, bytes = bits / 8;
            var data = new List<byte>();
            for (int i = 0; i < frames; i++)
                for (int c = 0; c < ch; c++)
                {
                    int v = (int)Math.Round(channels[c][i] * (bits == 16 ? 32767.0 : 8388607.0));
                    for (int b = 0; b < bytes; b++) data.Add((byte)(v >> (8 * b)));
                }
            var o = new List<byte>();
            void Str(string s) { foreach (char c in s) o.Add((byte)c); }
            void I32(int v) { for (int b = 0; b < 4; b++) o.Add((byte)(v >> (8 * b))); }
            void I16(int v) { o.Add((byte)v); o.Add((byte)(v >> 8)); }
            Str("RIFF"); I32(0); Str("WAVE");
            if (extraChunk) { Str("LIST"); I32(5); for (int i = 0; i < 5; i++) o.Add(7); o.Add(0); } // odd size, padded
            Str("fmt "); I32(extensible ? 40 : 16);
            I16(extensible ? 0xFFFE : 1); I16(ch); I32(rate); I32(rate * ch * bytes); I16(ch * bytes); I16(bits);
            if (extensible) { I16(22); I16(bits); I32(4); I16(1); for (int i = 0; i < 14; i++) o.Add(0); }
            Str("data"); I32(data.Count); o.AddRange(data);
            var arr = o.ToArray();
            int riff = arr.Length - 8;
            for (int b = 0; b < 4; b++) arr[4 + b] = (byte)(riff >> (8 * b));
            return arr;
        }

        static float[] Sine(float hz, float seconds, float amp = 0.5f, int rate = Rate)
        {
            var s = new float[(int)(seconds * rate)];
            for (int i = 0; i < s.Length; i++) s[i] = amp * (float)Math.Sin(2 * Math.PI * hz * i / rate);
            return s;
        }

        static float Peak(float[] s)
        {
            float p = 0f;
            foreach (var v in s) p = Math.Max(p, Math.Abs(v));
            return p;
        }

        [Test]
        public void Decode_16Bit_Mono()
        {
            var src = Sine(440f, 0.1f);
            var mono = WavDecoder.Decode(MakeWav(Rate, 16, new[] { src }), out int rate);
            Assert.AreEqual(Rate, rate);
            Assert.AreEqual(src.Length, mono.Length);
            for (int i = 0; i < src.Length; i++) Assert.AreEqual(src[i], mono[i], 1f / 32767f + 1e-6f);
        }

        [Test]
        public void Decode_24Bit_Mono_KeepsPrecision()
        {
            var src = Sine(300f, 0.1f);
            var mono = WavDecoder.Decode(MakeWav(Rate, 24, new[] { src }), out _);
            for (int i = 0; i < src.Length; i++) Assert.AreEqual(src[i], mono[i], 2e-7f);
        }

        [Test]
        public void Decode_Stereo_AveragesToMono()
        {
            var left = Sine(200f, 0.05f, 0.6f);
            var right = new float[left.Length];
            for (int i = 0; i < right.Length; i++) right[i] = -left[i] * 0.5f;
            var mono = WavDecoder.Decode(MakeWav(Rate, 16, new[] { left, right }), out _);
            for (int i = 0; i < left.Length; i++) Assert.AreEqual((left[i] + right[i]) * 0.5f, mono[i], 1e-3f);
        }

        [Test]
        public void Decode_ExtensibleHeaderAndExtraChunk_And_24BitStereo()
        {
            var left = Sine(200f, 0.05f);
            var right = Sine(300f, 0.05f);
            var mono = WavDecoder.Decode(MakeWav(48000, 24, new[] { left, right }, extensible: true, extraChunk: true), out int rate);
            Assert.AreEqual(48000, rate);
            Assert.AreEqual(left.Length, mono.Length);
            Assert.AreEqual((left[100] + right[100]) * 0.5f, mono[100], 1e-5f);
        }

        [Test]
        public void Decode_Garbage_ThrowsFormatException()
        {
            Assert.Throws<FormatException>(() => WavDecoder.Decode(new byte[] { 1, 2, 3 }, out _));
            Assert.Throws<FormatException>(() => WavDecoder.Decode(System.Text.Encoding.ASCII.GetBytes("ID3 this is an mp3 not a wav at all, honest."), out _));
        }

        [Test]
        public void Resample_ChangesLengthByTheRateRatio()
        {
            Assert.AreEqual(2000, VoiceProcessor.Resample(new float[1000], 22050, 44100).Length, 1);
            Assert.AreEqual(4410, VoiceProcessor.Resample(new float[4800], 48000, 44100).Length, 1);
            var same = Sine(100f, 0.01f);
            Assert.AreSame(same, VoiceProcessor.Resample(same, 44100, 44100));
        }

        [Test]
        public void Resample_KeepsAToneAtTheSamePitch()
        {
            var src = Sine(1000f, 0.2f, 0.5f, 48000);
            var r = VoiceProcessor.Resample(src, 48000, 44100);
            int crossings = 0;
            for (int i = 1; i < r.Length; i++) if ((r[i - 1] < 0f) != (r[i] < 0f)) crossings++;
            Assert.AreEqual(1000f * 2 * 0.2f, crossings, 2f);
            Assert.AreEqual(0.5f, Peak(r), 0.01f);
        }

        [Test]
        public void Trim_RemovesSilenceAndKeepsA20msPad()
        {
            var tone = Sine(500f, 0.3f, 0.5f);
            var s = Synth.Concat(new float[Rate], tone, new float[Rate]);
            var t = VoiceProcessor.TrimSilence(s, Rate);
            int pad = (int)(0.02f * Rate);
            Assert.AreEqual(tone.Length + 2 * pad, t.Length, 40);
            // The first sound sample sits one pad in.
            int first = 0;
            while (first < t.Length && Math.Abs(t[first]) < 0.005f) first++;
            Assert.AreEqual(pad, first, 30);
        }

        [Test]
        public void Trim_KeepsQuietPartsAboveThreshold_DropsBelow()
        {
            var quiet = Sine(300f, 0.1f, 0.0015f);   // about -56 dBFS, below the threshold
            var audible = Sine(300f, 0.1f, 0.05f);    // about -26 dBFS
            var s = Synth.Concat(quiet, audible, quiet);
            var t = VoiceProcessor.TrimSilence(s, Rate);
            Assert.Less(t.Length, s.Length - Rate / 10);
            Assert.Greater(t.Length, audible.Length);
        }

        [Test]
        public void Trim_AllSilent_ReturnsEmpty()
        {
            Assert.AreEqual(0, VoiceProcessor.TrimSilence(new float[Rate], Rate).Length);
        }

        [Test]
        public void Reverb_AddsATailOfAtMostSixTenthsAndEndsSilent()
        {
            var dry = Sine(400f, 0.2f, 0.5f);
            var wet = VoiceProcessor.AddReverb(dry, Rate);
            Assert.AreEqual(dry.Length + (int)Math.Round(0.6 * Rate), wet.Length);
            Assert.AreEqual(0f, wet[wet.Length - 1], 1e-3f);
            // There is audible tail right after the dry part, and it dies away.
            float early = 0f, late = 0f;
            for (int i = dry.Length + 200; i < dry.Length + 2000; i++) early = Math.Max(early, Math.Abs(wet[i]));
            for (int i = wet.Length - 500; i < wet.Length; i++) late = Math.Max(late, Math.Abs(wet[i]));
            Assert.Greater(early, 0.005f);
            Assert.Less(late, early);
        }

        [Test]
        public void Reverb_KeepsTheDrySignalDominant()
        {
            var dry = Sine(400f, 0.2f, 0.5f);
            var wet = VoiceProcessor.AddReverb(dry, Rate);
            // Wet mix 0.18: the dry part stays within roughly +/- 40% of its level.
            Assert.That(Peak(wet), Is.InRange(0.5f * 0.8f, 0.5f * 1.5f));
        }

        [Test]
        public void Process_NormalizesToPointEight_FadesEnds_AddsTail_IsDeterministic()
        {
            var wav = MakeWav(22050, 16, new[] { Synth.Concat(new float[2205], Sine(500f, 0.3f, 0.2f, 22050), new float[2205]) });
            var a = VoiceProcessor.Process(wav);
            var b = VoiceProcessor.Process(wav);
            CollectionAssert.AreEqual(a, b);
            Assert.AreEqual(0.8f, Peak(a), 1e-4f);
            Assert.AreEqual(0f, a[0], 1e-3f, "fade in");
            Assert.AreEqual(0f, a[a.Length - 1], 1e-3f, "fade out");
            // 0.3 s tone + two 20 ms pads + 0.6 s tail
            Assert.AreEqual((0.3 + 0.04 + 0.6) * Rate, a.Length, 0.01 * Rate);
        }

        [Test]
        public void Process_SilentRecording_Throws()
        {
            Assert.Throws<FormatException>(() => VoiceProcessor.Process(MakeWav(Rate, 16, new[] { new float[Rate] })));
        }

        [Test]
        public void Catalog_NamesMapToTheVoiceIds()
        {
            Assert.AreEqual(11, VoiceCatalog.Names.Count);
            Assert.AreEqual(SoundId.VoiceGoal, VoiceCatalog.IdOf("goal"));
            Assert.AreEqual(SoundId.VoiceHomeRun, VoiceCatalog.IdOf("home_run"));
            Assert.AreEqual(SoundId.VoiceCleanSheet, VoiceCatalog.IdOf("clean_sheet"));
            Assert.AreEqual(SoundId.VoiceNewBest, VoiceCatalog.IdOf("new_best"));
            foreach (var name in VoiceCatalog.Names) Assert.IsTrue(SoundRecipes.IsVoice(VoiceCatalog.IdOf(name)), name);
        }

        [Test]
        public void PickTake_PrefersBest_ThenPlain_ThenLowestNumber()
        {
            Assert.AreEqual("goal_best.wav", VoiceCatalog.PickTake("goal", new[] { "goal.wav", "goal_1.wav", "goal_best.wav" }));
            Assert.AreEqual("goal.wav", VoiceCatalog.PickTake("goal", new[] { "goal_2.wav", "goal.wav" }));
            Assert.AreEqual("goal_2.wav", VoiceCatalog.PickTake("goal", new[] { "goal_10.wav", "goal_2.wav" }));
            Assert.AreEqual("Goal.WAV", VoiceCatalog.PickTake("goal", new[] { "Goal.WAV" }), "case-insensitive");
        }

        [Test]
        public void PickTake_IgnoresOtherNamesAndNonWav()
        {
            Assert.IsNull(VoiceCatalog.PickTake("goal", new[] { "goalie.wav", "goal.mp3", "swish.wav", "home_run.wav" }));
            Assert.IsNull(VoiceCatalog.PickTake("home", new[] { "home_run.wav" }));
            Assert.AreEqual("home_run_1.wav", VoiceCatalog.PickTake("home_run", new[] { "home_run_1.wav" }));
        }

        [Test]
        public void NonWavTakes_AreListedForConversion()
        {
            var files = new[] { "goal.mp3", "swish.m4a", "ace.wav", "readme.txt", "perfect.ogg" };
            var skipped = VoiceCatalog.NonWavTakes(files);
            CollectionAssert.AreEquivalent(new[] { "goal.mp3", "swish.m4a", "perfect.ogg" }, skipped);
        }
    }
}
