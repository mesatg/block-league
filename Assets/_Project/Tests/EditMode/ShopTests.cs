using System;
using System.Linq;
using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class ShopTests
    {
        private PlayerState _state;
        private Wallet _wallet;
        private Inventory _inventory;
        private ShopService _shop;

        [SetUp]
        public void SetUp()
        {
            _state = PlayerState.CreateNew(new FakeClock().UtcNow);
            _wallet = new Wallet(_state);
            _inventory = new Inventory(_state);
            _shop = new ShopService(_wallet, _inventory);
        }

        [Test]
        public void Catalog_HasSpecPrices()
        {
            var expected = new (string id, CosmeticCategory cat, int price, bool def)[]
            {
                ("blocks_classic", CosmeticCategory.Blocks, 0, true),
                ("blocks_neon", CosmeticCategory.Blocks, 1500, false),
                ("blocks_retro", CosmeticCategory.Blocks, 2500, false),
                ("blocks_gold", CosmeticCategory.Blocks, 6000, false),
                ("field_grass", CosmeticCategory.Fields, 0, true),
                ("field_hardwood", CosmeticCategory.Fields, 1500, false),
                ("field_clay", CosmeticCategory.Fields, 2500, false),
                ("field_night", CosmeticCategory.Fields, 4000, false),
            };
            Assert.AreEqual(expected.Length, CosmeticCatalog.All.Count);
            foreach (var (id, cat, price, def) in expected)
            {
                var item = CosmeticCatalog.ById(id);
                Assert.AreEqual(cat, item.Category, id);
                Assert.AreEqual(price, item.Price, id);
                Assert.AreEqual(def, item.IsDefault, id);
            }
        }

        [TestCase("blocks_classic", "Classic")]
        [TestCase("blocks_neon", "Neon")]
        [TestCase("blocks_retro", "Retro Pixel")]
        [TestCase("blocks_gold", "Gold Trophy")]
        [TestCase("field_grass", "Grass Pitch")]
        [TestCase("field_hardwood", "Hardwood Court")]
        [TestCase("field_clay", "Clay Court")]
        [TestCase("field_night", "Night Stadium")]
        public void Catalog_HasDisplayNames(string id, string name)
        {
            Assert.AreEqual(name, CosmeticCatalog.ById(id).DisplayName);
        }

        [Test]
        public void ButtonFor_NotOwned_Buy() => Assert.AreEqual(ShopButton.Buy, _shop.ButtonFor("blocks_neon"));

        [Test]
        public void ButtonFor_OwnedNotEquipped_Equip()
        {
            _inventory.Grant("blocks_neon");
            Assert.AreEqual(ShopButton.Equip, _shop.ButtonFor("blocks_neon"));
        }

        [Test]
        public void ButtonFor_Equipped_Equipped() => Assert.AreEqual(ShopButton.Equipped, _shop.ButtonFor("blocks_classic"));

        [Test]
        public void CheckBuy_OneShort_ShortfallOne()
        {
            _wallet.Add(1499);
            var check = _shop.CheckBuy("blocks_neon");
            Assert.IsFalse(check.CanAfford);
            Assert.AreEqual(1500, check.Price);
            Assert.AreEqual(1, check.Shortfall);
        }

        [Test]
        public void CheckBuy_Affordable_NoShortfall()
        {
            _wallet.Add(2000);
            var check = _shop.CheckBuy("blocks_neon");
            Assert.IsTrue(check.CanAfford);
            Assert.AreEqual(0, check.Shortfall);
        }

        [Test]
        public void ConfirmBuy_ExactBalance_LeavesZero()
        {
            _wallet.Add(1500);
            Assert.IsTrue(_shop.ConfirmBuy("blocks_neon"));
            Assert.AreEqual(0, _wallet.Coins);
            Assert.IsTrue(_inventory.Owns("blocks_neon"));
            Assert.AreEqual("blocks_neon", _inventory.Equipped(CosmeticCategory.Blocks));
        }

        [Test]
        public void ConfirmBuy_WhenCoinsChange_ItemAlreadyOwnedAndEquipped()
        {
            _wallet.Add(1500);
            bool consistent = false;
            _wallet.Changed += _ => consistent = _inventory.Owns("blocks_neon") && _inventory.Equipped(CosmeticCategory.Blocks) == "blocks_neon";
            _shop.ConfirmBuy("blocks_neon");
            Assert.IsTrue(consistent);
        }

        [Test]
        public void ConfirmBuy_EquipSubscriberThrows_ItemIsPaidFor()
        {
            _wallet.Add(1500);
            _inventory.ItemEquipped += (_, __) => throw new InvalidOperationException("subscriber");
            Assert.Throws<InvalidOperationException>(() => _shop.ConfirmBuy("blocks_neon"));
            Assert.AreEqual(0, _wallet.Coins, "never granted-but-unpaid");
            Assert.IsTrue(_inventory.Owns("blocks_neon"));
        }

        [Test]
        public void ConfirmBuy_NotAffordable_NoChange()
        {
            _wallet.Add(100);
            Assert.IsFalse(_shop.ConfirmBuy("field_night"));
            Assert.AreEqual(100, _wallet.Coins);
            Assert.IsFalse(_inventory.Owns("field_night"));
            Assert.AreEqual("field_grass", _inventory.Equipped(CosmeticCategory.Fields));
        }

        [Test]
        public void ConfirmBuy_AlreadyOwned_NoCharge()
        {
            _inventory.Grant("blocks_neon");
            _wallet.Add(5000);
            Assert.IsFalse(_shop.ConfirmBuy("blocks_neon"));
            Assert.AreEqual(5000, _wallet.Coins);
        }

        [Test]
        public void Grant_Twice_ReturnsFalseSecondTime()
        {
            Assert.IsTrue(_inventory.Grant("blocks_gold"));
            Assert.IsFalse(_inventory.Grant("blocks_gold"));
            Assert.AreEqual(1, _state.OwnedItems.Count(i => i == "blocks_gold"));
        }

        [Test]
        public void Equip_NotOwned_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => _inventory.Equip("field_clay"));
        }

        [Test]
        public void Equip_SwitchesOnlyItsCategory()
        {
            _inventory.Grant("field_clay");
            _inventory.Equip("field_clay");
            Assert.AreEqual("field_clay", _inventory.Equipped(CosmeticCategory.Fields));
            Assert.AreEqual("blocks_classic", _inventory.Equipped(CosmeticCategory.Blocks));
        }

        [Test]
        public void Equip_RaisesItemEquippedWithCategoryAndId()
        {
            _inventory.Grant("field_clay");
            var raised = new System.Collections.Generic.List<(CosmeticCategory, string)>();
            _inventory.ItemEquipped += (c, id) =>
            {
                raised.Add((c, id));
                Assert.AreEqual("field_clay", _inventory.Equipped(c), "raised after the state changed");
            };
            _inventory.Equip("field_clay");
            Assert.AreEqual(new[] { (CosmeticCategory.Fields, "field_clay") }, raised.ToArray());
        }

        [Test]
        public void Equip_NotOwned_DoesNotRaise()
        {
            int raised = 0;
            _inventory.ItemEquipped += (c, id) => raised++;
            Assert.Throws<InvalidOperationException>(() => _inventory.Equip("field_clay"));
            Assert.AreEqual(0, raised);
        }

        [TestCase(1, "coins_500")]
        [TestCase(500, "coins_500")]
        [TestCase(700, "coins_1500")]
        [TestCase(4000, "coins_5000")]
        [TestCase(50000, "coins_12000")]
        public void SmallestCovering(int shortfall, string expected)
        {
            Assert.AreEqual(expected, CoinPacks.SmallestCovering(shortfall));
        }
    }
}
