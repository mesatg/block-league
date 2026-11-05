using System;

namespace BlockLeague.Sound
{
    /// <summary>
    /// Instrument voices for the music loops: drums, FM bells, a detuned saw stack, a breathy flute and the filters they need.
    /// Everything is deterministic (noise comes from fixed seeds) and every voice starts and ends at zero.
    /// </summary>
    public static partial class Synth
    {
        private static float Dt => 1f / SampleRate;

        /// <summary>Two cascaded one-pole low-pass filters with unity gain at low frequencies (unlike the noise filter, no make-up gain).</summary>
        public static float[] LowPass(float[] input, float hz)
        {
            var s = new float[input.Length];
            float a = 1f - (float)Math.Exp(-2.0 * Math.PI * hz / SampleRate);
            float y1 = 0f, y2 = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                y1 += a * (input[i] - y1);
                y2 += a * (y1 - y2);
                s[i] = y2;
            }
            return s;
        }

        /// <summary>High-pass made by subtracting the low-passed signal.</summary>
        public static float[] HighPass(float[] input, float hz)
        {
            var low = LowPass(input, hz);
            var s = new float[input.Length];
            for (int i = 0; i < s.Length; i++) s[i] = input[i] - low[i];
            return s;
        }

        /// <summary>tanh soft clipper: drive 1 is almost linear for small signals, higher drives squash the peaks. Output stays within +/- 1.</summary>
        public static float[] SoftClip(float[] input, float drive)
        {
            var s = new float[input.Length];
            for (int i = 0; i < s.Length; i++) s[i] = (float)Math.Tanh(input[i] * drive);
            return s;
        }

        /// <summary>Adds part into target at an offset, scaled by gain; whatever runs past the end wraps to the start (a seamless loop).</summary>
        public static void AddWrapped(float[] target, float[] part, int offset, float gain)
        {
            int n = target.Length;
            for (int i = 0; i < part.Length; i++)
                target[(offset + i) % n] += part[i] * gain;
        }

        /// <summary>Linear fade in and out over the given seconds, in place (a loop seam without a click).</summary>
        public static void FadeEnds(float[] s, float seconds)
        {
            int n = Math.Min(s.Length / 2, Samples(seconds));
            for (int i = 0; i < n; i++)
            {
                float g = i / (float)n;
                s[i] *= g;
                s[s.Length - 1 - i] *= g;
            }
        }

        private static float[] NoiseRaw(int n, uint seed)
        {
            var s = new float[n];
            uint x = seed == 0 ? 1u : seed;
            for (int i = 0; i < n; i++)
            {
                x ^= x << 13; x ^= x >> 17; x ^= x << 5;
                s[i] = (x / (float)uint.MaxValue) * 2f - 1f;
            }
            return s;
        }

        // Exponential decay with a 1.5 ms attack ramp and a short release so the sound always ends at zero.
        private static float Decay(float t, float total, float tau)
        {
            float a = Math.Min(1f, t / 0.0015f);
            float r = Math.Min(1f, Math.Max(0f, (total - t) / 0.01f));
            return a * r * (float)Math.Exp(-t / tau);
        }

        /// <summary>Kick: a sine that drops from about 160 Hz to 48 Hz in a few milliseconds, with a small click.</summary>
        public static float[] Kick(float volume = 1f, float seconds = 0.32f)
        {
            int n = Samples(seconds);
            var s = new float[n];
            double phase = 0.0;
            for (int i = 0; i < n; i++)
            {
                float t = i * Dt;
                double hz = 52.0 + 115.0 * Math.Exp(-t / 0.03);
                phase += hz / SampleRate;
                s[i] = (float)Math.Sin(2 * Math.PI * phase) * Decay(t, seconds, 0.1f) * volume;
            }
            var click = NoiseRaw(Samples(0.006f), 0xC11Cu);
            click = LowPass(click, 3500f);
            for (int i = 0; i < click.Length; i++) s[i] += click[i] * (1f - i / (float)click.Length) * 0.35f * volume;
            return s;
        }

        /// <summary>Snare: band-limited noise plus a short tuned body.</summary>
        public static float[] Snare(float volume = 1f, float seconds = 0.2f, uint seed = 0x5A4Eu)
        {
            int n = Samples(seconds);
            var noise = HighPass(LowPass(NoiseRaw(n, seed), 8000f), 1200f);
            var s = new float[n];
            double phase = 0.0;
            for (int i = 0; i < n; i++)
            {
                float t = i * Dt;
                phase += (160.0 + 70.0 * Math.Exp(-t / 0.02)) / SampleRate;
                float body = (float)Math.Sin(2 * Math.PI * phase) * Decay(t, seconds, 0.05f) * 0.6f;
                s[i] = (noise[i] * 1.6f * Decay(t, seconds, 0.055f) + body) * volume;
            }
            return s;
        }

        /// <summary>Clap: three quick noise bursts and a longer tail, filtered to the mid band.</summary>
        public static float[] Clap(float volume = 1f, uint seed = 0xC1A9u)
        {
            const float seconds = 0.2f;
            int n = Samples(seconds);
            var s = new float[n];
            float[] starts = { 0f, 0.011f, 0.022f, 0.034f };
            for (int k = 0; k < starts.Length; k++)
            {
                var burst = NoiseRaw(n, seed + (uint)k * 77u);
                int from = Samples(starts[k]);
                bool last = k == starts.Length - 1;
                float tau = last ? 0.045f : 0.007f;
                for (int i = from; i < n; i++)
                    s[i] += burst[i] * Decay((i - from) * Dt, seconds - starts[k], tau) * (last ? 0.9f : 0.6f);
            }
            s = HighPass(LowPass(s, 3800f), 900f);
            for (int i = 0; i < n; i++) s[i] *= 1.8f * volume;
            return s;
        }

