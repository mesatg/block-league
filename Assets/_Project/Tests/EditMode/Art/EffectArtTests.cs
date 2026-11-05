using System;
using System.Linq;
using NUnit.Framework;

namespace BlockLeague.Art.Tests
{
    public class EffectArtTests
    {
        static readonly string[] Expected =
        {
            "spark", "star", "confetti_a", "confetti_b", "confetti_c", "dust", "trail", "net", "hoop", "flash", "ring", "bat", "vnet",
        };

        static int Opaque(RgbaCanvas c)
        {
            int n = 0;
            for (int y = 0; y < c.Height; y++)
                for (int x = 0; x < c.Width; x++)
                    if (c.Get(x, y).A > 0) n++;
            return n;
        }

        [Test]
        public void Fx_Names_AreTheAgreedSet()
        {
            CollectionAssert.AreEqual(Expected, EffectPainter.Names.ToArray());
            Assert.AreEqual("fx/spark", ArtKeys.Fx("spark"));
        }

        [Test]
        public void Fx_EveryName_PaintsNonEmpty_Deterministic()
        {
            foreach (var name in EffectPainter.Names)
            {
                var a = EffectPainter.Paint(name);
                var b = EffectPainter.Paint(name);
                Assert.Greater(Opaque(a), 0, name);
                Assert.Less(Opaque(a), a.Width * a.Height, name + " must keep transparent corners");
                Assert.AreEqual(0, a.Get(0, 0).A, name + " corner");
                CollectionAssert.AreEqual(PngEncoder.Encode(a), PngEncoder.Encode(b), name);
            }
        }

        [Test]
        public void Fx_Sizes_FollowTheBrief()
        {
            foreach (var name in EffectPainter.Names)
            {
                int expected = name == "net" || name == "hoop" ? 256 : name == "flash" ? 128 : 64;
                var c = EffectPainter.Paint(name);
                if (name == "bat" || name == "vnet") // wide strips: 256 x 64
                {
                    Assert.AreEqual(256, c.Width, name);
                    Assert.AreEqual(64, c.Height, name);
                    continue;
                }
                Assert.AreEqual(expected, c.Width, name);
                Assert.AreEqual(expected, c.Height, name);
            }
        }

        [Test]
        public void Fx_Glyphs_AreWhiteOrLightGrey()
        {
            foreach (var name in EffectPainter.Names)
            {
                var c = EffectPainter.Paint(name);
                for (int y = 0; y < c.Height; y++)
                    for (int x = 0; x < c.Width; x++)
                    {
                        var p = c.Get(x, y);
                        if (p.A == 0) continue;
                        Assert.GreaterOrEqual(Math.Min(p.R, Math.Min(p.G, p.B)), 200, $"{name} {x},{y}");
                    }
            }
        }

        [Test]
        public void Fx_UnknownName_Throws()
        {
            Assert.Throws<ArgumentException>(() => EffectPainter.Paint("nope"));
            Assert.Throws<ArgumentException>(() => EffectPainter.Paint(null));
        }
    }
}
