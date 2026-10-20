using System.Collections.Generic;
using BlockLeague.Core;
using BlockLeague.Data;
using BlockLeague.Game;
using UnityEngine;
using UnityEngine.UI;

namespace BlockLeague.UI
{
    /// <summary>The real art of a shop item: a block skin shows its five sport blocks, a field shows its pitch.</summary>
    public static class CosmeticPreview
    {
        public const int SportCount = 5;
        public const float BlockSize = 56f;
        public const float BlockGap = 4f;
        public const float FieldSize = 170f;

        /// <summary>Width and height <see cref="Build"/> gives the preview of an item.</summary>
        public static Vector2 SizeOf(CosmeticItem item) => item.Category == CosmeticCategory.Fields
            ? new Vector2(FieldSize, FieldSize)
            : new Vector2(SportCount * BlockSize + (SportCount - 1) * BlockGap, BlockSize);

        /// <param name="art">May be null (no generated art): the images fall back to plain squares.</param>
        /// <param name="fallbackColors">Sport colours for those placeholder squares.</param>
        public static RectTransform Build(Transform parent, CosmeticItem item, ArtLibrary art, IReadOnlyList<Color> fallbackColors = null)
        {
            var root = UiFactory.Group(parent, "Preview");
            root.sizeDelta = SizeOf(item);

            if (item.Category == CosmeticCategory.Fields)
            {
                var field = UiFactory.Image(root, "Field", ArtSprites.Resolve(art != null ? art.Field(item.Id) : null), Color.white);
                field.raycastTarget = false;
                UiFactory.Stretch((RectTransform)field.transform);
                return root;
            }

            for (int sport = 0; sport < SportCount; sport++)
            {
                var sprite = ArtSprites.Resolve(art != null ? art.Block(item.Id, sport) : null);
                bool placeholder = ArtSprites.IsPlaceholder(sprite);
                var tint = placeholder && fallbackColors != null && sport < fallbackColors.Count ? fallbackColors[sport] : Color.white;
                var block = UiFactory.Image(root, $"Block{sport}", sprite, tint);
                block.raycastTarget = false;
                UiFactory.At(block, new Vector2(0f, 0.5f), new Vector2(BlockSize / 2f + sport * (BlockSize + BlockGap), 0f),
                    new Vector2(BlockSize, BlockSize));
            }
            return root;
        }
    }
}
