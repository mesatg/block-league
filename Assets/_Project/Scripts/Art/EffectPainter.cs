using System;
using System.Collections.Generic;

namespace BlockLeague.Art
{
    /// <summary>
    /// Draws the effect sprites: white or light-grey glyphs on transparent that the game tints at runtime.
    /// 64 px each, except net and hoop (256, sport motions), flash (128, soft disc) and the bat and volleyball net strips (256 x 64).
    /// </summary>
    public static class EffectPainter
    {
        public static readonly IReadOnlyList<string> Names = new[]
        {
            "spark", "star", "confetti_a", "confetti_b", "confetti_c", "dust", "trail", "net", "hoop", "flash", "ring", "bat", "vnet",
        };

        static readonly ArtColor W = ArtColor.White;
        static readonly ArtColor Grey = new ArtColor(224, 228, 236);

        public static RgbaCanvas Paint(string name)
        {
            if (name == null || Array.IndexOf((string[])Names, name) < 0)
                throw new ArgumentException("Unknown effect sprite: " + name, nameof(name));
            switch (name)
            {
                case "spark": return Spark();
                case "star": return Star();
                case "confetti_a": return ConfettiStrip();
                case "confetti_b": return ConfettiDiamond();
                case "confetti_c": return ConfettiRibbon();
                case "dust": return SoftDisc(64, 28, 0.55f, Grey);
                case "trail": return Trail();
                case "net": return Net();
                case "hoop": return Hoop();
                case "flash": return SoftDisc(128, 48, 0.98f, W);
                case "bat": return Bat();
                case "vnet": return VolleyNet();
                default: return Ring();
            }
        }

        // Four-point sparkle with a bright core.
        static RgbaCanvas Spark()
        {
            var c = new RgbaCanvas(64, 64);
            c.FillPolygon(new (float, float)[]
            {
                (32, 3), (37.5f, 26.5f), (61, 32), (37.5f, 37.5f), (32, 61), (26.5f, 37.5f), (3, 32), (26.5f, 26.5f),
            }, W);
            c.FillCircle(32, 32, 7, W);
            return c;
        }

        static RgbaCanvas Star()
        {
            var c = new RgbaCanvas(64, 64);
            const float cx = 32f, cy = 33f, outer = 29f, inner = 12.5f;
            var pts = new (float, float)[10];
            for (int i = 0; i < 10; i++)
            {
                double a = Math.PI / 2 + i * Math.PI / 5;
                float r = i % 2 == 0 ? outer : inner;
                pts[i] = (cx + r * (float)Math.Cos(a), cy + r * (float)Math.Sin(a));
            }
            c.FillPolygon(pts, W);
            return c;
        }

        static RgbaCanvas ConfettiStrip()
        {
            var c = new RgbaCanvas(64, 64);
            c.FillRoundedRect(8, 22, 48, 20, 4, W);
            return c;
        }

        static RgbaCanvas ConfettiDiamond()
        {
            var c = new RgbaCanvas(64, 64);
            c.FillPolygon(new (float, float)[] { (32, 6), (58, 32), (32, 58), (6, 32) }, Grey);
            c.FillPolygon(new (float, float)[] { (32, 6), (58, 32), (32, 32) }, W);
            return c;
        }

        static RgbaCanvas ConfettiRibbon()
        {
            var c = new RgbaCanvas(64, 64);
            c.Curve(8, 40, 24, 8, 32, 32, 12, W);
            c.Curve(32, 32, 40, 56, 56, 24, 12, Grey);
            return c;
        }

        // Round puff whose alpha falls to nothing at the rim: stacked discs, the centre accumulates to the peak.
        static RgbaCanvas SoftDisc(int size, int layers, float peak, ArtColor colour)
        {
            var c = new RgbaCanvas(size, size);
            float outer = size / 2f - 1f;
            byte a = (byte)Math.Round(255f * (1f - Math.Pow(1f - peak, 1.0 / layers)));
            for (int i = 0; i < layers; i++)
                c.FillCircle(size / 2f, size / 2f, outer * (1f - i / (float)layers), colour.WithAlpha(a));
            return c;
        }

        // Speed streak: the head is on the right, the tail thins and fades to the left.
        static RgbaCanvas Trail()
        {
            var c = new RgbaCanvas(64, 64);
            const int steps = 44;
            for (int i = 0; i < steps; i++)
            {
                float t = i / (float)(steps - 1);
                c.FillCircle(4f + t * 46f, 32f, 1.5f + t * 10f, W.WithAlpha(20));
            }
            c.FillCircle(50, 32, 5.5f, W);
            return c;
        }

