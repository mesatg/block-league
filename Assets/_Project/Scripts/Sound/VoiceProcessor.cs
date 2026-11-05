using System;
using System.Collections.Generic;
using BlockLeague.Core;

namespace BlockLeague.Sound
{
    /// <summary>Decodes PCM and float WAV files to mono floats (16/24/32-bit integer, 8-bit unsigned, 32-bit float; any channel count is averaged).</summary>
    public static class WavDecoder
    {
        /// <summary>Throws <see cref="FormatException"/> when the bytes are not a WAV file this decoder understands.</summary>
        public static float[] Decode(byte[] d, out int sampleRate)
        {
            if (d == null || d.Length < 12 || Tag(d, 0) != "RIFF" || Tag(d, 8) != "WAVE")
                throw new FormatException("not a RIFF/WAVE file");

            int format = 0, channels = 0, bits = 0, dataAt = -1, dataLen = 0;
            sampleRate = 0;
            int pos = 12;
            while (pos + 8 <= d.Length)
            {
                string id = Tag(d, pos);
                long size = (uint)I32(d, pos + 4);
                int body = pos + 8;
                if (id == "fmt " && body + 16 <= d.Length)
                {
                    format = U16(d, body);
                    channels = U16(d, body + 2);
                    sampleRate = I32(d, body + 4);
                    bits = U16(d, body + 14);
                    if (format == 0xFFFE && size >= 26 && body + 26 <= d.Length) format = U16(d, body + 24); // extensible: the sub-format
                }
                else if (id == "data")
                {
                    dataAt = body;
                    dataLen = (int)Math.Min(size, d.Length - body);
                    break;
                }
                long next = body + size + (size & 1);
                if (next > d.Length) break;
                pos = (int)next;
            }

            if (format == 0 || dataAt < 0) throw new FormatException("missing fmt or data chunk");
            if (channels < 1 || sampleRate < 1000) throw new FormatException("bad channel count or sample rate");
            bool isFloat = format == 3;
            if (format != 1 && !isFloat) throw new FormatException("compressed WAV (format " + format + "), convert to PCM");
            if (!(isFloat ? bits == 32 : bits == 8 || bits == 16 || bits == 24 || bits == 32))
                throw new FormatException(bits + "-bit WAV is not supported");

            int bytes = bits / 8;
            int frames = dataLen / (bytes * channels);
            var mono = new float[frames];
            for (int i = 0; i < frames; i++)
            {
                float sum = 0f;
                for (int c = 0; c < channels; c++)
                    sum += Sample(d, dataAt + (i * channels + c) * bytes, bits, isFloat);
                mono[i] = sum / channels;
            }
            return mono;
        }

        private static float Sample(byte[] d, int at, int bits, bool isFloat)
        {
            switch (bits)
            {
                case 8: return (d[at] - 128) / 128f;
                case 16: return (short)(d[at] | (d[at + 1] << 8)) / 32768f;
                case 24:
                {
                    int v = d[at] | (d[at + 1] << 8) | (d[at + 2] << 16);
                    if ((v & 0x800000) != 0) v |= unchecked((int)0xFF000000);
                    return v / 8388608f;
                }
                default:
                    return isFloat ? BitConverter.ToSingle(d, at) : I32(d, at) / 2147483648f;
            }
        }

        private static string Tag(byte[] d, int at) => new string(new[] { (char)d[at], (char)d[at + 1], (char)d[at + 2], (char)d[at + 3] });
        private static int U16(byte[] d, int at) => d[at] | (d[at + 1] << 8);
        private static int I32(byte[] d, int at) => d[at] | (d[at + 1] << 8) | (d[at + 2] << 16) | (d[at + 3] << 24);
    }

    /// <summary>
    /// Cleans a spoken recording for the game: mono, 44.1 kHz, silence trimmed, a light stadium reverb, soft edges and a fixed peak.
    /// Deterministic: the same bytes in give the same samples out.
    /// </summary>
    public static class VoiceProcessor
    {
        public const float TargetPeak = 0.8f;
        public const float SilenceDb = -45f;
        public const float PadSeconds = 0.02f;
        public const float FadeSeconds = 0.01f;
        public const float ReverbWet = 0.18f;
        public const float ReverbTailSeconds = 0.6f;

        /// <summary>Decode, resample, trim, reverb, fade and normalise. Throws <see cref="FormatException"/> for a bad or silent file.</summary>
        public static float[] Process(byte[] wav)
        {
            var mono = WavDecoder.Decode(wav, out int rate);
            mono = Resample(mono, rate, Synth.SampleRate);
            mono = TrimSilence(mono, Synth.SampleRate);
            if (mono.Length == 0) throw new FormatException("the recording is silent");
            var wet = AddReverb(mono, Synth.SampleRate);
            Synth.FadeEnds(wet, FadeSeconds);
            return Synth.Normalize(wet, TargetPeak);
        }

        /// <summary>Linear-interpolation resample; the same rate returns the input.</summary>
        public static float[] Resample(float[] input, int fromRate, int toRate)
        {
            if (fromRate == toRate || input.Length == 0) return input;
            int n = Math.Max(1, (int)Math.Round(input.Length * (double)toRate / fromRate));
            var s = new float[n];
            double step = (double)fromRate / toRate;
            for (int i = 0; i < n; i++)
            {
                double pos = i * step;
                int i0 = (int)pos;
                double frac = pos - i0;
                float a = input[Math.Min(i0, input.Length - 1)];
                float b = input[Math.Min(i0 + 1, input.Length - 1)];
                s[i] = (float)(a + (b - a) * frac);
            }
            return s;
        }

