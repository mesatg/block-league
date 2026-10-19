using System;
using System.Collections.Generic;

namespace BlockLeague.Art
{
    /// <summary>Draws the 17 UI icons: white glyphs on transparent, except coin/coins (gold) and heart (red). Designed on a 128 grid.</summary>
    public static class IconPainter
    {
        public static readonly IReadOnlyList<string> Names = new[]
        {
            "coin", "coins", "crown", "gear", "pause", "play", "home", "restart", "heart",
            "lock", "check", "close", "ad", "gift", "sound", "music", "vibrate",
        };

        static readonly ArtColor W = ArtColor.White;

        public static RgbaCanvas Paint(string name, int size = 128)
        {
            if (name == null || Array.IndexOf((string[])Names, name) < 0)
                throw new ArgumentException("Unknown icon: " + name, nameof(name));
            var c = new RgbaCanvas(size, size);
            var g = new Grid(c, size / 128f);
            switch (name)
            {
                case "coin": Coin(g); break;
                case "coins": Coins(g); break;
                case "crown": Crown(g); break;
                case "gear": Gear(g); break;
                case "pause":
                    g.RRect(30, 20, 26, 88, 8, W);
                    g.RRect(72, 20, 26, 88, 8, W);
                    break;
                case "play": Play(g, 64, 64, 1f); break;
                case "home": Home(g); break;
                case "restart": Restart(g); break;
                case "heart": Heart(g); break;
                case "lock": Lock(g); break;
                case "check": g.Line(26, 66, 52, 38, 18, W); g.Line(52, 38, 102, 94, 18, W); break;
                case "close": g.Line(30, 30, 98, 98, 18, W); g.Line(30, 98, 98, 30, 18, W); break;
                case "ad": Ad(g); break;
                case "gift": Gift(g); break;
                case "sound": Sound(g); break;
                case "music": Music(g); break;
                default: Vibrate(g); break;
            }
            return c;
        }

        // Scales 128-grid coordinates to the canvas.
        readonly struct Grid
        {
            readonly RgbaCanvas _c;
            readonly float _k;

            public Grid(RgbaCanvas c, float k)
            {
                _c = c;
                _k = k;
            }

            public void Circle(float cx, float cy, float r, ArtColor col) => _c.FillCircle(cx * _k, cy * _k, r * _k, col);
            public void Ring(float cx, float cy, float r, float t, ArtColor col) => _c.StrokeCircle(cx * _k, cy * _k, r * _k, t * _k, col);
            public void RRect(float x, float y, float w, float h, float r, ArtColor col) => _c.FillRoundedRect(x * _k, y * _k, w * _k, h * _k, r * _k, col);
            public void RRectLine(float x, float y, float w, float h, float r, float t, ArtColor col) => _c.StrokeRoundedRect(x * _k, y * _k, w * _k, h * _k, r * _k, t * _k, col);
            public void Line(float x0, float y0, float x1, float y1, float t, ArtColor col) => _c.Line(x0 * _k, y0 * _k, x1 * _k, y1 * _k, t * _k, col);

            public void Poly(ArtColor col, params (float, float)[] pts)
            {
                var s = new (float, float)[pts.Length];
                for (int i = 0; i < pts.Length; i++) s[i] = (pts[i].Item1 * _k, pts[i].Item2 * _k);
                _c.FillPolygon(s, col);
            }

            /// <summary>Round-capped arc from <paramref name="a0"/> to <paramref name="a1"/> degrees (counter-clockwise from +x).</summary>
            public void Arc(float cx, float cy, float r, float a0, float a1, float t, ArtColor col)
            {
                int n = Math.Max(4, (int)(Math.Abs(a1 - a0) / 6f));
                float px = 0f, py = 0f;
                for (int i = 0; i <= n; i++)
                {
                    float a = (a0 + (a1 - a0) * i / n) * (float)Math.PI / 180f;
                    float x = cx + r * (float)Math.Cos(a), y = cy + r * (float)Math.Sin(a);
                    if (i > 0) Line(px, py, x, y, t, col);
                    px = x;
                    py = y;
                }
            }
        }

        static void Coin(Grid g)
        {
            g.Circle(64, 62, 52, Palette.GoldShade);
            g.Circle(64, 68, 52, Palette.Gold);
            g.Ring(64, 68, 36, 7, Palette.GoldShade);
            g.RRect(58, 50, 12, 36, 6, Palette.GoldShade);
            g.Circle(44, 92, 6, Palette.Gold.Lighten(0.55f));
        }

        static void Coins(Grid g)
        {
            for (int i = 0; i < 3; i++)
            {
                float y = 14 + i * 26;
                g.RRect(14, y, 100, 36, 18, Palette.GoldShade);
                g.RRect(14, y + 6, 100, 36, 18, Palette.Gold);
                g.RRect(30, y + 20, 68, 6, 3, Palette.GoldShade);
            }
            g.RRect(26, 86, 40, 6, 3, Palette.Gold.Lighten(0.55f));
        }