        /// <summary>Hi-hat: high-passed noise; open rings longer.</summary>
        public static float[] Hat(bool open, float volume = 1f, uint seed = 0x4A7u)
        {
            float seconds = open ? 0.3f : 0.06f;
            int n = Samples(seconds);
            var noise = HighPass(NoiseRaw(n, seed), 6500f);
            var s = new float[n];
            for (int i = 0; i < n; i++) s[i] = noise[i] * 1.4f * Decay(i * Dt, seconds, open ? 0.09f : 0.013f) * volume;
            return s;
        }

        /// <summary>Crash cymbal: a long, bright noise wash.</summary>
        public static float[] Crash(float volume = 1f, float seconds = 1.4f, uint seed = 0xC2A5u)
        {
            int n = Samples(seconds);
            var noise = HighPass(NoiseRaw(n, seed), 4500f);
            var s = new float[n];
            for (int i = 0; i < n; i++) s[i] = noise[i] * Decay(i * Dt, seconds, 0.35f) * volume;
            return s;
        }

        /// <summary>Rim click: a short woody "tock" (two inharmonic partials and a noise tick).</summary>
        public static float[] Rim(float volume = 1f)
        {
            const float seconds = 0.06f;
            int n = Samples(seconds);
            var tick = HighPass(NoiseRaw(n, 0x21Au), 2500f);
            var s = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i * Dt;
                float tone = (float)(Math.Sin(2 * Math.PI * 1750 * t) * 0.6 + Math.Sin(2 * Math.PI * 1130 * t) * 0.5);
                s[i] = (tone + tick[i] * 0.4f) * Decay(t, seconds, 0.009f) * volume;
            }
            return s;
        }

        /// <summary>Shaker: a soft burst of high noise that swells quickly and fades.</summary>
        public static float[] Shaker(float volume = 1f, uint seed = 0x5AEu)
        {
            const float seconds = 0.08f;
            int n = Samples(seconds);
            var noise = HighPass(NoiseRaw(n, seed), 5500f);
            var s = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i * Dt;
                float rise = Math.Min(1f, t / 0.012f);
                float fall = (float)Math.Exp(-Math.Max(0f, t - 0.012f) / 0.022f);
                float release = Math.Min(1f, Math.Max(0f, (seconds - t) / 0.01f));
                s[i] = noise[i] * 1.4f * rise * fall * release * volume;
            }
            return s;
        }

        /// <summary>
        /// Two-operator FM note. The modulator runs at hz * ratio; its index fades faster than the carrier so the tone starts bright and
        /// settles. A ratio of 3.5 or so gives a bell, 4 a marimba-like knock.
        /// </summary>
        public static float[] FmBell(float hz, float seconds, float volume, float ratio, float index, float decay = 0.3f)
        {
            int n = Samples(seconds);
            var s = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i * Dt;
                double mod = index * Math.Exp(-t / (seconds * decay * 0.5)) * Math.Sin(2 * Math.PI * hz * ratio * t);
                s[i] = (float)Math.Sin(2 * Math.PI * hz * t + mod) * Decay(t, seconds, seconds * decay) * volume;
            }
            return s;
        }

        /// <summary>Three saws detuned by +/- cents, low-passed: the "brass-like" stack for stabs and pads.</summary>
        public static float[] SawStack(float hz, float seconds, Envelope env, float volume, float cents, float lowPassHz)
        {
            float up = (float)Math.Pow(2.0, cents / 1200.0), down = 1f / up;
            var mix = Mix(
                Tone(Wave.Saw, hz * down, hz * down, seconds, env, 1f),
                Tone(Wave.Saw, hz, hz, seconds, env, 1f),
                Tone(Wave.Saw, hz * up, hz * up, seconds, env, 1f));
            mix = LowPass(mix, lowPassHz);
            for (int i = 0; i < mix.Length; i++) mix[i] *= volume * 0.34f;
            return mix;
        }

        /// <summary>A whistly flute: sine with a soft second and third harmonic, a late vibrato and a little breath.</summary>
        public static float[] Flute(float hz, float seconds, float volume)
        {
            int n = Samples(seconds);
            var s = new float[n];
            var breath = HighPass(LowPass(NoiseRaw(n, 0xF1u), 6000f), 2500f);
            var env = new Envelope(0.045f, 0.06f, 0.85f, Math.Min(0.12f, seconds * 0.4f));
            double phase = 0.0;
            for (int i = 0; i < n; i++)
            {
                float t = i * Dt;
                double vib = 1.0 + 0.007 * Math.Min(1.0, t / 0.25) * Math.Sin(2 * Math.PI * 5.4 * t);
                phase += hz * vib / SampleRate;
                double tone = Math.Sin(2 * Math.PI * phase) + 0.28 * Math.Sin(4 * Math.PI * phase) + 0.08 * Math.Sin(6 * Math.PI * phase);
                s[i] = (float)(tone * 0.7 + breath[i] * 0.5) * EnvAt(env, t, seconds) * volume;
            }
            return s;
        }
    }
}
