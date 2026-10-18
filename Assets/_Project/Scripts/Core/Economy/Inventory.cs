using System;

namespace BlockLeague.Core
{
    /// <summary>Owned and equipped cosmetics, one equipped item per category.</summary>
    public sealed class Inventory
    {
        private readonly PlayerState _state;

        public Inventory(PlayerState state)
        {
            _state = state;
        }

        public bool Owns(string id) => _state.OwnedItems.Contains(id);

        /// <returns>False when the item was already owned.</returns>
        public bool Grant(string id)
        {
            CosmeticCatalog.ById(id); // validates the id
            if (Owns(id)) return false;
            _state.OwnedItems.Add(id);
            return true;
        }

        public void Equip(string id)
        {
            var item = CosmeticCatalog.ById(id);
            if (!Owns(id)) throw new InvalidOperationException($"Cannot equip '{id}': not owned.");

            if (item.Category == CosmeticCategory.Blocks) _state.EquippedBlocks = id;
            else _state.EquippedField = id;
        }

        public string Equipped(CosmeticCategory category) =>
            category == CosmeticCategory.Blocks ? _state.EquippedBlocks : _state.EquippedField;
    }
}
