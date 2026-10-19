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
            _router.SetStoreOwned(null); // the launch purchase fetch answered: nothing owned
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
        public void Disconnect_FailsTheOpenCall_AndFreesTheRouter()
        {
            Begin("coins_500");
            _router.OnDisconnected();
            CollectionAssert.AreEqual(new[] { (PurchaseOutcome.Failed, (string)null) }, _answers);
            Assert.IsFalse(_router.Busy);
            Assert.IsTrue(_router.Begin("coins_500", (o, t) => { }));
        }

        [Test]
        public void Disconnect_WithoutOpenCall_DoesNothing()
        {
            _router.OnDisconnected();
            Assert.IsEmpty(_answers);
            Assert.IsEmpty(_delivered);
        }

        [Test]
        public void Disconnect_ThenLateOrder_ArrivesAsDelivery()
        {
            Begin("coins_500");
            _router.OnDisconnected();
            _router.OnPending("coins_500", "tx1");
            CollectionAssert.AreEqual(new[] { ("coins_500", "tx1") }, _delivered);
            Assert.AreEqual(1, _answers.Count);
        }

        [Test]
        public void Restored_NonConsumable_IsRaisedAsRestore_NotAsPurchase()
        {
            var restored = new List<(string, string)>();
            _router.Restored += (p, t) => restored.Add((p, t));
            _router.OnPending("starter_pack", "tx1", true);
            CollectionAssert.AreEqual(new[] { ("starter_pack", "tx1") }, restored);
            Assert.IsEmpty(_delivered);
        }

        [Test]
        public void Restored_IsHandedOutOnceUntilConfirmed()
        {
            int restored = 0;
            _router.Restored += (p, t) => restored++;
            _router.OnPending("starter_pack", "tx1", true);
            _router.OnPending("starter_pack", "tx1", true);
            Assert.AreEqual(1, restored);
        }

        [Test]
        public void Restored_WhileThatProductIsBeingBought_CancelsTheCallButStillRestores()
        {
            var restored = new List<(string, string)>();
            _router.Restored += (p, t) => restored.Add((p, t));
            Begin("starter_pack");
            _router.OnPending("starter_pack", "tx1", true);
            CollectionAssert.AreEqual(new[] { (PurchaseOutcome.Cancelled, (string)null) }, _answers);
            Assert.AreEqual(1, restored.Count);
            Assert.IsEmpty(_delivered);
        }

        [Test]
        public void NewNonConsumablePurchase_StillAnswersSuccess()
        {
            Begin("starter_pack");
            _router.OnPending("starter_pack", "tx1", false);
            CollectionAssert.AreEqual(new[] { (PurchaseOutcome.Success, "tx1") }, _answers);
        }

        [Test]
        public void Consumable_IsNeverTreatedAsRestore()
        {
            var restored = 0;
            _router.Restored += (p, t) => restored++;
            _router.OnPending("coins_500", "tx1", true);
            Assert.AreEqual(0, restored);
            CollectionAssert.AreEqual(new[] { ("coins_500", "tx1") }, _delivered);
        }

        [Test]
        public void StoreOwnedNonConsumable_BoughtAgain_IsARestoreNotANewPurchase()
        {
            // StoreKit 2 after a reinstall: re-buying an owned starter_pack returns a transaction whose original id
            // equals its id, so only the store's own entitlement list shows that nothing new was paid.
            var restored = new List<(string, string)>();
            _router.Restored += (p, t) => restored.Add((p, t));
            _router.SetStoreOwned(new[] { "starter_pack", "coins_500" });
            Begin("starter_pack");
            _router.OnPending("starter_pack", "tx1");
            CollectionAssert.AreEqual(new[] { ("starter_pack", "tx1") }, restored);
            CollectionAssert.AreEqual(new[] { (PurchaseOutcome.Cancelled, (string)null) }, _answers);
            Assert.IsEmpty(_delivered);
        }

        [Test]
        public void StoreOwned_ConsumableOrOtherProduct_StaysAPurchase()
        {
            var restored = 0;
            _router.Restored += (p, t) => restored++;
            _router.SetStoreOwned(new[] { "starter_pack", "coins_500" });
            _router.OnPending("coins_500", "tx1");
            _router.OnPending("champion_pack", "tx2");
            Assert.AreEqual(0, restored);
            CollectionAssert.AreEqual(new[] { ("coins_500", "tx1"), ("champion_pack", "tx2") }, _delivered);
        }

        [Test]
        public void StoreOwned_IsReplacedByTheLatestFetch()
        {
            var restored = 0;
            _router.Restored += (p, t) => restored++;
            _router.SetStoreOwned(new[] { "remove_ads" });
            _router.SetStoreOwned(null);
            _router.OnPending("remove_ads", "tx1");
            Assert.AreEqual(0, restored);
        }

        [Test]
        public void NonConsumable_BeforeAnyPurchaseFetch_IsRefused()
        {
            // Until the store has said what is owned, a re-purchase of an owned pack could not be told from a new one.
            var router = new IapPurchaseRouter();
            Assert.IsFalse(router.StoreOwnedKnown);
            Assert.IsFalse(router.Begin("starter_pack", (o, t) => { }));
            Assert.IsFalse(router.Busy);
            Assert.IsTrue(router.Begin("coins_500", (o, t) => { }), "consumables never depend on the fetch");
        }

        [Test]
        public void NonConsumable_AfterAFetch_IsAllowed()
        {
            var router = new IapPurchaseRouter();
            router.SetStoreOwned(new string[0]);
            Assert.IsTrue(router.StoreOwnedKnown);
            Assert.IsTrue(router.Begin("champion_pack", (o, t) => { }));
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

    public class IapBackoffTests
    {
        [Test]
        public void Delays_DoubleFromTwoSecondsAndCapAtSixty()
        {
            var b = new IapBackoff();
            CollectionAssert.AreEqual(new[] { 2f, 4f, 8f, 16f, 32f, 60f, 60f }, new[] { b.NextDelay(), b.NextDelay(), b.NextDelay(), b.NextDelay(), b.NextDelay(), b.NextDelay(), b.NextDelay() });
        }

        [Test]
        public void Reset_StartsOverAtTwoSeconds()
        {
            var b = new IapBackoff();
            b.NextDelay();
            b.NextDelay();
            b.Reset();
            Assert.AreEqual(2f, b.NextDelay());
        }
    }

    public class IapRestoreGrantTests
    {
        private PlayerState _state;
        private Wallet _wallet;
        private IapRewards _iap;

        [SetUp]
        public void SetUp()
        {
            _state = PlayerState.CreateNew(new FakeClock().UtcNow);
            _wallet = new Wallet(_state);
            _iap = new IapRewards(_state, _wallet, new Inventory(_state));
        }

        [Test]
        public void RestoredStarterPack_GrantsEntitlementsOnly()
        {
            _iap.Restore("starter_pack");
            Assert.AreEqual(0, _wallet.Coins);
            Assert.IsTrue(_state.RemoveAds);
        }

        [Test]
        public void GenuineStarterPack_GrantsCoinsOnce()
        {
            _iap.Apply("starter_pack", "tx1");
            _iap.Apply("starter_pack", "tx1");
            Assert.AreEqual(1000, _wallet.Coins);
        }

        [Test]
        public void ConsumableRestore_GrantsNothing()
        {
            _iap.Restore("coins_500");
            Assert.AreEqual(0, _wallet.Coins);
        }
    }

    public class IapRetryPolicyTests
    {
        private IapRetryPolicy _p;

        [SetUp]
        public void SetUp() => _p = new IapRetryPolicy();

        // One cycle whose Connect returns without throwing but leaves the store disconnected (the SDK's real behaviour).
        private float? FailedConnectCycle()
        {
            _p.BeginCycle();
            var fromDisconnectEvent = _p.Disconnected();
            Assert.IsNull(fromDisconnectEvent, "the disconnect raised inside the cycle is not a second failure");
            return _p.ConnectFinished(false);
        }

        // A cycle that connects but whose product fetch fails.
        private float? ConnectedButProductsFailCycle()
        {
            _p.BeginCycle();
            Assert.IsNull(_p.ConnectFinished(true));
            return _p.ProductsFetched(false);
        }

        [Test]
        public void RepeatedConnectFailures_GrowTwoToSixty()
        {
            var delays = new List<float?>();
            for (int i = 0; i < 7; i++) delays.Add(FailedConnectCycle());
            CollectionAssert.AreEqual(new float?[] { 2, 4, 8, 16, 32, 60, 60 }, delays);
        }

        [Test]
        public void ConnectedButProductsFailing_AlsoGrows()
        {
            var delays = new List<float?>();
            for (int i = 0; i < 4; i++) delays.Add(ConnectedButProductsFailCycle());
            CollectionAssert.AreEqual(new float?[] { 2, 4, 8, 16 }, delays);
        }

        [Test]
        public void MixedFailures_KeepGrowing()
        {
            Assert.AreEqual(2f, FailedConnectCycle());
            Assert.AreEqual(4f, ConnectedButProductsFailCycle());
            Assert.AreEqual(8f, FailedConnectCycle());
        }

        [Test]
        public void ProductsFetched_ResetsTheBackoff()
        {
            FailedConnectCycle();
            FailedConnectCycle();
            _p.BeginCycle();
            _p.ConnectFinished(true);
            Assert.IsNull(_p.ProductsFetched(true));
            Assert.AreEqual(2f, FailedConnectCycle());
        }

        [Test]
        public void DisconnectAfterSuccess_StartsAgainAtTwo()
        {
            FailedConnectCycle();
            FailedConnectCycle();
            _p.BeginCycle();
            _p.ConnectFinished(true);
            _p.ProductsFetched(true);
            Assert.AreEqual(2f, _p.Disconnected());
        }

        [Test]
        public void ConnectedWithoutProductsFetched_DoesNotReset()
        {
            Assert.AreEqual(2f, FailedConnectCycle());
            _p.BeginCycle();
            _p.ConnectFinished(true);
            Assert.AreEqual(4f, _p.ProductsFetched(false));
        }

        [Test]
        public void OnlyOneRetryIsPendingAtATime()
        {
            Assert.AreEqual(2f, _p.Disconnected());
            Assert.IsNull(_p.Disconnected());
            Assert.IsNull(_p.ProductsFetched(false));
            _p.BeginCycle();
            _p.ConnectFinished(true);
            Assert.AreEqual(4f, _p.ProductsFetched(false));
        }
    }
}
