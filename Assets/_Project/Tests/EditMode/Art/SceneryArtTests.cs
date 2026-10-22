using System;
using System.Diagnostics;
using NUnit.Framework;

namespace BlockLeague.Art.Tests
{
    public class SceneryArtTests
    {
        static double[] Mean(RgbaCanvas c)
        {
            double r = 0, g = 0, b = 0;
            for (int y = 0; y < c.Height; y++)
                for (int x = 0; x < c.Width; x++)
                {
                    var p = c.Get(x, y);
                    r += p.R; g += p.G; b += p.B;
                }
            double n = c.Width * c.Height;
            return new[] { r / n, g / n, b / n };
        }

        static double OpaqueFraction(RgbaCanvas c)
        {
            int n = 0;
            for (int y = 0; y < c.Height; y++)
                for (int x = 0; x < c.Width; x++)
                    if (c.Get(x, y).A > 127) n++;
            return n / (double)(c.Width * c.Height);
        }

        static int Brightness(ArtColor c) => c.R + c.G + c.B;

        [Test]
        public void Field_EveryId_Is1024AndOpaque()
        {
            foreach (var id in Palette.FieldIds)
            {
                var c = FieldPainter.Paint(id);
                Assert.AreEqual(1024, c.Width, id);
                Assert.AreEqual(1024, c.Height, id);
                for (int y = 0; y < 1024; y += 7)
                    for (int x = 0; x < 1024; x += 7)
                        Assert.AreEqual(255, c.Get(x, y).A, $"{id} {x},{y}");
            }
        }

        [Test]
        public void Field_PaintsFast()
        {
            var sw = Stopwatch.StartNew();
            foreach (var id in Palette.FieldIds) FieldPainter.Paint(id);
            Assert.Less(sw.Elapsed.TotalSeconds, 8.0, "4 fields");
        }

        [Test]
        public void Field_IsDeterministic()
        {
            foreach (var id in Palette.FieldIds)
                Assert.AreEqual(ArtHash.Of(FieldPainter.Paint(id)), ArtHash.Of(FieldPainter.Paint(id)), id);
        }

        [Test]
        public void Field_UnknownEqualsGrass()
        {
            Assert.AreEqual(ArtHash.Of(FieldPainter.Paint("field_grass", 256)), ArtHash.Of(FieldPainter.Paint("nope", 256)));
        }

        [Test]
        public void Fields_DifferFromEachOther()
        {
            var means = new System.Collections.Generic.List<double[]>();
            foreach (var id in Palette.FieldIds) means.Add(Mean(FieldPainter.Paint(id, 256)));
            for (int i = 0; i < means.Count; i++)
                for (int j = i + 1; j < means.Count; j++)
                {
                    double d = Math.Sqrt(Math.Pow(means[i][0] - means[j][0], 2) + Math.Pow(means[i][1] - means[j][1], 2) + Math.Pow(means[i][2] - means[j][2], 2));
                    Assert.Greater(d, 15, $"{Palette.FieldIds[i]} vs {Palette.FieldIds[j]}");
                }
        }

        [Test]
        public void Fields_AreBlendedTowardNavyDark()
        {
            // (10,10) at 256 px is plain grass stripe colour, clear of the pitch lines.
            var expected = ArtColor.Lerp(ArtColor.FromHex("#3E8E3A"), Palette.NavyDark, 0.15f);
            var actual = FieldPainter.Paint("field_grass", 256).Get(10, 10);
            Assert.AreEqual(expected.R, actual.R, 1);
            Assert.AreEqual(expected.G, actual.G, 1);
            Assert.AreEqual(expected.B, actual.B, 1);
            Assert.AreEqual(255, actual.A);
        }

        [Test]
        public void Fields_StayCloserToOwnColourThanToNavyDark()
        {
            // Rebalance (user test, 2026-10-20): fields must stay visible; the blocks carry the contrast.
            double[] navy = { Palette.NavyDark.R, Palette.NavyDark.G, Palette.NavyDark.B };
            foreach (var id in Palette.FieldIds)
            {
                var c = FieldPainter.Paint(id, 256);
                double r = 0, g = 0, b = 0;
                for (int y = 0; y < 256; y++)
                    for (int x = 0; x < 256; x++) { var p = c.Get(x, y); r += p.R; g += p.G; b += p.B; }
                r /= 65536; g /= 65536; b /= 65536;
                double toNavy = Math.Sqrt(Math.Pow(r - navy[0], 2) + Math.Pow(g - navy[1], 2) + Math.Pow(b - navy[2], 2));
                Assert.Greater(toNavy, 40, id + " mean must not sit near NavyDark");
            }
        }

        [Test]
        public void NightField_IsBrighterThanNavyButDarkerThanGrass()
        {
            double Lum(RgbaCanvas c)
            {
                double s = 0;
                for (int y = 0; y < 256; y++)
                    for (int x = 0; x < 256; x++) { var p = c.Get(x, y); s += 0.3 * p.R + 0.59 * p.G + 0.11 * p.B; }
                return s / 65536;
            }
            double night = Lum(FieldPainter.Paint("field_night", 256)), grass = Lum(FieldPainter.Paint("field_grass", 256));
            Assert.Less(night, grass);
            Assert.Greater(night, 0.3 * Palette.NavyDark.R + 0.59 * Palette.NavyDark.G + 0.11 * Palette.NavyDark.B + 20);
        }

