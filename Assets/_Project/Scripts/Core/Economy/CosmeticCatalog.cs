using System.Collections.Generic;

namespace BlockLeague.Core
{
    public enum CosmeticCategory
    {
        Blocks,
        Fields,
    }

    public sealed class CosmeticItem
    {
        public string Id { get; }
        public string DisplayName { get; }
        public CosmeticCategory Category { get; }
        public int Price { get; }
        public bool IsDefault { get; }

        public CosmeticItem(string id, string displayName, CosmeticCategory category, int price, bool isDefault = false)
        {
            Id = id;
            DisplayName = displayName;
            Category = category;
            Price = price;
            IsDefault = isDefault;
        }
    }

    /// <summary>v1 cosmetics and their coin prices (spec §4.3).</summary>
    public static class CosmeticCatalog
    {
        public static IReadOnlyList<CosmeticItem> All { get; } = new[]
        {
            new CosmeticItem(PlayerState.DefaultBlocks, "Classic", CosmeticCategory.Blocks, 0, isDefault: true),
            new CosmeticItem("blocks_neon", "Neon", CosmeticCategory.Blocks, 1500),
            new CosmeticItem("blocks_retro", "Retro Pixel", CosmeticCategory.Blocks, 2500),
            new CosmeticItem("blocks_gold", "Gold Trophy", CosmeticCategory.Blocks, 6000),
            new CosmeticItem(PlayerState.DefaultField, "Grass Pitch", CosmeticCategory.Fields, 0, isDefault: true),
            new CosmeticItem("field_hardwood", "Hardwood Court", CosmeticCategory.Fields, 1500),
            new CosmeticItem("field_clay", "Clay Court", CosmeticCategory.Fields, 2500),
            new CosmeticItem("field_night", "Night Stadium", CosmeticCategory.Fields, 4000),
        };

        public static CosmeticItem ById(string id)
        {
            foreach (var item in All)
                if (item.Id == id) return item;
            throw new KeyNotFoundException($"Unknown cosmetic '{id}'.");
        }

        public static bool Exists(string id)
        {
            foreach (var item in All)
                if (item.Id == id) return true;
            return false;
        }
    }
}