        static void Crown(Grid g)
        {
            g.Poly(W, (18, 34), (18, 98), (44, 68), (64, 104), (84, 68), (110, 98), (110, 34));
            g.RRect(18, 20, 92, 24, 8, W);
            g.Circle(18, 98, 9, W);
            g.Circle(64, 104, 9, W);
            g.Circle(110, 98, 9, W);
        }

        static void Gear(Grid g)
        {
            for (int i = 0; i < 8; i++)
            {
                float a = i * (float)Math.PI / 4f;
                float cos = (float)Math.Cos(a), sin = (float)Math.Sin(a);
                // A tooth is a rectangle 20 wide running from radius 34 to 56.
                (float, float) P(float along, float across) => (64 + cos * along - sin * across, 64 + sin * along + cos * across);
                g.Poly(W, P(34, -10), P(56, -9), P(56, 9), P(34, 10));
            }
            g.Ring(64, 64, 33, 22, W);
        }

        static void Play(Grid g, float cx, float cy, float s)
        {
            g.Poly(W, (cx - 26 * s, cy - 40 * s), (cx - 26 * s, cy + 40 * s), (cx + 40 * s, cy));
            g.Line(cx - 26 * s, cy - 40 * s, cx - 26 * s, cy + 40 * s, 10 * s, W);
            g.Line(cx - 26 * s, cy + 40 * s, cx + 40 * s, cy, 10 * s, W);
            g.Line(cx + 40 * s, cy, cx - 26 * s, cy - 40 * s, 10 * s, W);
        }

        static void Home(Grid g)
        {
            g.Poly(W, (26, 20), (54, 20), (54, 56), (74, 56), (74, 20), (102, 20), (102, 66), (64, 94), (26, 66));
            g.Line(12, 66, 64, 106, 14, W);
            g.Line(64, 106, 116, 66, 14, W);
        }

        static void Restart(Grid g)
        {
            g.Arc(64, 64, 38, 40, 340, 16, W);
            // Arrow head at the start of the arc (angle 40 deg), pointing counter-clockwise.
            g.Poly(W, (64 + 38 * 0.766f - 4, 64 + 38 * 0.643f + 28), (64 + 38 * 0.766f - 4, 64 + 38 * 0.643f - 18), (64 + 38 * 0.766f + 34, 64 + 38 * 0.643f + 2));
        }

        static void Heart(Grid g)
        {
            var red = Palette.Red;
            g.Poly(red, (21, 70), (107, 70), (64, 16));
            g.Circle(44, 80, 25, red);
            g.Circle(84, 80, 25, red);
            g.Circle(38, 90, 7, red.Lighten(0.5f));
        }

        static void Lock(Grid g)
        {
            g.RRectLine(36, 52, 56, 60, 28, 11, W);
            g.RRect(24, 14, 80, 64, 12, W);
            g.Circle(64, 50, 10, Palette.NavyDark);
            g.RRect(60, 28, 8, 22, 4, Palette.NavyDark);
        }

        static void Ad(Grid g)
        {
            g.RRectLine(14, 24, 100, 80, 14, 10, W);
            g.RRect(14, 24, 16, 80, 6, W);
            g.RRect(98, 24, 16, 80, 6, W);
            g.Poly(W, (50, 46), (50, 82), (82, 64));
        }

        static void Gift(Grid g)
        {
            g.RRect(24, 14, 80, 56, 8, W);
            g.RRect(16, 62, 96, 26, 8, W);
            g.RRect(56, 14, 16, 74, 0, Palette.TextMuted);
            g.Ring(46, 100, 14, 8, W);
            g.Ring(82, 100, 14, 8, W);
            g.Circle(64, 92, 7, Palette.TextMuted);
        }

        static void Sound(Grid g)
        {
            g.Poly(W, (16, 50), (40, 50), (68, 24), (68, 104), (40, 78), (16, 78));
            g.Arc(68, 64, 24, -42, 42, 9, W);
            g.Arc(68, 64, 44, -42, 42, 9, W);
        }

        static void Music(Grid g)
        {
            g.Circle(36, 34, 17, W);
            g.Circle(90, 26, 17, W);
            g.RRect(48, 34, 12, 70, 4, W);
            g.RRect(102, 26, 12, 70, 4, W);
            g.Poly(W, (48, 104), (114, 96), (114, 74), (48, 82));
        }

        static void Vibrate(Grid g)
        {
            g.RRectLine(44, 14, 40, 100, 10, 9, W);
            g.Arc(64, 64, 48, -32, 32, 8, W);
            g.Arc(64, 64, 48, 148, 212, 8, W);
            g.Arc(64, 64, 62, -26, 26, 8, W);
            g.Arc(64, 64, 62, 154, 206, 8, W);
        }
    }
}