        /// <summary>Cuts the quiet start and end (below about -45 dBFS) and keeps a 20 ms pad on each side. An all-quiet input gives an empty array.</summary>
        public static float[] TrimSilence(float[] input, int sampleRate)
        {
            float threshold = (float)Math.Pow(10.0, SilenceDb / 20.0);
            int first = -1, last = -1;
            for (int i = 0; i < input.Length; i++)
            {
                if (Math.Abs(input[i]) <= threshold) continue;
                if (first < 0) first = i;
                last = i;
            }
            if (first < 0) return new float[0];
            int pad = (int)Math.Round(PadSeconds * sampleRate);
            int from = Math.Max(0, first - pad);
            int to = Math.Min(input.Length, last + 1 + pad);
            var s = new float[to - from];
            Array.Copy(input, from, s, 0, s.Length);
            return s;
        }

        /// <summary>
        /// A small Schroeder reverb: four feedback combs into two all-passes, mixed in at 0.18. The result is 0.6 s longer than the input and
        /// the tail fades to silence by its end.
        /// </summary>
        public static float[] AddReverb(float[] dry, int sampleRate)
        {
            int tail = (int)Math.Round(ReverbTailSeconds * sampleRate);
            int n = dry.Length + tail;
            double[] combMs = { 29.7, 37.1, 41.1, 43.7 };
            var sum = new float[n];
            foreach (double ms in combMs)
            {
                int d = (int)Math.Round(ms / 1000.0 * sampleRate);
                var buf = new float[d];
                int at = 0;
                float lowpass = 0f;
                for (int i = 0; i < n; i++)
                {
                    float x = i < dry.Length ? dry[i] : 0f;
                    float delayed = buf[at];
                    lowpass += 0.45f * (delayed - lowpass); // a little damping: the tail darkens as it fades
                    float y = x + 0.8f * lowpass;
                    buf[at] = y;
                    at = (at + 1) % d;
                    sum[i] += y * 0.25f;
                }
            }
            sum = AllPass(sum, (int)Math.Round(0.005 * sampleRate), 0.7f);
            sum = AllPass(sum, (int)Math.Round(0.0017 * sampleRate), 0.7f);

            var s = new float[n];
            for (int i = 0; i < n; i++) s[i] = (i < dry.Length ? dry[i] : 0f) + ReverbWet * sum[i];

            // The tail ends in silence: fade the last 0.25 s.
            int fade = Math.Min(tail, (int)Math.Round(0.25 * sampleRate));
            for (int i = 0; i < fade; i++)
                s[n - 1 - i] *= i / (float)fade;
            return s;
        }

        private static float[] AllPass(float[] input, int delay, float gain)
        {
            var s = new float[input.Length];
            var buf = new float[delay];
            int at = 0;
            for (int i = 0; i < input.Length; i++)
            {
                float delayed = buf[at];
                float v = input[i] + gain * delayed;
                buf[at] = v;
                s[i] = delayed - gain * v;
                at = (at + 1) % delay;
            }
            return s;
        }
    }

    /// <summary>The announcer words: file names, sound ids and the take-picking rules of the voice importer.</summary>
    public static class VoiceCatalog
    {
        /// <summary>File names (without extension) in sound-id order: <c>VoiceGoal</c> first.</summary>
        public static readonly IReadOnlyList<string> Names = new[]
        {
            "goal", "swish", "ace", "spike", "home_run", "perfect", "clean_sheet", "nice_play", "great_shot", "unstoppable", "new_best",
        };

        private static readonly string[] AudioExtensions = { ".mp3", ".m4a", ".ogg", ".aac", ".flac", ".wma", ".aif", ".aiff", ".opus" };

        public static SoundId IdOf(string name)
        {
            for (int i = 0; i < Names.Count; i++)
                if (Names[i] == name) return (SoundId)((int)SoundId.VoiceGoal + i);
            throw new ArgumentOutOfRangeException(nameof(name), name, "not an announcer word");
        }

        /// <summary>
        /// The recording to use for a word: <c>name_best.wav</c> if present, else <c>name.wav</c>, else the lowest <c>name_N.wav</c>.
        /// Case-insensitive; null when there is none.
        /// </summary>
        public static string PickTake(string name, IEnumerable<string> fileNames)
        {
            string best = null, plain = null, numbered = null;
            int number = int.MaxValue;
            foreach (var file in fileNames)
            {
                string lower = file.ToLowerInvariant();
                if (!lower.EndsWith(".wav")) continue;
                string stem = lower.Substring(0, lower.Length - 4);
                if (stem == name) plain = plain ?? file;
                else if (stem == name + "_best") best = best ?? file;
                else if (stem.StartsWith(name + "_") && int.TryParse(stem.Substring(name.Length + 1), out int n) && n >= 0 && n < number)
                {
                    number = n;
                    numbered = file;
                }
            }
            return best ?? plain ?? numbered;
        }

        /// <summary>Recordings of a known word in a format the importer cannot read (mp3, m4a, ...): they need converting to WAV.</summary>
        public static IReadOnlyList<string> NonWavTakes(IEnumerable<string> fileNames)
        {
            var result = new List<string>();
            foreach (var file in fileNames)
            {
                string lower = file.ToLowerInvariant();
                string ext = Array.Find(AudioExtensions, e => lower.EndsWith(e));
                if (ext == null) continue;
                string stem = lower.Substring(0, lower.Length - ext.Length);
                foreach (var name in Names)
                {
                    if (stem == name || stem == name + "_best" || (stem.StartsWith(name + "_") && int.TryParse(stem.Substring(name.Length + 1), out _)))
                    {
                        result.Add(file);
                        break;
                    }
                }
            }
            return result;
        }
    }
}
