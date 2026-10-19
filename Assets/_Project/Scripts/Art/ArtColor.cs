using System;
using System.Globalization;

namespace BlockLeague.Art
{
    /// <summary>An 8-bit straight-alpha RGBA colour used by the procedural art generator.</summary>
    public readonly struct ArtColor
    {
        public readonly byte R, G, B, A;

        public static readonly ArtColor Transparent = new ArtColor(0, 0, 0, 0);
        public static readonly ArtColor White = new ArtColor(255, 255, 255);

        public ArtColor(byte r, byte g, byte b, byte a = 255)
        {
            R = r;
            G = g;
            B = b;
            A = a;
        }

        /// <summary>Parses "#RRGGBB" or "#RRGGBBAA" (the leading '#' is optional).</summary>
        public static ArtColor FromHex(string hex)
        {
            if (hex == null) throw new ArgumentNullException(nameof(hex));
            string h = hex.StartsWith("#", StringComparison.Ordinal) ? hex.Substring(1) : hex;
            if (h.Length != 6 && h.Length != 8) throw new FormatException("Expected #RRGGBB or #RRGGBBAA: " + hex);
            byte Part(int i) => byte.Parse(h.Substring(i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return new ArtColor(Part(0), Part(2), Part(4), h.Length == 8 ? Part(6) : (byte)255);
        }

        /// <summary>Moves the colour toward white by <paramref name="t"/> (0..1); alpha is kept.</summary>
        public ArtColor Lighten(float t) => Lerp(this, new ArtColor(255, 255, 255, A), t);

        /// <summary>Moves the colour toward black by <paramref name="t"/> (0..1); alpha is kept.</summary>
        public ArtColor Darken(float t) => Lerp(this, new ArtColor(0, 0, 0, A), t);

        public ArtColor WithAlpha(byte a) => new ArtColor(R, G, B, a);

        /// <summary>Per-channel linear blend (t is clamped to 0..1).</summary>
        public static ArtColor Lerp(ArtColor a, ArtColor b, float t)
        {
            if (t < 0f) t = 0f;
            else if (t > 1f) t = 1f;
            return new ArtColor(Mix(a.R, b.R, t), Mix(a.G, b.G, t), Mix(a.B, b.B, t), Mix(a.A, b.A, t));
        }

        static byte Mix(byte a, byte b, float t) => (byte)(a + (b - a) * t + 0.5f);
    }
}
