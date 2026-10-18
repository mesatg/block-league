using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class IapRewardsTests
    {
        private PlayerState _state;
        private Wallet _wallet;
        private Inventory _inventory;
        private IapRewards _iap;

        [SetUp]
        public void SetUp()
        {
            _state = PlayerState.CreateNew(new FakeClock().UtcNow);
            _wallet = new Wallet(_state);
            _inventory = new Inventory(_state);
            _iap = new IapRewards(_state, _wallet, _inventory);
        }

        [TestCase("coins_500", 500)]
        [TestCase("coins_1500", 1500)]
        [TestCase("coins_5000", 5000)]
        [TestCase("coins_12000", 12000)]
        public void Apply_CoinPack_AddsCoins(string product, int coins)
        {
            Assert.AreEqual(GrantResult.Granted, _iap.Apply(product, "t1"));
            Assert.AreEqual(coins, _wallet.Coins);
        }

        [Test]
        public void Apply_RemoveAds_SetsFlag()
        {
            _iap.Apply("remove_ads", "t1");
            Assert.IsTrue(_state.RemoveAds);
            Assert.AreEqual(0, _wallet.Coins);
            Assert.IsTrue(_iap.IsOwnedNonConsumable("remove_ads"));
        }

        [Test]
        public void Apply_StarterPack_GrantsAllParts()
        {
            _iap.Apply("starter_pack", "t1");
            Assert.IsTrue(_state.RemoveAds);
            Assert.AreEqual(1000, _wallet.Coins);
            Assert.IsTrue(_inventory.Owns("blocks_neon"));
            Assert.AreEqual("blocks_classic", _state.EquippedBlocks, "granted skins are not auto-equipped");
            Assert.IsTrue(_state.Offers.StarterPackBought);
            Assert.IsTrue(_iap.IsOwnedNonConsumable("starter_pack"));
        }

        [Test]
        public void Apply_ChampionPack_SkipsOwnedNeon_StillGivesCoins()
        {
            _inventory.Grant("blocks_neon");
            _iap.Apply("champion_pack", "t1");
            Assert.AreEqual(4000, _wallet.Coins);
            Assert.IsTrue(_inventory.Owns("blocks_gold"));
            Assert.IsTrue(_state.RemoveAds);
            Assert.IsFalse(_state.Offers.StarterPackBought);
        }

        [Test]
        public void Apply_SameTransactionTwice_GrantsOnce()
        {
            Assert.AreEqual(GrantResult.Granted, _iap.Apply("coins_1500", "tx-42"));
            Assert.AreEqual(GrantResult.AlreadyProcessed, _iap.Apply("coins_1500", "tx-42"));
            Assert.AreEqual(1500, _wallet.Coins);
        }

        [Test]
        public void Apply_WhenCoinsChange_TransactionAndEntitlementsAlreadyRecorded()
        {
            // The profile saves on Wallet.Changed, so everything else must already be in the state by then.
            bool consistent = false;
            _wallet.Changed += _ => consistent = _state.ProcessedTransactions.Contains("tx-7")
                                                 && _state.RemoveAds && _inventory.Owns("blocks_neon") && _state.Offers.StarterPackBought;
            _iap.Apply("starter_pack", "tx-7");
            Assert.IsTrue(consistent);
        }

        [Test]
        public void Apply_UnknownProduct_NoChange()
        {
            Assert.AreEqual(GrantResult.UnknownProduct, _iap.Apply("gems_9000", "t1"));
            Assert.AreEqual(0, _wallet.Coins);
            Assert.IsEmpty(_state.ProcessedTransactions);
        }

        [Test]
        public void Restore_ChampionPack_NoCoins()
        {
            _iap.Restore("champion_pack");
            Assert.AreEqual(0, _wallet.Coins);
            Assert.IsTrue(_state.RemoveAds);
            Assert.IsTrue(_inventory.Owns("blocks_neon"));
            Assert.IsTrue(_inventory.Owns("blocks_gold"));
        }

        [Test]
        public void Restore_Twice_Idempotent()
        {
            _iap.Restore("starter_pack");
            _iap.Restore("starter_pack");
            Assert.AreEqual(0, _wallet.Coins);
            Assert.AreEqual(3, _state.OwnedItems.Count);
            Assert.IsTrue(_state.Offers.StarterPackBought);
        }

        [Test]
        public void Restore_CoinPack_DoesNothing()
        {
            _iap.Restore("coins_500");
            Assert.AreEqual(0, _wallet.Coins);
        }

        [Test]
        public void ProcessedTransactions_CappedAt200()
        {
            for (int i = 0; i < 250; i++) _iap.Apply("coins_500", "t" + i);
            Assert.AreEqual(200, _state.ProcessedTransactions.Count);
            Assert.AreEqual("t249", _state.ProcessedTransactions[199]);
            Assert.AreEqual(GrantResult.AlreadyProcessed, _iap.Apply("coins_500", "t249"));
        }
    }
}
