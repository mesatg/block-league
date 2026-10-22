using System;
using NUnit.Framework;

namespace BlockLeague.Art.Tests
{
    public class BlockArtTests
    {
        static readonly string[] Skins = { "blocks_classic", "blocks_neon", "blocks_retro", "blocks_gold" };

        static ArtColor Body(int sport) => Palette.Sports[sport];

        static double Dist(double[] a, double[] b) =>
            Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]) + (a[2] - b[2]) * (a[2] - b[2]));

        static double[] MeanColour(RgbaCanvas c, int x0, int y0, int x1, int y1)
        {
            double r = 0, g = 0, b = 0;
            int n = 0;
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    var p = c.Get(x, y);
                    r += p.R; g += p.G; b += p.B; n++;
                }
            return new[] { r / n, g / n, b / n };
        }

        // Mean of the pixels far from the neon body colour: the ball's lines, not the dark background.
        static double[] MeanInkColour(RgbaCanvas c, int x0, int y0, int x1, int y1)
        {
            var bg = new[] { (double)Palette.NeonBody.R, Palette.NeonBody.G, Palette.NeonBody.B };
            double r = 0, g = 0, b = 0;
            int n = 0;
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    var p = c.Get(x, y);
                    if (Dist(new double[] { p.R, p.G, p.B }, bg) <= 60) continue;
                    r += p.R; g += p.G; b += p.B; n++;
                }
            Assert.Greater(n, 100, "ink pixels");
            return new[] { r / n, g / n, b / n };
        }

        [Test]
        public void Retro_OutlineRingFollowsTheSquareCorners()
        {
            const int size = 128;
            int bs = (int)Math.Round(size * 0.875f), off = (size - bs) / 2;
            var c = BlockPainter.Paint("blocks_retro", 0, Body(0), size);
            int lo = off - 1, hi = off + bs;
            foreach (var (x, y) in new[] { (lo, lo), (hi, lo), (lo, hi), (hi, hi) })
            {
                var p = c.Get(x, y);
                Assert.Greater(p.A, 200, $"ring at {x},{y}");
                Assert.Less(p.R + p.G + p.B, 150, $"dark ring at {x},{y}");
            }
        }

        [Test]
        public void Palette_SportsMatchSpec()
        {
            string[] hex = { "#3BC46A", "#FF8A1F", "#FFD23F", "#2F8CFF", "#F04A3E" };
            Assert.AreEqual(5, Palette.Sports.Count);
            for (int i = 0; i < 5; i++)
            {
                var e = ArtColor.FromHex(hex[i]);
                var a = Palette.Sports[i];
                Assert.AreEqual(new[] { e.R, e.G, e.B, e.A }, new[] { a.R, a.G, a.B, a.A }, hex[i]);
            }
        }

        [Test]
        public void Palette_FieldBackground_UnknownIsNavy()
        {
            Assert.AreEqual(Palette.Navy, Palette.FieldBackground("field_nope"));
            Assert.AreEqual(Palette.Navy, Palette.FieldBackground(null));
            Assert.AreEqual(ArtColor.FromHex("#0E1430"), Palette.FieldBackground("field_night"));
            Assert.AreEqual(128, Palette.EmptyCell.A, 2);
        }

        [Test]
        public void Block_EverySkinAndSport_Is128AndOpaqueAtCentre()
        {
            foreach (var skin in Skins)
                for (int s = 0; s < 5; s++)
                {
                    var c = BlockPainter.Paint(skin, s, Body(s));
                    Assert.AreEqual(128, c.Width);
                    Assert.AreEqual(128, c.Height);
                    Assert.AreEqual(255, c.Get(64, 64).A, skin + "/" + s);
                }
        }

        [Test]
        public void Block_IsDeterministic()
        {
            foreach (var skin in Skins)
                for (int s = 0; s < 5; s++)
                    Assert.AreEqual(ArtHash.Of(BlockPainter.Paint(skin, s, Body(s))), ArtHash.Of(BlockPainter.Paint(skin, s, Body(s))));
        }

        [Test]
        public void Block_BallIsCentred()
        {
            for (int s = 0; s < 5; s++)
            {
                var body = Body(s);
                var c = BlockPainter.Paint("blocks_classic", s, body);
                // Central 60% only, so the bevel edges do not count.
                double sx = 0, sy = 0, sw = 0;
                for (int y = 26; y < 102; y++)
                    for (int x = 26; x < 102; x++)
                    {
                        var p = c.Get(x, y);
                        if (p.R == body.R && p.G == body.G && p.B == body.B) continue;
                        double w = p.A / 255.0;
                        sx += (x + 0.5) * w; sy += (y + 0.5) * w; sw += w;
                    }
                Assert.Greater(sw, 500, "ball drawn, sport " + s);
                Assert.AreEqual(64.0, sx / sw, 3.0, "x, sport " + s);
                Assert.AreEqual(64.0, sy / sw, 3.0, "y, sport " + s);
            }
        }

        [TestCase("blocks_neon")]
        [TestCase("blocks_gold")]
        public void Block_SportsDifferInsideIconArea(string skin)
        {
            var means = new double[5][];
            for (int s = 0; s < 5; s++)
            {
                var c = BlockPainter.Paint(skin, s, Body(s));
                means[s] = skin == "blocks_neon" ? MeanInkColour(c, 45, 45, 83, 83) : MeanColour(c, 45, 45, 83, 83);
            }
            for (int a = 0; a < 5; a++)
                for (int b = a + 1; b < 5; b++)
                    Assert.GreaterOrEqual(Dist(means[a], means[b]), 40.0, skin + " " + a + " vs " + b);
        }

        [Test]
        public void Block_TopEdgeLighterThanBottom()
        {
            var c = BlockPainter.Paint("blocks_classic", 0, Body(0));
            var top = c.Get(64, 118);
            var bottom = c.Get(64, 9);
            Assert.Greater(top.R + top.G + top.B, bottom.R + bottom.G + bottom.B + 60);
        }

        [Test]
        public void Block_HasDarkShadowBandUnderBodyAndTransparentCorner()
        {
            foreach (var skin in Skins)
            {
                var c = BlockPainter.Paint(skin, 0, Body(0));
                var shadow = c.Get(64, 3);       // below the body, inside the sprite
                Assert.Greater(shadow.A, 40, skin + " shadow present");
                Assert.Less(shadow.R + shadow.G + shadow.B, 120, skin + " shadow is dark");
                Assert.AreEqual(0, c.Get(0, 127).A, skin + " top-left corner stays clear");
                var outline = c.Get(64, 121);    // just inside the top edge: dark outline ring
                Assert.Less(outline.R + outline.G + outline.B, 360, skin + " outline");
            }
        }

        [Test]
        public void Block_UnknownSkin_EqualsClassic()
        {
            Assert.AreEqual(ArtHash.Of(BlockPainter.Paint("blocks_classic", 2, Body(2))),
                ArtHash.Of(BlockPainter.Paint("blocks_weird", 2, Body(2))));
        }

        [Test]
        public void ArtKeys_BlockFormat()
        {
            Assert.AreEqual("block/blocks_neon/3", ArtKeys.Block("blocks_neon", 3));
            Assert.AreEqual("field/field_clay", ArtKeys.Field("field_clay"));
            Assert.AreEqual("ui/button_green", ArtKeys.Button("green"));
            Assert.AreEqual("icon/coin", ArtKeys.Icon("coin"));
        }
    }
}
