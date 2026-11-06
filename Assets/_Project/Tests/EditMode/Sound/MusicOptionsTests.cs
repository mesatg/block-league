using System;
using System.IO;
using BlockLeague.Core;
using NUnit.Framework;

namespace BlockLeague.Sound.Tests
{
    public class MusicOptionsTests
    {
        static readonly char[] Options = { 'A', 'B', 'C', 'D' };
        static readonly char[] AllOptions = { 'A', 'B', 'C', 'D', 'E' };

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
        [TestCase('D', 120)]
        [TestCase('E', 106)]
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
            foreach (char o in AllOptions)
                CollectionAssert.AreEqual(WavEncoder.Encode(SoundRecipes.MusicOption(o)), WavEncoder.Encode(SoundRecipes.MusicOption(o)), o.ToString());
        }

        [Test]
        public void Options_LoopWithoutAClick()
        {
            foreach (char o in AllOptions)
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
            var zcr = new float[5];
            var bright = new float[5];
            var rms = new float[5];
            for (int i = 0; i < 5; i++)
            {
                var s = SoundRecipes.MusicOption(AllOptions[i]);
                zcr[i] = ZeroCrossingRate(s);
                bright[i] = Brightness(s);
                rms[i] = Rms(s, 0, s.Length);
            }
            for (int i = 0; i < 5; i++)
                for (int j = i + 1; j < 5; j++)
                {
                    float spread = Math.Abs(zcr[i] - zcr[j]) / Math.Max(zcr[i], zcr[j])
                        + Math.Abs(bright[i] - bright[j]) / Math.Max(bright[i], bright[j])
                        + Math.Abs(rms[i] - rms[j]) / Math.Max(rms[i], rms[j]);
                    Assert.Greater(spread, 0.15f, $"{AllOptions[i]} and {AllOptions[j]} sound different (zcr {zcr[i]}/{zcr[j]}, brightness {bright[i]}/{bright[j]}, rms {rms[i]}/{rms[j]})");
                }
        }