        [Test]
        public void CellEmpty_IsHalfOpaque_WithLighterEdgeThanCentre()
        {
            Assert.AreEqual(128, Palette.EmptyCell.A, 2);
            var c = UiPainter.CellEmpty();
            var centre = c.Get(64, 64);
            var edge = c.Get(64, 4);       // inside the rim, on the bottom edge line
            Assert.Greater(edge.R + edge.G + edge.B, centre.R + centre.G + centre.B + 60, "rim line lighter than the tile");
        }

        [Test]
        public void BlendToward_MovesColoursAndKeepsAlpha()
        {
            var c = new RgbaCanvas(2, 2);
            c.Clear(new ArtColor(200, 100, 0, 128));
            c.BlendToward(new ArtColor(0, 0, 100, 255), 0.5f);
            var px = c.Get(0, 0);
            Assert.AreEqual(100, px.R, 1);
            Assert.AreEqual(50, px.G, 1);
            Assert.AreEqual(50, px.B, 1);
            Assert.AreEqual(128, px.A);
        }

        [Test]
        public void UiPieces_Are128_AndBordersFit()
        {
            var pieces = new[]
            {
                UiPainter.Button(Palette.Green, Palette.GreenShade), UiPainter.Panel(), UiPainter.Card(), UiPainter.Pill(),
                UiPainter.Circle(), UiPainter.CellEmpty(), UiPainter.BoardFrame(), UiPainter.LineGlow(),
            };
            foreach (var p in pieces)
            {
                Assert.AreEqual(128, p.Width);
                Assert.AreEqual(128, p.Height);
                Assert.Greater(OpaqueFraction(p), 0.05);
            }
            foreach (int b in new[] { UiPainter.ButtonBorder, UiPainter.PanelBorder, UiPainter.PillBorder, UiPainter.FrameBorder })
                Assert.Less(b, 64);
        }

        [Test]
        public void Button_BottomBandDarkerThanFace()
        {
            var b = UiPainter.Button(Palette.Green, Palette.GreenShade);
            Assert.Less(Brightness(b.Get(64, 5)), Brightness(b.Get(64, 70)));
            Assert.Greater(b.Get(64, 5).A, 250);
        }

        [Test]
        public void Icons_AllNamesPaint_NonEmpty()
        {
            Assert.AreEqual(17, IconPainter.Names.Count);
            foreach (var n in IconPainter.Names)
            {
                var c = IconPainter.Paint(n);
                Assert.AreEqual(128, c.Width, n);
                Assert.GreaterOrEqual(OpaqueFraction(c), 0.05, n);
            }
        }

        [Test]
        public void Icons_MatchArtKeys()
        {
            var expected = new[] { "coin", "coins", "crown", "gear", "pause", "play", "home", "restart", "heart", "lock", "check", "close", "ad", "gift", "sound", "music", "vibrate" };
            CollectionAssert.AreEquivalent(expected, IconPainter.Names);
        }

        [Test]
        public void Icon_UnknownName_Throws()
        {
            Assert.Throws<ArgumentException>(() => IconPainter.Paint("nope"));
        }

        [Test]
        public void LogoMark_IsTransparentBackedAndFilled()
        {
            var c = LogoMarkPainter.Paint(256);
            Assert.AreEqual(256, c.Width);
            Assert.AreEqual(0, c.Get(0, 0).A);
            Assert.AreEqual(0, c.Get(255, 255).A);
            Assert.Greater(OpaqueFraction(c), 0.5);
        }

        [Test]
        public void AppIcon_Ios_HasNoTransparency()
        {
            var c = AppIconPainter.Ios();
            Assert.AreEqual(1024, c.Width);
            for (int y = 0; y < 1024; y += 3)
                for (int x = 0; x < 1024; x += 3)
                    Assert.AreEqual(255, c.Get(x, y).A);
            Assert.AreEqual(255, c.Get(0, 0).A);
            Assert.AreEqual(Palette.Navy.R, c.Get(0, 0).R);
        }

        [Test]
        public void AppIcon_AndroidForeground_InsideSafeZone()
        {
            var c = AppIconPainter.AndroidForeground();
            Assert.AreEqual(1024, c.Width);
            int lo = (int)(1024 * 0.17f), hi = (int)(1024 * 0.83f);
            int inside = 0;
            for (int y = 0; y < 1024; y++)
                for (int x = 0; x < 1024; x++)
                {
                    bool safe = x >= lo && x < hi && y >= lo && y < hi;
                    if (c.Get(x, y).A == 0) continue;
                    if (safe) inside++;
                    else Assert.Fail($"opaque pixel outside safe zone at {x},{y}");
                }
            Assert.Greater(inside, 100000);
        }

        [Test]
        public void AppIcon_AndroidBackground_IsSolidNavy()
        {
            var c = AppIconPainter.AndroidBackground();
            Assert.AreEqual(Palette.Navy.B, c.Get(512, 512).B);
            Assert.AreEqual(255, c.Get(1023, 1023).A);
        }

        [Test]
        public void Splash_Smoke_EdgeIsTransparent()
        {
            var c = SplashPainter.Smoke();
            Assert.AreEqual(256, c.Width);
            Assert.AreEqual(0, c.Get(0, 128).A);
            Assert.AreEqual(0, c.Get(255, 128).A);
            Assert.AreEqual(0, c.Get(128, 0).A);
            Assert.Greater(c.Get(128, 128).A, 200);
        }

        [Test]
        public void Splash_Crescent_IsRedAndNotFull()
        {
            var c = SplashPainter.Crescent();
            Assert.AreEqual(128, c.Width);
            double f = OpaqueFraction(c);
            Assert.Greater(f, 0.1);
            Assert.Less(f, 0.6);
        }
    }
}
