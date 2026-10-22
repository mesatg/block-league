using System;
using System.Collections.Generic;
using BlockLeague.Art;
using BlockLeague.Core;
using BlockLeague.Data;
using UnityEngine;

namespace BlockLeague.Game
{
    /// <summary>
    /// What the game draws with: the equipped block skin and field, read from the inventory. An id the catalog does not
    /// know (old build, hand-edited save) resolves to the default without touching the save. A missing art library or
    /// sprite resolves to the placeholder square, tinted with the sport colour.
    /// </summary>
    public sealed class CosmeticLook : IDisposable
    {
        private readonly Inventory _inventory;
        private readonly ArtLibrary _art;
        private readonly IReadOnlyList<Color> _fallbackColors;
        // The resolved block sprites of the equipped skin, so a drag does not look them up (and build the key strings) every frame.
        private readonly Sprite[] _blockCache = new Sprite[BlockSports];
        private string _cachedSkin;

        private const int BlockSports = 5;

        /// <param name="art">May be null (a clone without the generated art).</param>
        /// <param name="fallbackColors">Sport colours used to tint placeholder squares.</param>
        public CosmeticLook(Inventory inventory, ArtLibrary art, IReadOnlyList<Color> fallbackColors = null)
        {
            _inventory = inventory;
            _art = art;
            _fallbackColors = fallbackColors;
            _inventory.ItemEquipped += OnEquipped;
        }

        /// <summary>Raised after the equipped skin or field changed.</summary>
        public event Action Changed;

        public string SkinId => Known(_inventory.Equipped(CosmeticCategory.Blocks), CosmeticCategory.Blocks, PlayerState.DefaultBlocks);
        public string FieldId => Known(_inventory.Equipped(CosmeticCategory.Fields), CosmeticCategory.Fields, PlayerState.DefaultField);

        public Sprite Block(int sport)
        {
            if (sport < 0 || sport >= BlockSports) return ArtSprites.Resolve(_art != null ? _art.Block(SkinId, sport) : null);
            string equipped = _inventory.Equipped(CosmeticCategory.Blocks);
            if (equipped != _cachedSkin) ClearBlockCache(equipped);
            return _blockCache[sport] ??= ArtSprites.Resolve(_art != null ? _art.Block(SkinId, sport) : null);
        }

        public Sprite Field => ArtSprites.Resolve(_art != null ? _art.Field(FieldId) : null);
        public Sprite Cell => ArtSprites.Resolve(Get(ArtKeys.CellEmpty));
        public Sprite Frame => ArtSprites.Resolve(Get(ArtKeys.BoardFrame));
        public Sprite Glow => ArtSprites.Resolve(Get(ArtKeys.LineGlow));

        public Color Background
        {
            get
            {
                var c = Palette.FieldBackground(FieldId);
                return new Color32(c.R, c.G, c.B, 255);
            }
        }

        /// <summary>The empty-cell tint.</summary>
        public static Color EmptyCellTint
        {
            get
            {
                var c = Palette.EmptyCell;
                return new Color32(c.R, c.G, c.B, c.A);
            }
        }

        /// <summary>White for generated art; the sport colour for a placeholder square.</summary>
        public Color BlockTint(int sport) =>
            ArtSprites.IsPlaceholder(Block(sport)) && _fallbackColors != null && sport < _fallbackColors.Count ? _fallbackColors[sport] : Color.white;

        /// <summary>World size of a cell sprite: the sprite already carries its own gap, a placeholder square needs the inset.</summary>
        public float CellScale(Sprite sprite, float inset) => ArtSprites.IsPlaceholder(sprite) ? inset : 1f;

        public void Dispose() => _inventory.ItemEquipped -= OnEquipped;

        private Sprite Get(string key) => _art != null ? _art.Get(key) : null;

        private void ClearBlockCache(string equipped)
        {
            Array.Clear(_blockCache, 0, _blockCache.Length);
            _cachedSkin = equipped;
        }

        private void OnEquipped(CosmeticCategory category, string id)
        {
            ClearBlockCache(null);
            Changed?.Invoke();
        }

        private static string Known(string id, CosmeticCategory category, string fallback) =>
            id != null && CosmeticCatalog.Exists(id) && CosmeticCatalog.ById(id).Category == category ? id : fallback;
    }
}
