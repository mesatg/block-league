using System;

namespace BlockLeague.Sound
{
    public enum Wave { Sine, Square, Triangle, Saw }

    /// <summary>Attack, Decay and Release are seconds; Sustain is a level 0..1. The release sits at the very end of the sound.</summary>
    public struct Envelope
    {
        public float Attack, Decay, Sustain, Release;

        public Envelope(float attack, float decay, float sustain, float release)
        {
            Attack = attack; Decay = decay; Sustain = sustain; Release = release;
        }

        /// <summary>Soft note: quick attack, gentle fade.</summary>
        public static Envelope Note(float release = 0.08f) => new Envelope(0.006f, 0.05f, 0.7f, release);

        /// <summary>Percussive hit: a fast attack that decays to silence.</summary>
        public static Envelope Hit(float decay) => new Envelope(0.002f, decay, 0f, 0.004f);

        /// <summary>Swell: slow attack and slow release (crowds, whooshes).</summary>
        public static Envelope Swell(float attack, float release) => new Envelope(attack, 0.02f, 1f, release);
    }

    /// <summary>Tiny deterministic synthesizer: mono float samples at 44.1 kHz, no randomness except a fixed-seed noise generator.</summary>
    public static partial class Synth
    {
        public const int SampleRate = 44100;
        private const float MinAttack = 0.002f; // never start with a click

        public static int Samples(float seconds) => Math.Max(1, (int)Math.Round(seconds * SampleRate));

        private static float EnvAt(Envelope e, float t, float total)
        {
            float attack = Math.Max(e.Attack, MinAttack);
            float level;
            if (t < attack) level = t / attack;
            else if (t < attack + e.Decay) level = 1f - (1f - e.Sustain) * ((t - attack) / Math.Max(e.Decay, 1e-6f));
            else level = e.Sustain;

            float release = Math.Max(e.Release, MinAttack);
            float left = total - t;
            if (left < release) level *= Math.Max(0f, left / release);
            return level;
        }

        /// <summary>A tone gliding from startHz to endHz (exponentially, so glides sound even).</summary>
        public static float[] Tone(Wave wave, float startHz, float endHz, float seconds, Envelope env, float volume)
        {
            int n = Samples(seconds);
            var s = new float[n];
            double phase = 0.0;
            double ratio = Math.Log(Math.Max(endHz, 1f) / Math.Max(startHz, 1f));
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                double hz = startHz * Math.Exp(ratio * i / Math.Max(1, n - 1));
                phase += hz / SampleRate;
                phase -= Math.Floor(phase);
                s[i] = Shape(wave, phase) * EnvAt(env, t, seconds) * volume;
            }
            return s;
        }

        private static float Shape(Wave wave, double p)
        {
            switch (wave)
            {
                case Wave.Square: return p < 0.5 ? 1f : -1f;
                case Wave.Triangle: return (float)(p < 0.5 ? 4 * p - 1 : 3 - 4 * p);
                case Wave.Saw: return (float)(2 * p - 1);
                default: return (float)Math.Sin(2 * Math.PI * p);
            }
        }

        /// <summary>White noise from a fixed seed, optionally low-passed (lowPassHz at or below 0 means unfiltered).</summary>
        public static float[] Noise(float seconds, Envelope env, float lowPassHz, float volume) =>
            Noise(seconds, env, lowPassHz, volume, 0x2545F491u);

        public static float[] Noise(float seconds, Envelope env, float lowPassHz, float volume, uint seed)
        {
            int n = Samples(seconds);
            var s = new float[n];
            uint x = seed == 0 ? 1u : seed;
            for (int i = 0; i < n; i++)
            {
                x ^= x << 13; x ^= x >> 17; x ^= x << 5; // xorshift32
                s[i] = (x / (float)uint.MaxValue) * 2f - 1f;
            }
            if (lowPassHz > 0f) LowPassInPlace(s, lowPassHz);
            for (int i = 0; i < n; i++)
                s[i] *= EnvAt(env, i / (float)SampleRate, seconds) * volume;
            return s;
        }

        // Two cascaded one-pole low-pass filters; the gain compensates the quieter band.
        private static void LowPassInPlace(float[] s, float hz)
        {
            float a = 1f - (float)Math.Exp(-2.0 * Math.PI * hz / SampleRate);
            float y1 = 0f, y2 = 0f;
            float gain = 1f + 3f * (1f - Math.Min(1f, hz / 8000f));
            for (int i = 0; i < s.Length; i++)
            {
                y1 += a * (s[i] - y1);
                y2 += a * (y1 - y2);
                s[i] = y2 * gain;
            }
        }

        /// <summary>Amplitude wobble at hz: the level swings between 1 and 1 - depth.</summary>
        public static float[] Tremolo(float[] input, float hz, float depth)
        {
            var s = new float[input.Length];
            for (int i = 0; i < s.Length; i++)
            {
                double m = 0.5 + 0.5 * Math.Cos(2 * Math.PI * hz * i / SampleRate);
                s[i] = input[i] * (float)(1.0 - depth * m);
            }
            return s;
        }

        /// <summary>Sums layers from sample 0; the result is as long as the longest layer.</summary>
        public static float[] Mix(params float[][] layers)
        {
            int n = 0;
            foreach (var l in layers) n = Math.Max(n, l.Length);
            var s = new float[n];
            foreach (var l in layers)
                for (int i = 0; i < l.Length; i++) s[i] += l[i];
            return s;
        }

        public static float[] Concat(params float[][] parts)
        {
            int n = 0;
            foreach (var p in parts) n += p.Length;
            var s = new float[n];
            int at = 0;
            foreach (var p in parts)
            {
                Array.Copy(p, 0, s, at, p.Length);
                at += p.Length;
            }
            return s;
        }

        /// <summary>Adds part into target starting at a sample offset (clipped to the target length).</summary>
        public static void AddAt(float[] target, float[] part, int offset)
        {
            for (int i = 0; i < part.Length && offset + i < target.Length; i++)
                target[offset + i] += part[i];
        }

        /// <summary>Scales so the loudest sample is exactly peak (a silent input stays silent).</summary>
        public static float[] Normalize(float[] input, float peak)
        {
            float max = 0f;
            foreach (var v in input) max = Math.Max(max, Math.Abs(v));
            if (max <= 1e-6f) return input;
            float g = peak / max;
            var s = new float[input.Length];
            for (int i = 0; i < s.Length; i++) s[i] = input[i] * g;
            return s;
        }
    }
}
