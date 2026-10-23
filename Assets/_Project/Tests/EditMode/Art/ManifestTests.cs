using System.Collections.Generic;
using System.Linq;
using BlockLeague.Core;
using NUnit.Framework;

namespace BlockLeague.Art.Tests
{
    public class ManifestTests
    {
        static IReadOnlyList<ArtEntry> Build() => ArtManifest.Build(Palette.Sports);

        [Test]
        public void Manifest_HasEverySkinSportAndField()
        {
            var keys = new HashSet<string>(Build().Select(e => e.Key));
            foreach (var skin in Palette.SkinIds)
                for (int sport = 0; sport < 5; sport++)
                    Assert.IsTrue(keys.Contains(ArtKeys.Block(skin, sport)), skin + " " + sport);
            foreach (var field in Palette.FieldIds)
                Assert.IsTrue(keys.Contains(ArtKeys.Field(field)), field);
            foreach (var icon in IconPainter.Names)
                Assert.IsTrue(keys.Contains(ArtKeys.Icon(icon)), icon);
            foreach (var color in new[] { "green", "blue", "red", "gold", "gray" })
                Assert.IsTrue(keys.Contains(ArtKeys.Button(color)), color);
            foreach (var key in new[] { ArtKeys.CellEmpty, ArtKeys.BoardFrame, ArtKeys.LineGlow, ArtKeys.Panel, ArtKeys.Card,
                         ArtKeys.Pill, ArtKeys.Circle, ArtKeys.LogoMark, ArtKeys.SplashSmoke, ArtKeys.SplashCrescent })
                Assert.IsTrue(keys.Contains(key), key);
            foreach (var fx in EffectPainter.Names)
                Assert.IsTrue(keys.Contains(ArtKeys.Fx(fx)), fx);
            Assert.AreEqual(70, Build().Count);
        }

        [Test]
        public void Manifest_KeysAndPathsUnique()
        {
            var entries = Build();
            Assert.AreEqual(entries.Count, entries.Select(e => e.Key).Distinct().Count());
            Assert.AreEqual(entries.Count, entries.Select(e => e.Path.ToLowerInvariant()).Distinct().Count());
            foreach (var e in entries) Assert.IsTrue(e.Path.EndsWith(".png"), e.Path);
        }

        [Test]
        public void Manifest_BordersSmallerThanHalfSize()
        {
            foreach (var e in Build())
            {
                var c = e.Paint();
                Assert.Less(e.BorderLeft + e.BorderRight, c.Width, e.Key);
                Assert.Less(e.BorderBottom + e.BorderTop, c.Height, e.Key);
                Assert.GreaterOrEqual(System.Math.Min(System.Math.Min(e.BorderLeft, e.BorderRight), System.Math.Min(e.BorderBottom, e.BorderTop)), 0, e.Key);
            }
        }

        [Test]
        public void Manifest_AtlasFollowsFolder()
        {
            foreach (var e in Build())
            {
                if (e.Path.StartsWith("Art/Generated/Game/")) Assert.AreEqual(ArtAtlas.Game, e.Atlas, e.Key);
                else if (e.Path.StartsWith("Art/Generated/Ui/")) Assert.AreEqual(ArtAtlas.Ui, e.Atlas, e.Key);
                else Assert.AreEqual(ArtAtlas.None, e.Atlas, e.Key);
            }
        }

        [Test]
        public void Manifest_WrongSportCount_Throws()
        {
            Assert.Throws<System.ArgumentException>(() => ArtManifest.Build(new[] { Palette.Sports[0] }));
        }

        [Test]
        public void Manifest_IdsMatchCosmeticCatalog()
        {
            var skins = CosmeticCatalog.All.Where(i => i.Category == CosmeticCategory.Blocks).Select(i => i.Id).OrderBy(s => s);
            var fields = CosmeticCatalog.All.Where(i => i.Category == CosmeticCategory.Fields).Select(i => i.Id).OrderBy(s => s);
            CollectionAssert.AreEqual(skins, Palette.SkinIds.OrderBy(s => s));
            CollectionAssert.AreEqual(fields, Palette.FieldIds.OrderBy(s => s));
        }
    }
}
