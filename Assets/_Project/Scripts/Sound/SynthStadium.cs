using System;

namespace BlockLeague.Sound
{
    /// <summary>Stadium voices for the Stadium Anthem loop: drumline, stomps, a crowd of hands, crowd noise, organ and brass.</summary>
    public static partial class Synth
    {
        /// <summary>Marching bass drum: a short, round thump with a beater click, kept above the deepest lows so it carries on phone speakers.</summary>
        public static float[] MarchBass(float volume = 1f)
        {
            const float seconds = 0.24f;
            int n = Samples(seconds);
            var s = new float[n];
            double phase = 0.0;
            for (int i = 0; i < n; i++)
            {
                float t = i * Dt;
                phase += (82.0 + 70.0 * Math.Exp(-t / 0.018)) / SampleRate;
                s[i] = (float)Math.Sin(2 * Math.PI * phase) * Decay(t, seconds, 0.065f) * volume;
            }
            var click = LowPass(NoiseRaw(Samples(0.012f), 0xBD1u), 2800f);
            for (int i = 0; i < click.Length; i++) s[i] += click[i] * (1f - i / (float)click.Length) * 0.5f * volume;
            return s;
        }

        /// <summary>Tom: a tuned thud that drops a little in pitch.</summary>
        public static float[] Tom(float hz, float volume = 1f)
        {
            const float seconds = 0.3f;
            int n = Samples(seconds);
            var s = new float[n];
            double phase = 0.0;
            for (int i = 0; i < n; i++)
            {
                float t = i * Dt;
                phase += hz * (1.0 + 0.3 * Math.Exp(-t / 0.03)) / SampleRate;
                s[i] = (float)(Math.Sin(2 * Math.PI * phase) + 0.25 * Math.Sin(4 * Math.PI * phase)) * Decay(t, seconds, 0.09f) * volume;
            }
            var tick = HighPass(NoiseRaw(Samples(0.008f), 0x70Au), 1500f);
            for (int i = 0; i < tick.Length; i++) s[i] += tick[i] * (1f - i / (float)tick.Length) * 0.3f * volume;
            return s;
        }

        /// <summary>A stomp on wooden bleachers: a dull thud with a boomy knock.</summary>
        public static float[] Stomp(float volume = 1f)
        {
            const float seconds = 0.2f;
            int n = Samples(seconds);
            var thud = LowPass(NoiseRaw(n, 0x570u), 900f);
            var s = new float[n];
            double phase = 0.0;
            for (int i = 0; i < n; i++)
            {
                float t = i * Dt;
                phase += (150.0 + 60.0 * Math.Exp(-t / 0.03)) / SampleRate;
                s[i] = ((float)Math.Sin(2 * Math.PI * phase) * 0.6f * Decay(t, seconds, 0.05f) + thud[i] * 1.3f * Decay(t, seconds, 0.035f)) * volume;
            }
            return s;
        }

        /// <summary>A crowd clapping: seven hands (or fewer) a few milliseconds apart, each band-passed differently, plus a diffuse tail.</summary>
        public static float[] CrowdClap(float volume = 1f, uint seed = 0xC40u, int hands = 7)
        {
            const float seconds = 0.26f;
            int n = Samples(seconds);
            var s = new float[n];
            float[] offsets = { 0f, 0.004f, 0.009f, 0.013f, 0.019f, 0.025f, 0.032f };
            for (int k = 0; k < Math.Min(hands, offsets.Length); k++)
            {
                var burst = NoiseRaw(Samples(0.04f), seed + (uint)k * 131u);
                burst = HighPass(LowPass(burst, 2800f + (k % 4) * 450f), 650f + (k % 3) * 260f);
                int from = Samples(offsets[k]);
                for (int i = 0; i < burst.Length && from + i < n; i++)
                    s[from + i] += burst[i] * 2.2f * Decay(i * Dt, 0.04f, 0.007f) * (0.7f + 0.05f * k);
            }
            var tail = HighPass(LowPass(NoiseRaw(n, seed + 999u), 3600f), 900f);
            int rise = Samples(0.03f);
            for (int i = 0; i < n; i++) s[i] += tail[i] * 1.2f * Decay(i * Dt, seconds, 0.06f) * (i < rise ? i / (float)rise : 1f);
            for (int i = 0; i < n; i++) s[i] *= 0.45f * volume;
            return s;
        }

        /// <summary>Pink-ish noise between about 250 Hz and 3 kHz, slowly breathing: the stadium crowd. Level holds one value per bar and is interpolated.</summary>
        public static float[] CrowdBed(float seconds, float[] level, uint seed = 0xC20Du)
        {
            int n = Samples(seconds);
            var a = LowPass(NoiseRaw(n, seed), 4500f);
            var b = LowPass(NoiseRaw(n, seed + 7u), 900f);
            var s = new float[n];
            for (int i = 0; i < n; i++) s[i] = a[i] + 1.1f * b[i];
            s = HighPass(LowPass(s, 3200f), 250f);
            for (int i = 0; i < n; i++)
            {
                float t = i * Dt;
                float pos = (t / seconds) * level.Length - 0.5f;
                int k = Math.Max(0, Math.Min(level.Length - 1, (int)Math.Floor(pos)));
                int k2 = Math.Min(level.Length - 1, k + 1);
                float f = Math.Max(0f, Math.Min(1f, pos - k));
                float lv = level[k] + (level[k2] - level[k]) * f;
                float breathe = 1f - 0.28f * (0.5f + 0.5f * (float)Math.Sin(2 * Math.PI * 0.31 * t))
                                   - 0.2f * (0.5f + 0.5f * (float)Math.Sin(2 * Math.PI * 0.13 * t + 1.3));
                s[i] *= lv * breathe;
            }
            return s;
        }

