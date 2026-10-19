using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class IapCatalogTests
    {
        [Test]
        public void Catalog_HasSpecProductsAndKinds()
        {
            var expected = new Dictionary<string, ProductKind>
            {
                { "coins_500", ProductKind.Consumable },
                { "coins_1500", ProductKind.Consumable },
                { "coins_5000", ProductKind.Consumable },
                { "coins_12000", ProductKind.Consumable },
                { "remove_ads", ProductKind.NonConsumable },
                { "starter_pack", ProductKind.NonConsumable },
                { "champion_pack", ProductKind.NonConsumable },
            };
            Assert.AreEqual(expected.Count, IapCatalog.Products.Count);
            foreach (var p in IapCatalog.Products)
            {
                Assert.IsTrue(expected.TryGetValue(p.Id, out var kind), p.Id);
                Assert.AreEqual(kind, p.Kind, p.Id);
            }
        }

        [Test]
        public void Catalog_IdsMatchIapRewards()
        {
            foreach (var p in IapCatalog.Products)
            {
                var state = PlayerState.CreateNew(new FakeClock().UtcNow);
                var rewards = new IapRewards(state, new Wallet(state), new Inventory(state));
                Assert.AreNotEqual(GrantResult.UnknownProduct, rewards.Apply(p.Id, "tx-" + p.Id), p.Id);
            }
        }

        [Test]
        public void Catalog_IdsAreUnique()
        {
            Assert.AreEqual(IapCatalog.Products.Count, IapCatalog.Products.Select(p => p.Id).Distinct().Count());
        }

        [Test]
        public void FallbackPrice_CoversEveryProduct()
        {
            foreach (var p in IapCatalog.Products) Assert.IsNotEmpty(IapCatalog.FallbackPrice(p.Id), p.Id);
            Assert.AreEqual("$0.99", IapCatalog.FallbackPrice("coins_500"));
            Assert.IsNull(IapCatalog.FallbackPrice("nope"));
        }

        [Test]
        public void OwnedNonConsumables_KeepsOnlyDistinctNonConsumableIds()
        {
            var owned = IapCatalog.OwnedNonConsumables(new[] { "coins_500", "remove_ads", "starter_pack", "remove_ads", "unknown", null });
            CollectionAssert.AreEqual(new[] { "remove_ads", "starter_pack" }, owned);
        }
    }

    public class IapPurchaseRouterTests
    {
        private IapPurchaseRouter _router;
        private readonly List<(string Product, string Tx)> _delivered = new List<(string, string)>();
        private readonly List<(PurchaseOutcome Outcome, string Tx)> _answers = new List<(PurchaseOutcome, string)>();

        [SetUp]
        public void SetUp()
        {
            _delivered.Clear();
            _answers.Clear();
            _router = new IapPurchaseRouter();
            _router.Delivered += (p, t) => _delivered.Add((p, t));
        }

        private void Begin(string product) => Assert.IsTrue(_router.Begin(product, (o, t) => _answers.Add((o, t))));

        [Test]
        public void Pending_WithoutRequest_IsDeliveredThroughTheEvent()
        {
            _router.OnPending("coins_500", "tx1");
            CollectionAssert.AreEqual(new[] { ("coins_500", "tx1") }, _delivered);
        }

        [Test]
        public void Pending_ForTheActiveRequest_AnswersSuccessAndDoesNotRaiseTheEvent()
        {
            Begin("coins_500");
            _router.OnPending("coins_500", "tx1");
            CollectionAssert.AreEqual(new[] { (PurchaseOutcome.Success, "tx1") }, _answers);
            Assert.IsEmpty(_delivered);
        }

        [Test]
        public void Pending_ForAnotherProduct_IsDeliveredAndTheRequestStaysOpen()
        {
            Begin("coins_500");
            _router.OnPending("remove_ads", "tx9");
            CollectionAssert.AreEqual(new[] { ("remove_ads", "tx9") }, _delivered);
            Assert.IsEmpty(_answers);
            _router.OnPending("coins_500", "tx1");
            Assert.AreEqual(1, _answers.Count);
        }

        [Test]
        public void Pending_SameTransactionTwiceBeforeConfirm_IsHandedOutOnce()
        {
            _router.OnPending("coins_500", "tx1");
            _router.OnPending("coins_500", "tx1");
            Assert.AreEqual(1, _delivered.Count);
        }

        [Test]
        public void Pending_SameTransactionAfterConfirm_IsHandedOutAgain()
        {
            _router.OnPending("coins_500", "tx1");
            _router.OnConfirmed("tx1");
            _router.OnPending("coins_500", "tx1");
            Assert.AreEqual(2, _delivered.Count);
        }

        [Test]
        public void Failed_Cancelled_AnswersCancelled()
        {
            Begin("coins_500");
            _router.OnFailed("coins_500", true);
            CollectionAssert.AreEqual(new[] { (PurchaseOutcome.Cancelled, (string)null) }, _answers);
        }

        [Test]
        public void Failed_Other_AnswersFailed()
        {
            Begin("coins_500");
            _router.OnFailed("coins_500", false);
            CollectionAssert.AreEqual(new[] { (PurchaseOutcome.Failed, (string)null) }, _answers);
        }

        [Test]
        public void Failed_ForAnotherProduct_IsIgnored()
        {
            Begin("coins_500");
            _router.OnFailed("remove_ads", false);
            Assert.IsEmpty(_answers);
        }

        [Test]
        public void Deferred_AnswersPending_AndLaterApprovalArrivesAsDelivery()
        {
            Begin("coins_500");
            _router.OnDeferred("coins_500");
            CollectionAssert.AreEqual(new[] { (PurchaseOutcome.Pending, (string)null) }, _answers);
            _router.OnPending("coins_500", "tx1");
            Assert.AreEqual(1, _answers.Count);
            CollectionAssert.AreEqual(new[] { ("coins_500", "tx1") }, _delivered);
        }

        [Test]
        public void Begin_WhileBusy_IsRefused_AndFreedAfterTheAnswer()
        {
            Begin("coins_500");
            Assert.IsFalse(_router.Begin("remove_ads", (o, t) => { }));
            _router.OnFailed("coins_500", true);
            Assert.IsTrue(_router.Begin("remove_ads", (o, t) => { }));
        }

        [Test]
        public void Request_IsAnsweredExactlyOnce()
        {
            Begin("coins_500");
            _router.OnPending("coins_500", "tx1");
            _router.OnFailed("coins_500", false);
            _router.OnDeferred("coins_500");
            Assert.AreEqual(1, _answers.Count);
        }
    }
}
