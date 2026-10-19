using System;
using System.Collections.Generic;

namespace BlockLeague.Art
{
    public enum BallStyle { Natural, LineArt, Pixel, Solid }

    /// <summary>Draws the five sport balls. Sport order: Football, Basketball, Tennis, Volleyball, Baseball.</summary>
    public static class BallPainter
    {
        const int PixelGrid = 16;

        static readonly ArtColor FootballInk = ArtColor.FromHex("#16181F");
        static readonly ArtColor BasketballFill = ArtColor.FromHex("#FF8A1F");
        static readonly ArtColor BasketballInk = ArtColor.FromHex("#4A2508");
        static readonly ArtColor TennisFill = ArtColor.FromHex("#C9E02E");
        static readonly ArtColor VolleyballInk = ArtColor.FromHex("#2F6FD0");
        static readonly ArtColor BaseballInk = ArtColor.FromHex("#E03A30");

        /// <param name="r">Outer radius, including the white ring.</param>
        /// <param name="tint">LineArt: ink colour. Solid: fill colour. Ignored by Natural and Pixel.</param>
        public static void Paint(RgbaCanvas c, int sport, float cx, float cy, float r, BallStyle style, ArtColor tint)
        {
            Paint(c, sport, cx, cy, r, style, tint, style == BallStyle.LineArt ? 1.5f : 1f);
        }

        static void Paint(RgbaCanvas c, int sport, float cx, float cy, float r, BallStyle style, ArtColor tint, float seamScale)
        {
            if (sport < 0 || sport > 4) throw new ArgumentOutOfRangeException(nameof(sport));
            if (style == BallStyle.Pixel)
            {
                int factor = Math.Max(1, (int)Math.Round(r / (PixelGrid / 2f)));
                var small = new RgbaCanvas(PixelGrid, PixelGrid);
                Paint(small, sport, PixelGrid / 2f, PixelGrid / 2f, PixelGrid / 2f - 0.5f, BallStyle.Natural, tint, 1.7f);
                c.Draw(small.ScaleNearest(factor), (int)Math.Round(cx - PixelGrid * factor / 2f), (int)Math.Round(cy - PixelGrid * factor / 2f));
                return;
            }

            float ring = r * 0.12f;
            float ri = r - ring;                       // radius of the ball body inside the ring
            float lw = Math.Max(1f, ri * 0.13f * seamScale);   // seam width

            ArtColor fill, ink;
            switch (style)
            {
                case BallStyle.LineArt:
                    fill = tint.WithAlpha(50);               // a faint glow behind the lines
                    ink = tint;
                    break;
                case BallStyle.Solid:
                    fill = tint;
                    ink = ArtColor.White;
                    break;
                default:
                    fill = NaturalFill(sport);
                    ink = NaturalInk(sport);
                    break;
            }

            bool outline = style == BallStyle.LineArt;
            if (outline)
            {
                c.FillCircle(cx, cy, ri, fill);
                c.StrokeCircle(cx, cy, ri, lw, tint);
            }
            else
            {
                c.FillCircle(cx, cy, r, ArtColor.White);
                c.FillCircle(cx, cy, ri, fill);
            }

            switch (sport)
            {
                case 0: Football(c, cx, cy, ri, lw, ink, outline); break;
                case 1: Basketball(c, cx, cy, ri, lw, ink); break;
                case 2: Tennis(c, cx, cy, ri, lw * 1.25f, ink); break;
                case 3: Volleyball(c, cx, cy, ri, lw, ink); break;
                default: Baseball(c, cx, cy, ri, lw, ink); break;
            }

            // The seams end on the rim with round caps; re-draw the rim over them.
            if (outline) c.StrokeCircle(cx, cy, ri, lw, tint);
            else c.StrokeCircle(cx, cy, ri + ring / 2f, ring, ArtColor.White);
        }

        static ArtColor NaturalFill(int sport)
        {
            switch (sport)
            {
                case 1: return BasketballFill;
                case 2: return TennisFill;
                default: return ArtColor.White;
            }
        }

        static ArtColor NaturalInk(int sport)
        {
            switch (sport)
            {
                case 0: return FootballInk;
                case 1: return BasketballInk;
                case 2: return ArtColor.White;
                case 3: return VolleyballInk;
                default: return BaseballInk;
            }
        }