        /// <summary>A crowd roar or swell: band-passed noise that rises over attack seconds and falls with time constant fall.</summary>
        public static float[] Roar(float seconds, float volume, float attack, float fall, uint seed = 0x20A2u)
        {
            int n = Samples(seconds);
            var low = LowPass(NoiseRaw(n, seed), 1200f);
            var hi = LowPass(NoiseRaw(n, seed + 3u), 4000f);
            var mix = new float[n];
            for (int i = 0; i < n; i++) mix[i] = low[i] + 0.6f * hi[i];
            mix = HighPass(mix, 280f);
            for (int i = 0; i < n; i++)
            {
                float t = i * Dt;
                float env = t < attack ? (t / attack) * (t / attack) : (float)Math.Exp(-(t - attack) / fall);
                float release = Math.Min(1f, Math.Max(0f, (seconds - t) / 0.03f));
                float wobble = 1f - 0.2f * (0.5f + 0.5f * (float)Math.Sin(2 * Math.PI * 6.5 * t));
                mix[i] *= env * release * wobble * volume;
            }
            return mix;
        }

        /// <summary>A crowd "whoa": noise through two formant-like band-pass filters sweeping up from about 500 to 900 Hz. Texture, not speech.</summary>
        public static float[] Whoa(float seconds, float volume, uint seed = 0x40Au)
        {
            int n = Samples(seconds);
            var noise = NoiseRaw(n, seed);
            var s = new float[n];
            float low1 = 0f, band1 = 0f, low2 = 0f, band2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i * Dt;
                float x = t / seconds;
                float fc = 500f + 400f * (float)Math.Sin(Math.PI * 0.5 * Math.Min(1f, x * 1.3f));
                float f1 = 2f * (float)Math.Sin(Math.PI * fc / SampleRate);
                float f2 = 2f * (float)Math.Sin(Math.PI * fc * 2.6f / SampleRate);
                const float q = 0.22f;
                low1 += f1 * band1; band1 += f1 * (noise[i] - low1 - q * band1);
                low2 += f2 * band2; band2 += f2 * (noise[i] - low2 - q * band2);
                float env = (float)Math.Pow(Math.Sin(Math.PI * Math.Min(1f, x)), 1.4);
                s[i] = (band1 + 0.5f * band2) * 1.6f * env * volume;
            }
            return s;
        }

        /// <summary>Stadium organ: additive sine drawbars (1, 2, 3, 4, 6, 8) with a Leslie-like vibrato and tremolo.</summary>
        public static float[] Organ(float hz, float seconds, float volume)
        {
            float[] harmonics = { 1f, 2f, 3f, 4f, 6f, 8f };
            float[] weights = { 1f, 0.8f, 0.5f, 0.35f, 0.22f, 0.12f };
            float total = 0f;
            foreach (var w in weights) total += w;
            int n = Samples(seconds);
            var s = new float[n];
            var env = new Envelope(0.012f, 0.05f, 0.85f, Math.Min(0.05f, seconds * 0.3f));
            double phase = 0.0;
            for (int i = 0; i < n; i++)
            {
                float t = i * Dt;
                phase += hz * (1.0 + 0.0035 * Math.Sin(2 * Math.PI * 6.2 * t)) / SampleRate;
                double sum = 0.0;
                for (int k = 0; k < harmonics.Length; k++) sum += weights[k] * Math.Sin(2 * Math.PI * harmonics[k] * phase);
                float trem = 1f - 0.12f * (0.5f + 0.5f * (float)Math.Sin(2 * Math.PI * 6.2 * t));
                s[i] = (float)(sum / total) * EnvAt(env, t, seconds) * trem * volume;
            }
            return s;
        }

        /// <summary>A short brass hit: three detuned saws scooping up into the note, low-passed, with a fast attack.</summary>
        public static float[] Brass(float hz, float seconds, float volume)
        {
            var env = new Envelope(0.006f, 0.07f, 0.55f, Math.Min(0.04f, seconds * 0.3f));
            float[] detune = { 0.996f, 1f, 1.004f };
            var mix = new float[Samples(seconds)];
            foreach (var d in detune)
            {
                var saw = Tone(Wave.Saw, hz * d * 0.94f, hz * d, seconds, env, 1f);
                for (int i = 0; i < mix.Length; i++) mix[i] += saw[i];
            }
            mix = LowPass(mix, 2600f);
            for (int i = 0; i < mix.Length; i++) mix[i] *= volume * 0.34f;
            return mix;
        }
    }
}
