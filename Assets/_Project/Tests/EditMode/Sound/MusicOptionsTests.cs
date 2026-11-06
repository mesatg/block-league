using System;
using System.IO;
using BlockLeague.Core;
using NUnit.Framework;

namespace BlockLeague.Sound.Tests
{
    public class MusicOptionsTests
    {
        static readonly char[] Options = { 'A', 'B', 'C' };

        static float Rms(float[] s, int from, int to)
        {
            double sum = 0;
            for (int i = from; i < to; i++) sum += s[i] * s[i];
            return (float)Math.Sqrt(sum / Math.Max(1, to - from));
        }

        static float ZeroCrossingRate(float[] s)
        {
            int n = 0;
            for (int i = 1; i < s.Length; i++)
                if ((s[i - 1] < 0f) != (s[i] < 0f)) n++;
            return n / (float)s.Length;
        }

        // Mean absolute first difference over the mean absolute level: higher means brighter, more high-frequency content.
        static float Brightness(float[] s)
        {
            double diff = 0, level = 0;
            for (int i = 1; i < s.Length; i++) { diff += Math.Abs(s[i] - s[i - 1]); level += Math.Abs(s[i]); }
            return (float)(diff / Math.Max(1e-9, level));
        }

        [TestCase('A', 124)]
        [TestCase('B', 108)]
        [TestCase('C', 100)]
        public void Option_IsWholeBarsAtItsBpm(char option, int bpm)
        {
            var s = SoundRecipes.MusicOption(option);
            Assert.AreEqual(bpm, SoundRecipes.MusicBpm(option));
            int bars = SoundRecipes.MusicBars(option);
            Assert.That(bars, Is.InRange(16, 32));
            int barSamples = (int)Math.Round(240.0 / bpm * Synth.SampleRate);
            Assert.AreEqual(barSamples, SoundRecipes.MusicBarSamples(option));
            Assert.AreEqual(bars * barSamples, s.Length);
        }

        [Test]
        public void Options_PeakAtMostHalf_AndAreNotSilent()
        {
            foreach (char o in Options)
            {
                var s = SoundRecipes.MusicOption(o);
                float peak = 0f;
                foreach (var v in s) peak = Math.Max(peak, Math.Abs(v));
                Assert.LessOrEqual(peak, 0.5001f, o.ToString());
                Assert.Greater(peak, 0.45f, o + " is normalized to the music level");
                Assert.Greater(Rms(s, 0, s.Length), 0.06f, o + " is dense, not a sparse blip");
                int bar = SoundRecipes.MusicBarSamples(o);
                for (int b = 0; b < SoundRecipes.MusicBars(o); b++)
                    Assert.Greater(Rms(s, b * bar, (b + 1) * bar), 0.02f, $"{o} bar {b} is not silent");
            }
        }

        [Test]
        public void Options_AreDeterministic()
        {
            foreach (char o in Options)
                CollectionAssert.AreEqual(WavEncoder.Encode(SoundRecipes.MusicOption(o)), WavEncoder.Encode(SoundRecipes.MusicOption(o)), o.ToString());
        }

        [Test]
        public void Options_LoopWithoutAClick()
        {
            foreach (char o in Options)
            {
                var s = SoundRecipes.MusicOption(o);
                Assert.AreEqual(0f, s[0], 0.02f, o + " start");
                Assert.AreEqual(0f, s[s.Length - 1], 0.02f, o + " end");
                Assert.Less(Math.Abs(s[0] - s[s.Length - 1]), 0.02f, o + " seam");
            }
        }

        [Test]
        public void Options_DifferFromEachOther()
        {
            var zcr = new float[3];
            var bright = new float[3];
            var rms = new float[3];
            for (int i = 0; i < 3; i++)
            {
                var s = SoundRecipes.MusicOption(Options[i]);
                zcr[i] = ZeroCrossingRate(s);
                bright[i] = Brightness(s);
                rms[i] = Rms(s, 0, s.Length);
            }
            for (int i = 0; i < 3; i++)
                for (int j = i + 1; j < 3; j++)
                {
                    float spread = Math.Abs(zcr[i] - zcr[j]) / Math.Max(zcr[i], zcr[j])
                        + Math.Abs(bright[i] - bright[j]) / Math.Max(bright[i], bright[j])
                        + Math.Abs(rms[i] - rms[j]) / Math.Max(rms[i], rms[j]);
                    Assert.Greater(spread, 0.15f, $"{Options[i]} and {Options[j]} sound different (zcr {zcr[i]}/{zcr[j]}, brightness {bright[i]}/{bright[j]}, rms {rms[i]}/{rms[j]})");
                }
        }