        static (float X, float Y) Polar(float cx, float cy, float radius, float degrees)
        {
            double a = degrees * Math.PI / 180.0;
            return (cx + (float)Math.Cos(a) * radius, cy + (float)Math.Sin(a) * radius);
        }

        static void Poly(RgbaCanvas c, IReadOnlyList<(float X, float Y)> pts, bool filled, float lw, ArtColor ink)
        {
            if (filled)
            {
                c.FillPolygon(pts, ink);
                return;
            }
            for (int i = 0; i < pts.Count; i++)
            {
                var a = pts[i];
                var b = pts[(i + 1) % pts.Count];
                c.Line(a.X, a.Y, b.X, b.Y, lw, ink);
            }
        }

        static (float X, float Y)[] Pentagon(float cx, float cy, float radius, float firstDegrees)
        {
            var p = new (float, float)[5];
            for (int i = 0; i < 5; i++) p[i] = Polar(cx, cy, radius, firstDegrees + 72f * i);
            return p;
        }

        static void Football(RgbaCanvas c, float cx, float cy, float u, float lw, ArtColor ink, bool outline)
        {
            for (int i = 0; i < 5; i++)
            {
                float a = 90f + 72f * i;
                var from = Polar(cx, cy, u * 0.36f, a);
                var to = Polar(cx, cy, u * 0.7f, a);
                c.Line(from.X, from.Y, to.X, to.Y, lw, ink);
                // Edge patch at the end of the spoke, partly cut off by the rim.
                var pc = Polar(cx, cy, u * 1.0f, a);
                Poly(c, Pentagon(pc.X, pc.Y, u * 0.3f, a + 180f), !outline, lw, ink);
            }
            Poly(c, Pentagon(cx, cy, u * 0.36f, 90f), !outline, lw, ink);
        }

        static void Basketball(RgbaCanvas c, float cx, float cy, float u, float lw, ArtColor ink)
        {
            c.Line(cx - u, cy, cx + u, cy, lw, ink);
            c.Line(cx, cy - u, cx, cy + u, lw, ink);
            c.Curve(cx - u * 0.72f, cy + u * 0.69f, cx - u * 0.1f, cy, cx - u * 0.72f, cy - u * 0.69f, lw, ink);
            c.Curve(cx + u * 0.72f, cy + u * 0.69f, cx + u * 0.1f, cy, cx + u * 0.72f, cy - u * 0.69f, lw, ink);
        }

        static void Tennis(RgbaCanvas c, float cx, float cy, float u, float lw, ArtColor ink)
        {
            c.Curve(cx - u * 0.62f, cy + u * 0.78f, cx + u * 0.38f, cy, cx - u * 0.62f, cy - u * 0.78f, lw, ink);
            c.Curve(cx + u * 0.62f, cy + u * 0.78f, cx - u * 0.38f, cy, cx + u * 0.62f, cy - u * 0.78f, lw, ink);
        }

        static void Volleyball(RgbaCanvas c, float cx, float cy, float u, float lw, ArtColor ink)
        {
            for (int i = 0; i < 3; i++)
            {
                float a = 90f + 120f * i;
                var edge = Polar(cx, cy, u, a);
                var ctrl = Polar(cx, cy, u * 0.62f, a - 38f);
                c.Curve(cx, cy, ctrl.X, ctrl.Y, edge.X, edge.Y, lw, ink);
                // Second panel line, running along the neighbouring panel.
                var start = Polar(cx, cy, u * 0.55f, a + 60f);
                var end = Polar(cx, cy, u, a + 100f);
                var mid = Polar(cx, cy, u * 0.78f, a + 52f);
                c.Curve(start.X, start.Y, mid.X, mid.Y, end.X, end.Y, lw, ink);
            }
        }

        static void Baseball(RgbaCanvas c, float cx, float cy, float u, float lw, ArtColor ink)
        {
            float dash = u * 0.2f;
            c.Curve(cx - u * 0.55f, cy + u * 0.84f, cx - u * 1.0f, cy, cx - u * 0.55f, cy - u * 0.84f, lw * 1.15f, ink, dash);
            c.Curve(cx + u * 0.55f, cy + u * 0.84f, cx + u * 1.0f, cy, cx + u * 0.55f, cy - u * 0.84f, lw * 1.15f, ink, dash);
        }
    }
}
