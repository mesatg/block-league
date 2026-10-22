using System.Collections.Generic;
using BlockLeague.Art;
using BlockLeague.Data;
using BlockLeague.Game;
using NUnit.Framework;
using UnityEngine;

namespace BlockLeague.Core.Tests
{
    public class CosmeticLookCacheTests
    {
        private static ArtLibrary MakeLibrary(params string[] skins)
        {
            var lib = ScriptableObject.CreateInstance<ArtLibrary>();
            var list = new List<ArtLibrary.Entry>();
            foreach (var skin in skins)
                for (int sport = 0; sport < 5; sport++)
                {
                    var tex = new Texture2D(4, 4);
                    list.Add(new ArtLibrary.Entry { key = ArtKeys.Block(skin, sport), sprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f)) });
                }
            lib.SetEntries(list);
            return lib;
        }

        [Test]
        public void Block_SameInstanceUntilTheSkinChanges()
        {
            var state = PlayerState.CreateNew(new FakeClock().UtcNow);
            var inventory = new Inventory(state);
            inventory.Grant("blocks_neon");
            var lib = MakeLibrary("blocks_classic", "blocks_neon");
            using var look = new CosmeticLook(inventory, lib);

            var first = look.Block(2);
            Assert.AreSame(first, look.Block(2));
            Assert.AreSame(lib.Get(ArtKeys.Block("blocks_classic", 2)), first);

            inventory.Equip("blocks_neon");
            var neon = look.Block(2);
            Assert.AreNotSame(first, neon);
            Assert.AreSame(lib.Get(ArtKeys.Block("blocks_neon", 2)), neon);
            Assert.AreSame(neon, look.Block(2));
        }
    }
}
