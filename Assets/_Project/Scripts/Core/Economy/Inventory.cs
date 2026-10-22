using System;

namespace BlockLeague.Core
{
    /// <summary>Owned and equipped cosmetics, one equipped item per category.</summary>
    public sealed class Inventory
    {
        private readonly PlayerState _state;

        /// <summary>Raised by <see cref="Equip"/> after the equipped item changed (named apart from the <see cref="Equipped"/> query).</summary>
        public event Action<CosmeticCategory, string> ItemEquipped;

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
            EquipWithoutEvent(id);
            RaiseEquipped(id);
        }

        /// <summary>Changes the equipped item but does not raise <see cref="ItemEquipped"/>; the caller raises it with <see cref="RaiseEquipped"/> once its own state is settled.</summary>
        public void EquipWithoutEvent(string id)
        {
            var item = CosmeticCatalog.ById(id);
            if (!Owns(id)) throw new InvalidOperationException($"Cannot equip '{id}': not owned.");

            if (item.Category == CosmeticCategory.Blocks) _state.EquippedBlocks = id;
            else _state.EquippedField = id;
        }

        public void RaiseEquipped(string id) => ItemEquipped?.Invoke(CosmeticCatalog.ById(id).Category, id);

        public string Equipped(CosmeticCategory category) =>
            category == CosmeticCategory.Blocks ? _state.EquippedBlocks : _state.EquippedField;
    }
}
