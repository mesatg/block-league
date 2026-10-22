namespace BlockLeague.Core
{
    public enum ShopButton
    {
        Buy,
        Equip,
        Equipped,
    }

    public readonly struct BuyCheck
    {
        public readonly bool CanAfford;
        public readonly int Price;
        public readonly int Shortfall;

        public BuyCheck(int price, int coins)
        {
            Price = price;
            CanAfford = coins >= price;
            Shortfall = CanAfford ? 0 : price - coins;
        }
    }

    /// <summary>
    /// Coin-shop rules (spec §4.3): Buy shows whenever the item is not owned; the screen asks for confirmation
    /// when affordable, otherwise sends the player to coin packs with the shortfall.
    /// </summary>
    public sealed class ShopService
    {
        private readonly Wallet _wallet;
        private readonly Inventory _inventory;

        public ShopService(Wallet wallet, Inventory inventory)
        {
            _wallet = wallet;
            _inventory = inventory;
        }

        public ShopButton ButtonFor(string id)
        {
            if (!_inventory.Owns(id)) return ShopButton.Buy;
            var category = CosmeticCatalog.ById(id).Category;
            return _inventory.Equipped(category) == id ? ShopButton.Equipped : ShopButton.Equip;
        }

        public BuyCheck CheckBuy(string id) => new BuyCheck(CosmeticCatalog.ById(id).Price, _wallet.Coins);

        /// <summary>Spends, grants and equips. False (and no change) when owned already or not affordable.</summary>
        public bool ConfirmBuy(string id)
        {
            var item = CosmeticCatalog.ById(id);
            if (_inventory.Owns(id)) return false;
            if (!CheckBuy(id).CanAfford) return false;

            // Spend before the equip event: a throwing subscriber must not leave the item unpaid. The wallet save
            // (Wallet.Changed) still comes after the grant and the equip, so it contains the new item.
            _inventory.Grant(id);
            _inventory.EquipWithoutEvent(id);
            if (item.Price > 0) _wallet.TrySpend(item.Price);
            _inventory.RaiseEquipped(id);
            return true;
        }
    }
}