        [Test]
        public void Options_HaveASectionChange()
        {
            foreach (char o in AllOptions)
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
        public void Build_Music_IsStadiumAnthem()
        {
            CollectionAssert.AreEqual(SoundRecipes.MusicOption('D'), SoundRecipes.Build(SoundId.Music));
            CollectionAssert.AreEqual(SoundRecipes.MusicOption('a'), SoundRecipes.MusicOption('A'), "case-insensitive");
        }

        [Test]
        public void StadiumAnthem_BuildsFromIntroThroughMainToChorus()
        {
            var s = SoundRecipes.MusicOption('D');
            int bar = SoundRecipes.MusicBarSamples('D');
            float intro = Rms(s, 0, 4 * bar), main = Rms(s, 4 * bar, 12 * bar), chorus = Rms(s, 12 * bar, 16 * bar);
            Assert.Less(intro, main, "the intro is quieter than the main section");
            Assert.Less(main, chorus, "the chorus is the loudest");
            // The roar on the chorus downbeat is louder than the same stretch before it.
            Assert.Greater(Rms(s, 12 * bar, 12 * bar + bar / 2), Rms(s, 11 * bar - bar / 2, 11 * bar) * 1.1f);
        }

        [Test]
        public void StadiumAnthem_KeepsTheLowsTamed_ForPhoneSpeakers()
        {
            var s = SoundRecipes.MusicOption('D');
            Assert.Less(BandShares(s)[0], 0.45, "under 150 Hz is a minor share of the energy");
        }

        // Energy shares {below 150 Hz, above 6 kHz} from a radix-2 FFT over consecutive 16384-sample blocks.
        static double[] BandShares(float[] s)
        {
            const int n = 16384;
            var re = new double[n];
            var im = new double[n];
            double all = 0, lo = 0, hi = 0;
            for (int start = 0; start + n <= s.Length; start += n)
            {
                for (int i = 0; i < n; i++)
                {
                    re[i] = s[start + i] * (0.5 - 0.5 * Math.Cos(2 * Math.PI * i / n));
                    im[i] = 0;
                }
                Fft(re, im);
                for (int k = 1; k < n / 2; k++)
                {
                    double p = re[k] * re[k] + im[k] * im[k];
                    double hz = k * (double)Synth.SampleRate / n;
                    all += p;
                    if (hz < 150) lo += p;
                    if (hz > 6000) hi += p;
                }
            }
            return new[] { lo / all, hi / all };
        }

        static void Fft(double[] re, double[] im)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i < j) { double t = re[i]; re[i] = re[j]; re[j] = t; t = im[i]; im[i] = im[j]; im[j] = t; }
            }
            for (int len = 2; len <= n; len <<= 1)
            {
                double ang = -2 * Math.PI / len;
                double wr = Math.Cos(ang), wi = Math.Sin(ang);
                for (int i = 0; i < n; i += len)
                {
                    double cr = 1, ci = 0;
                    for (int k = 0; k < len / 2; k++)
                    {
                        int u = i + k, v = i + k + len / 2;
                        double xr = re[v] * cr - im[v] * ci, xi = re[v] * ci + im[v] * cr;
                        re[v] = re[u] - xr; im[v] = im[u] - xi;
                        re[u] += xr; im[u] += xi;
                        double nr = cr * wr - ci * wi;
                        ci = cr * wi + ci * wr;
                        cr = nr;
                    }
                }
            }
        }

        [Test]
        public void WarmUpGroove_IsSofterThanStadiumAnthem()
        {
            var d = SoundRecipes.MusicOption('D');
            var e = SoundRecipes.MusicOption('E');
            float rd = Rms(d, 0, d.Length), re = Rms(e, 0, e.Length);
            Assert.LessOrEqual(re, 0.8f * rd, $"E rms {re} vs D rms {rd}");
            Assert.Greater(re, 0.03f, "still audible");
            var bd = BandShares(d);
            var be = BandShares(e);
            Assert.Less(be[1], bd[1], $"less energy above 6 kHz than D ({be[1]} vs {bd[1]})");
            Assert.LessOrEqual(be[0], 0.35, "the low end is tamed (share under 150 Hz)");
            float peak = 0f;
            foreach (var v in e) peak = Math.Max(peak, Math.Abs(v));
            Assert.That(peak, Is.InRange(0.25f, 0.5001f));
        }

        [Test]
        public void WarmUpGroove_NoBarIsSilent_AndHasNoRoar()
        {
            var e = SoundRecipes.MusicOption('E');
            int bar = SoundRecipes.MusicBarSamples('E');
            float quietest = 1f, loudest = 0f;
            for (int b = 0; b < 16; b++)
            {
                float r = Rms(e, b * bar, (b + 1) * bar);
                quietest = Math.Min(quietest, r);
                loudest = Math.Max(loudest, r);
            }
            Assert.Greater(quietest, 0.015f);
            Assert.Less(loudest / quietest, 2.5f, "an even bed: no section jumps out");
        }

        [Test]
        public void Build_MusicGame_IsWarmUpGroove()
        {
            CollectionAssert.AreEqual(SoundRecipes.MusicOption('E'), SoundRecipes.Build(SoundId.MusicGame));
            Assert.IsFalse(SoundRecipes.IsVoice(SoundId.MusicGame));
            CollectionAssert.Contains(SoundRecipes.All, SoundId.MusicGame);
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
            File.WriteAllBytes(Path.Combine(dir, "music-D-stadium-anthem.wav"), WavEncoder.Encode(SoundRecipes.MusicOption('D')));
            File.WriteAllBytes(Path.Combine(dir, "music-E-warmup-groove.wav"), WavEncoder.Encode(SoundRecipes.MusicOption('E')));
            TestContext.Out.WriteLine("Previews written to " + dir);
        }
    }
}
