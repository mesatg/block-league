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
    }
}
