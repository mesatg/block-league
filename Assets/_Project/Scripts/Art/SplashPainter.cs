using System;

namespace BlockLeague.Art
{
    /// <summary>The splash pieces: the smoke-bomb puff and the red crescent.</summary>
    public static class SplashPainter
    {
        /// <summary>Soft white disc that fades to fully transparent at the edge.</summary>
        public static RgbaCanvas Smoke(int size = 256)
        {
            var c = new RgbaCanvas(size, size);
            const int layers = 48;
            float outer = size / 2f - 1f;
            // Stacked translucent discs: the centre accumulates to ~95% alpha, the rim stays near zero.
            byte a = (byte)Math.Round(255f * (1f - Math.Pow(0.05, 1.0 / layers)));
            for (int i = 0; i < layers; i++)
                c.FillCircle(size / 2f, size / 2f, outer * (1f - i / (float)layers), ArtColor.White.WithAlpha(a));
            return c;
        }

        /// <summary>Crescent opening to the right, in <see cref="Palette.Crescent"/>.</summary>
        public static RgbaCanvas Crescent(int size = 128)
        {
            var c = new RgbaCanvas(size, size);
            float s = size / 128f;
            const float outerR = 52f, innerR = 44f, d = 24f;
            float cx = 60f, cy = 64f;
            // Circles meet at x = (d^2 + R^2 - r^2) / (2d) from the outer centre.
            float ix = (d * d + outerR * outerR - innerR * innerR) / (2f * d);
            float iy = (float)Math.Sqrt(outerR * outerR - ix * ix);
            float outerStart = (float)Math.Atan2(iy, ix);                  // upper meeting point, seen from the outer centre
            float innerStart = (float)Math.Atan2(iy, ix - d);              // same point seen from the inner centre
            var pts = new System.Collections.Generic.List<(float X, float Y)>();
            const int steps = 40;
            // Outer arc: from the upper meeting point the long way round (through 180 deg) to the lower one.
            for (int i = 0; i <= steps; i++)
            {
                float a = outerStart + (2f * (float)Math.PI - 2f * outerStart) * i / steps;
                pts.Add(((cx + outerR * (float)Math.Cos(a)) * s, (cy + outerR * (float)Math.Sin(a)) * s));
            }
            // Inner arc: back from the lower meeting point through the inner circle's far left to the upper one.
            float innerEnd = innerStart;
            float innerBegin = 2f * (float)Math.PI - innerStart;
            for (int i = 0; i <= steps; i++)
            {
                float a = innerBegin + (innerEnd - innerBegin) * i / steps;
                pts.Add(((cx + d + innerR * (float)Math.Cos(a)) * s, (cy + innerR * (float)Math.Sin(a)) * s));
            }
            c.FillPolygon(pts, Palette.Crescent);
            return c;
        }
    }
}