        [Test]
        public void Options_HaveASectionChange()
        {
            foreach (char o in Options)
            {
                var s = SoundRecipes.MusicOption(o);
                int half = s.Length / 2;
                var a = new float[half];
                var b = new float[half];
                Array.Copy(s, 0, a, 0, half);
                Array.Copy(s, half, b, 0, half);
                CollectionAssert.AreNotEqual(a, b, o.ToString());
                float ra = Rms(s, 0, half), rb = Rms(s, half, s.Length);
                float diff = Math.Abs(ra - rb) / Math.Max(ra, rb);
                float brightDiff = Math.Abs(Brightness(a) - Brightness(b)) / Math.Max(Brightness(a), Brightness(b));
                Assert.Greater(diff + brightDiff, 0.03f, o + " the second section sounds different from the first");
            }
        }

        [Test]
        public void StadiumPop_HasADrumFillEveryEightBars()
        {
            var s = SoundRecipes.MusicOption('A');
            int bar = SoundRecipes.MusicBarSamples('A');
            int beat = bar / 4;
            // The fill sits on the last beat of bars 7 and 15 and is busier than the same beat of the bar before it.
            foreach (int fillBar in new[] { 7, 15 })
            {
                float fill = Rms(s, fillBar * bar + 3 * beat, (fillBar + 1) * bar);
                float plain = Rms(s, (fillBar - 1) * bar + 3 * beat, fillBar * bar);
                Assert.Greater(fill, plain * 1.05f, "fill in bar " + fillBar);
            }
        }

        [Test]
        public void StadiumPop_FirstKickKeepsItsAttack_AndTheLeadIsOnlyInTheBSection()
        {
            var s = SoundRecipes.MusicOption('A');
            int bar = SoundRecipes.MusicBarSamples('A');
            float peak = 0f;
            for (int i = 0; i < Synth.SampleRate / 50; i++) peak = Math.Max(peak, Math.Abs(s[i]));
            Assert.Greater(peak, 0.25f, "the first kick of the loop is not faded in");
            // The A section (bars 1-8) has no lead: it is quieter in the 1-3 kHz-free mids than the B section, so its RMS stays lower.
            Assert.Less(Rms(s, 0, 8 * bar), Rms(s, 8 * bar, 16 * bar));
        }

        [Test]
        public void Build_Music_IsStadiumPop()
        {
            CollectionAssert.AreEqual(SoundRecipes.MusicOption('A'), SoundRecipes.Build(SoundId.Music));
            CollectionAssert.AreEqual(SoundRecipes.MusicOption('a'), SoundRecipes.MusicOption('A'), "case-insensitive");
        }

        [Test]
        public void UnknownOption_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => SoundRecipes.MusicOption('Z'));
        }

        // Writes the preview WAVs the developer listens to. Not part of the generated asset set: run it by name.
        [Test, Explicit("writes the music preview WAVs outside the repo")]
        public void WritePreviews()
        {
            string dir = Environment.GetEnvironmentVariable("BL_MUSIC_PREVIEW_DIR");
            if (string.IsNullOrEmpty(dir))
            {
                string here = AppContext.BaseDirectory;
                while (here != null && !Directory.Exists(Path.Combine(here, "Assets"))) here = Path.GetDirectoryName(here);
                dir = Path.Combine(Path.GetDirectoryName(here), "music-preview");
            }
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, "music-0-current.wav"), WavEncoder.Encode(SoundRecipes.MusicLegacy()));
            File.WriteAllBytes(Path.Combine(dir, "music-A-stadium-pop-v2.wav"), WavEncoder.Encode(SoundRecipes.MusicOption('A'))); // v1 stays for comparison
            File.WriteAllBytes(Path.Combine(dir, "music-B-funky-arcade.wav"), WavEncoder.Encode(SoundRecipes.MusicOption('B')));
            File.WriteAllBytes(Path.Combine(dir, "music-C-sunny-beach.wav"), WavEncoder.Encode(SoundRecipes.MusicOption('C')));
            TestContext.Out.WriteLine("Previews written to " + dir);
        }
    }
}
