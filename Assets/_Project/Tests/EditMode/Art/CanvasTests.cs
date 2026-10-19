using NUnit.Framework;

namespace BlockLeague.Art.Tests
{
    public class CanvasTests
    {
        [Test]
        public void FromHex_ParsesRgbAndRgba()
        {
            var a = ArtColor.FromHex("#FF8040");
            Assert.AreEqual(new[] { 255, 128, 64, 255 }, new int[] { a.R, a.G, a.B, a.A });
            var b = ArtColor.FromHex("#11223344");
            Assert.AreEqual(new[] { 0x11, 0x22, 0x33, 0x44 }, new int[] { b.R, b.G, b.B, b.A });
        }

        [Test]
        public void Lighten_Darken_MoveTowardWhiteAndBlack()
        {
            var g = ArtColor.FromHex("#808080");
            Assert.AreEqual(192, g.Lighten(0.5f).R, 1);
            Assert.AreEqual(64, g.Darken(0.5f).G, 1);
            Assert.AreEqual(255, g.Lighten(0.5f).A);
        }

        [Test]
        public void FillRect_CoversExactPixels()
        {
            var c = new RgbaCanvas(8, 8);
            c.FillRect(2, 3, 3, 2, ArtColor.White);
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                {
                    bool inside = x >= 2 && x < 5 && y >= 3 && y < 5;
                    Assert.AreEqual(inside ? 255 : 0, c.Get(x, y).A, x + "," + y);
                }
        }

        [Test]
        public void FillCircle_EdgePixelsArePartial()
        {
            var c = new RgbaCanvas(32, 32);
            c.FillCircle(16, 16, 10, ArtColor.White);
            Assert.AreEqual(255, c.Get(16, 16).A);
            Assert.AreEqual(0, c.Get(1, 1).A);
            // Pixel (22,23) straddles the edge: its lower-left corner is inside r=10, its upper-right outside.
            int a = c.Get(22, 23).A;
            Assert.That(a, Is.GreaterThan(0).And.LessThan(255));
        }

        [Test]
        public void Draw_OutsideCanvas_IsClipped()
        {
            var c = new RgbaCanvas(4, 4);
            var src = new RgbaCanvas(4, 4);
            src.Clear(ArtColor.White);
            Assert.DoesNotThrow(() => c.Draw(src, 2, 2));
            Assert.DoesNotThrow(() => c.Draw(src, -3, -3));
            Assert.DoesNotThrow(() => c.FillRect(-5, -5, 100, 100, ArtColor.White));
            var d = new RgbaCanvas(4, 4);
            d.Draw(src, 2, 2);
            Assert.AreEqual(255, d.Get(3, 3).A);
            Assert.AreEqual(255, d.Get(2, 2).A);
            Assert.AreEqual(0, d.Get(1, 1).A);
        }

        [Test]
        public void Over_BlendsHalfAlpha()
        {
            var c = new RgbaCanvas(2, 2);
            c.Clear(new ArtColor(0, 0, 0));
            c.FillRect(0, 0, 2, 2, ArtColor.White.WithAlpha(128));
            var p = c.Get(0, 0);
            Assert.AreEqual(127, p.R, 1);
            Assert.AreEqual(255, p.A);
        }

        [Test]
        public void ScaleNearest_RepeatsPixels()
        {
            var c = new RgbaCanvas(2, 2);
            c.FillRect(0, 0, 1, 1, new ArtColor(10, 20, 30));
            var s = c.ScaleNearest(3);
            Assert.AreEqual(6, s.Width);
            Assert.AreEqual(6, s.Height);
            for (int y = 0; y < 3; y++)
                for (int x = 0; x < 3; x++)
                    Assert.AreEqual(10, s.Get(x, y).R);
            Assert.AreEqual(0, s.Get(3, 0).A);
        }

        [Test]
        public void Hash_DiffersOnOnePixel()
        {
            var a = new RgbaCanvas(8, 8);
            var b = new RgbaCanvas(8, 8);
            Assert.AreEqual(ArtHash.Of(a), ArtHash.Of(b));
            b.FillRect(3, 3, 1, 1, ArtColor.White);
            Assert.AreNotEqual(ArtHash.Of(a), ArtHash.Of(b));
            Assert.AreEqual(16, ArtHash.Of(a).Length);
        }

        [Test]
        public void Stroke_BoundingBoxCulling_MatchesBruteForce()
        {
            // Reference: the same 48-segment polyline, every segment scanned for every 4x4 sample.
            const int n = 160, segs = 48;
            const float x0 = 10, y0 = 20, cx = 80, cy = 150, x1 = 150, y1 = 30, half = 3f;
            var pts = new (float X, float Y)[segs + 1];
            for (int i = 0; i <= segs; i++)
            {
                float t = (float)i / segs, u = 1f - t;
                pts[i] = (u * u * x0 + 2 * u * t * cx + t * t * x1, u * u * y0 + 2 * u * t * cy + t * t * y1);
            }
            var c = new RgbaCanvas(n, n);
            c.Curve(x0, y0, cx, cy, x1, y1, half * 2f, ArtColor.White);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int hits = 0;
                    for (int sy = 0; sy < 4; sy++)
                        for (int sx = 0; sx < 4; sx++)
                        {
                            float px = x + (sx + 0.5f) / 4f, py = y + (sy + 0.5f) / 4f;
                            for (int i = 1; i <= segs; i++)
                            {
                                float ax = pts[i - 1].X, ay = pts[i - 1].Y, vx = pts[i].X - ax, vy = pts[i].Y - ay;
                                float l2 = vx * vx + vy * vy;
                                float t = l2 > 0f ? ((px - ax) * vx + (py - ay) * vy) / l2 : 0f;
                                t = t < 0f ? 0f : (t > 1f ? 1f : t);
                                float qx = ax + vx * t - px, qy = ay + vy * t - py;
                                if (qx * qx + qy * qy <= half * half) { hits++; break; }
                            }
                        }
                    int expected = (int)(hits / 16f * 255f + 0.5f);
                    Assert.LessOrEqual(System.Math.Abs(expected - c.Get(x, y).A), 1, $"{x},{y}");
                }
        }
    }
}
