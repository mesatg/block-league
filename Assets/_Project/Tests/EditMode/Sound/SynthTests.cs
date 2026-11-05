using System;
using BlockLeague.Core;
using NUnit.Framework;

namespace BlockLeague.Sound.Tests
{
    public class SynthTests
    {
        static readonly Envelope Soft = new Envelope { Attack = 0.01f, Decay = 0.05f, Sustain = 0.8f, Release = 0.05f };

        static int ZeroCrossings(float[] s, int from, int to)
        {
            int n = 0;
            for (int i = from + 1; i < to; i++)
                if ((s[i - 1] < 0f) != (s[i] < 0f)) n++;
            return n;
        }

        static float EstimateHz(float[] s)
        {
            // Skip the attack, look at a 0.1 s window.
            int from = (int)(0.03f * Synth.SampleRate);
            int to = Math.Min(s.Length, from + (int)(0.1f * Synth.SampleRate));
            return ZeroCrossings(s, from, to) / 2f / ((to - from) / (float)Synth.SampleRate);
        }

        [Test]
        public void Wav_HeaderAndLength()
        {
            var bytes = WavEncoder.Encode(new float[100]);
            Assert.AreEqual(44 + 200, bytes.Length);
            Assert.AreEqual("RIFF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
            Assert.AreEqual(bytes.Length - 8, BitConverter.ToInt32(bytes, 4));
            Assert.AreEqual("WAVE", System.Text.Encoding.ASCII.GetString(bytes, 8, 4));
            Assert.AreEqual("fmt ", System.Text.Encoding.ASCII.GetString(bytes, 12, 4));
            Assert.AreEqual(16, BitConverter.ToInt32(bytes, 16));
            Assert.AreEqual(1, BitConverter.ToInt16(bytes, 20), "PCM");
            Assert.AreEqual(1, BitConverter.ToInt16(bytes, 22), "mono");
            Assert.AreEqual(44100, BitConverter.ToInt32(bytes, 24));
            Assert.AreEqual(44100 * 2, BitConverter.ToInt32(bytes, 28));
            Assert.AreEqual(2, BitConverter.ToInt16(bytes, 32));
            Assert.AreEqual(16, BitConverter.ToInt16(bytes, 34));
            Assert.AreEqual("data", System.Text.Encoding.ASCII.GetString(bytes, 36, 4));
            Assert.AreEqual(200, BitConverter.ToInt32(bytes, 40));
        }

        [Test]
        public void Wav_ClampsOutOfRange()
        {
            var bytes = WavEncoder.Encode(new[] { 5f, -5f, 0.5f });
            Assert.AreEqual(32767, BitConverter.ToInt16(bytes, 44));
            Assert.AreEqual(-32767, BitConverter.ToInt16(bytes, 46));
            Assert.AreEqual(16384, BitConverter.ToInt16(bytes, 48), 1);
        }

        [Test]
        public void Tone_RisesWhenEndHzHigher()
        {
            var s = Synth.Tone(Wave.Sine, 300f, 1200f, 0.5f, Soft, 0.5f);
            int half = s.Length / 2;
            Assert.Greater(ZeroCrossings(s, half, s.Length - 1), ZeroCrossings(s, 0, half));
        }

        [Test]
        public void Envelope_StartsAndEndsSilent()
        {
            foreach (Wave w in Enum.GetValues(typeof(Wave)))
            {
                var s = Synth.Tone(w, 440f, 440f, 0.3f, Soft, 0.8f);
                Assert.AreEqual(0.3f * Synth.SampleRate, s.Length, 1);
                Assert.AreEqual(0f, s[0], 0.001f, w.ToString());
                Assert.AreEqual(0f, s[s.Length - 1], 0.01f, w.ToString());
            }
            var n = Synth.Noise(0.2f, Soft, 4000f, 0.8f);
            Assert.AreEqual(0f, n[0], 0.001f);
            Assert.AreEqual(0f, n[n.Length - 1], 0.01f);
        }

        [Test]
        public void Mix_AndConcat_Lengths()
        {
            var a = new float[10];
            var b = new float[4];
            Assert.AreEqual(10, Synth.Mix(a, b).Length);
            Assert.AreEqual(14, Synth.Concat(a, b).Length);
        }

        [Test]
        public void Recipes_CoverEverySoundId()
        {
            foreach (SoundId id in Enum.GetValues(typeof(SoundId)))
            {
                if (SoundRecipes.IsVoice(id))
                {
                    CollectionAssert.DoesNotContain(SoundRecipes.All, id, id + " is recorded, not synthesized");
                    continue;
                }
                CollectionAssert.Contains(SoundRecipes.All, id);
                var s = SoundRecipes.Build(id);
                Assert.Greater(s.Length, 0, id.ToString());
                float peak = 0f;
                foreach (var v in s) peak = Math.Max(peak, Math.Abs(v));
                Assert.Greater(peak, 0.1f, id + " is audible");
                Assert.LessOrEqual(peak, 0.75f, id + " keeps headroom");
            }
            Assert.AreEqual(Enum.GetValues(typeof(SoundId)).Length - (SoundId.VoiceNewBest - SoundId.VoiceGoal + 1), SoundRecipes.All.Count);
            Assert.IsTrue(SoundRecipes.IsVoice(SoundId.VoiceNewBest));
            Assert.IsFalse(SoundRecipes.IsVoice(SoundId.Music));
        }

        [Test]
        public void Recipes_AreDeterministic()
        {
            foreach (var id in SoundRecipes.All)
                CollectionAssert.AreEqual(WavEncoder.Encode(SoundRecipes.Build(id)), WavEncoder.Encode(SoundRecipes.Build(id)), id.ToString());
            for (int step = 1; step <= 8; step++)
                CollectionAssert.AreEqual(SoundRecipes.ComboNote(step), SoundRecipes.ComboNote(step));
        }

        [Test]
        public void ClearSounds_RiseInPitch()
        {
            float last = 0f;
            foreach (var id in new[] { SoundId.Clear1, SoundId.Clear2, SoundId.Clear3, SoundId.Clear4 })
            {
                float hz = EstimateHz(SoundRecipes.Build(id));
                Assert.Greater(hz, last, id.ToString());
                last = hz;
            }
        }

        [Test]
        public void ComboNotes_RiseInPitch()
        {
            float last = 0f;
            for (int step = 1; step <= 8; step++)
            {
                float hz = EstimateHz(SoundRecipes.ComboNote(step));
                Assert.Greater(hz, last, "step " + step);
                last = hz;
            }
            CollectionAssert.AreEqual(SoundRecipes.ComboNote(1), SoundRecipes.ComboNote(0), "clamped low");
            CollectionAssert.AreEqual(SoundRecipes.ComboNote(8), SoundRecipes.ComboNote(20), "clamped high");
        }

        [Test]
        public void LegacyMusic_IsWholeBarsAndLoopsWithoutClick()
        {
            var s = SoundRecipes.MusicLegacy();
            int bar = SoundRecipes.LegacyMusicBarSamples;
            Assert.AreEqual(0, s.Length % bar);
            Assert.AreEqual(8, s.Length / bar);
            Assert.AreEqual(0f, s[0], 0.005f);
            Assert.AreEqual(0f, s[s.Length - 1], 0.005f);
        }
    }
}
