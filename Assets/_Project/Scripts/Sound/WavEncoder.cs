using System;

namespace BlockLeague.Sound
{
    /// <summary>Encodes mono float samples as a RIFF/WAVE PCM 16-bit file.</summary>
    public static class WavEncoder
    {
        public static byte[] Encode(float[] samples, int sampleRate = 44100)
        {
            int dataBytes = samples.Length * 2;
            var b = new byte[44 + dataBytes];
            Ascii(b, 0, "RIFF");
            Int32(b, 4, 36 + dataBytes);
            Ascii(b, 8, "WAVE");
            Ascii(b, 12, "fmt ");
            Int32(b, 16, 16);
            Int16(b, 20, 1);            // PCM
            Int16(b, 22, 1);            // mono
            Int32(b, 24, sampleRate);
            Int32(b, 28, sampleRate * 2);
            Int16(b, 32, 2);            // block align
            Int16(b, 34, 16);           // bits per sample
            Ascii(b, 36, "data");
            Int32(b, 40, dataBytes);
            for (int i = 0; i < samples.Length; i++)
            {
                float v = Math.Max(-1f, Math.Min(1f, samples[i]));
                Int16(b, 44 + i * 2, (short)Math.Round(v * 32767f, MidpointRounding.AwayFromZero));
            }
            return b;
        }

        private static void Ascii(byte[] b, int at, string s)
        {
            for (int i = 0; i < s.Length; i++) b[at + i] = (byte)s[i];
        }

        private static void Int32(byte[] b, int at, int v)
        {
            b[at] = (byte)v; b[at + 1] = (byte)(v >> 8); b[at + 2] = (byte)(v >> 16); b[at + 3] = (byte)(v >> 24);
        }

        private static void Int16(byte[] b, int at, short v)
        {
            b[at] = (byte)v; b[at + 1] = (byte)(v >> 8);
        }
    }
}
