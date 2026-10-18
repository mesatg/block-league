using System;
using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class WalletTests
    {
        [Test]
        public void CreateNew_OwnsAndEquipsDefaults()
        {
            var s = PlayerState.CreateNew(new FakeClock().UtcNow);
            CollectionAssert.AreEquivalent(new[] { "blocks_classic", "field_grass" }, s.OwnedItems);
            Assert.AreEqual("blocks_classic", s.EquippedBlocks);
            Assert.AreEqual("field_grass", s.EquippedField);
            Assert.AreEqual(PlayerState.CurrentVersion, s.Version);
            Assert.IsNotNull(s.Daily);
            Assert.IsNotNull(s.Offers);
            Assert.IsNotNull(s.Ads);
            Assert.IsNotNull(s.Settings);
            Assert.IsNotNull(s.ProcessedTransactions);
            Assert.IsTrue(s.Settings.Sound && s.Settings.Music && s.Settings.Haptics);
        }

        [Test]
        public void CreateNew_SetsFirstOpen()
        {
            var clock = new FakeClock();
            Assert.AreEqual(clock.UtcNow.Ticks, PlayerState.CreateNew(clock.UtcNow).FirstOpenUtcTicks);
        }

        [Test]
        public void Add_IncreasesAndRaisesChanged()
        {
            var wallet = new Wallet(PlayerState.CreateNew(DateTime.UtcNow));
            int raised = -1;
            wallet.Changed += c => raised = c;

            wallet.Add(40);

            Assert.AreEqual(40, wallet.Coins);
            Assert.AreEqual(40, raised);
        }

        [Test]
        public void TrySpend_Enough_Deducts()
        {
            var wallet = new Wallet(PlayerState.CreateNew(DateTime.UtcNow));
            wallet.Add(100);
            Assert.IsTrue(wallet.TrySpend(60));
            Assert.AreEqual(40, wallet.Coins);
        }

        [Test]
        public void TrySpend_Short_ReturnsFalseUnchanged()
        {
            var wallet = new Wallet(PlayerState.CreateNew(DateTime.UtcNow));
            wallet.Add(10);
            bool raised = false;
            wallet.Changed += _ => raised = true;

            Assert.IsFalse(wallet.TrySpend(11));
            Assert.AreEqual(10, wallet.Coins);
            Assert.IsFalse(raised);
        }

        [TestCase(0)]
        [TestCase(-5)]
        public void Add_NonPositive_Throws(int amount)
        {
            var wallet = new Wallet(PlayerState.CreateNew(DateTime.UtcNow));
            Assert.Throws<ArgumentOutOfRangeException>(() => wallet.Add(amount));
            Assert.Throws<ArgumentOutOfRangeException>(() => wallet.TrySpend(amount));
        }
    }
}