        // Football goal seen from the front: posts and crossbar around a diamond mesh.
        static RgbaCanvas Net()
        {
            var c = new RgbaCanvas(256, 256);
            const float x0 = 30, x1 = 226, y0 = 20, y1 = 196;
            const float step = 26f;
            for (float k = y0 - x1; k <= y1 - x0; k += step) // slope +1: y = x + k
            {
                float a = Math.Max(x0, y0 - k), b = Math.Min(x1, y1 - k);
                if (b > a) c.Line(a, a + k, b, b + k, 3.5f, Grey);
            }
            for (float k = x0 + y0; k <= x1 + y1; k += step) // slope -1: y = k - x
            {
                float a = Math.Max(x0, k - y1), b = Math.Min(x1, k - y0);
                if (b > a) c.Line(a, k - a, b, k - b, 3.5f, Grey);
            }
            c.FillRoundedRect(30, 14, 196, 8, 4, Grey); // ground line closing the mesh
            c.FillRoundedRect(18, 14, 14, 196, 6, W);   // left post
            c.FillRoundedRect(224, 14, 14, 196, 6, W);  // right post
            c.FillRoundedRect(18, 196, 220, 14, 6, W);  // crossbar
            return c;
        }

        // Basketball hoop seen from the front: backboard, rim and a hanging net.
        static RgbaCanvas Hoop()
        {
            var c = new RgbaCanvas(256, 256);
            c.StrokeRoundedRect(40, 150, 176, 100, 10, 9, W);        // backboard
            c.StrokeRoundedRect(94, 160, 68, 50, 4, 5, W);           // target square
            // Net: a trapezoid of crossing strands under the rim.
            const float rimY = 142f, tipY = 48f;
            const float topL = 84f, topR = 172f, botL = 108f, botR = 148f;
            const int strands = 5;
            for (int i = 0; i < strands; i++)
            {
                float t = i / (float)strands, nt = (i + 1) / (float)strands;
                float tx = topL + (topR - topL) * t, ntx = topL + (topR - topL) * nt;
                float bx = botL + (botR - botL) * t, nbx = botL + (botR - botL) * nt;
                c.Line(tx, rimY, nbx, tipY, 4f, Grey);
                c.Line(ntx, rimY, bx, tipY, 4f, Grey);
            }
            c.Line(topL, rimY, botL, tipY, 5f, Grey);
            c.Line(topR, rimY, botR, tipY, 5f, Grey);
            c.Line(botL, tipY, botR, tipY, 5f, Grey);
            c.Line(96, 100, 160, 100, 4f, Grey);                     // mid ring of the net
            c.FillRoundedRect(72, 136, 112, 14, 7, W);               // rim
            c.FillRoundedRect(122, 148, 12, 12, 2, W);               // bracket joining rim and board
            return c;
        }

        // Baseball bat lying flat: the knob on the left, the barrel on the right. White, so the game can give it an outline and a wood tint.
        static RgbaCanvas Bat()
        {
            var c = new RgbaCanvas(256, 64);
            c.FillPolygon(new (float, float)[]
            {
                (14, 26.5f), (100, 25), (150, 17), (196, 10), (226, 10), (226, 54), (196, 54), (150, 47), (100, 39), (14, 37.5f),
            }, W);
            c.FillRoundedRect(186, 10, 66, 44, 21, W);   // the rounded barrel end
            c.FillCircle(11, 32, 9, W);                  // knob
            c.Line(30, 32, 84, 32, 4f, Grey);            // grip tape
            c.Line(150, 40, 236, 41, 3f, Grey);          // a stripe of grain on the barrel
            return c;
        }

        // A volleyball net seen from the side: a taped top, a square mesh and a pole at each end.
        static RgbaCanvas VolleyNet()
        {
            var c = new RgbaCanvas(256, 64);
            for (float x = 20; x < 240; x += 14) c.Line(x, 6, x, 52, 2.5f, Grey);
            for (float y = 10; y < 52; y += 12) c.Line(6, y, 250, y, 2.5f, Grey);
            c.FillRect(6, 50, 244, 14, W);               // the white tape on top
            c.FillRect(6, 0, 244, 6, Grey);              // cord along the bottom
            c.FillRoundedRect(0, 0, 10, 64, 5, W);       // left pole
            c.FillRoundedRect(246, 0, 10, 64, 5, W);     // right pole
            return c;
        }

        static RgbaCanvas Ring()
        {
            var c = new RgbaCanvas(64, 64);
            c.StrokeCircle(32, 32, 26, 5, W);
            c.StrokeCircle(32, 32, 27.5f, 8, W.WithAlpha(70));
            return c;
        }
    }
}
