using System.Collections.Generic;
using BlockLeague.Services;
using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class FakePlatformTests
    {
        [Test]
        public void FakeAds_ReportsConfiguredResult()
        {
            var ads = new FakeAdsService { NextResult = AdResult.Skipped };
            AdResult? got = null;
            ads.ShowRewarded("revive", r => got = r);
            Assert.AreEqual(AdResult.Skipped, got);
            Assert.AreEqual(1, ads.RewardedCount);
        }

        [Test]
        public void FakeAds_NotReady_Fails()
        {
            var ads = new FakeAdsService { Ready = false };
            AdResult? got = null;
            ads.ShowRewarded("revive", r => got = r);
            Assert.AreEqual(AdResult.Failed, got);
            Assert.IsFalse(ads.IsRewardedReady);
        }

        [Test]
        public void FakeAds_InterstitialCallsBackAndCounts()
        {
            var ads = new FakeAdsService();
            bool done = false;
            ads.ShowInterstitial("results_exit", () => done = true);
            Assert.IsTrue(done);
            Assert.AreEqual(1, ads.InterstitialCount);
        }

        [Test]
        public void FakeIap_SuccessGivesTransactionId()
        {
            var iap = new FakeIapService();
            PurchaseOutcome? outcome = null;
            string tx = null;
            iap.Purchase("coins_500", (o, t) => { outcome = o; tx = t; });
            Assert.AreEqual(PurchaseOutcome.Success, outcome);
            StringAssert.StartsWith("fake-", tx);
        }

        [Test]
        public void FakeIap_Cancelled_NoTransaction()
        {
            var iap = new FakeIapService { NextOutcome = PurchaseOutcome.Cancelled };
            string tx = "unset";
            iap.Purchase("coins_500", (o, t) => tx = t);
            Assert.IsNull(tx);
        }

        [Test]
        public void FakeIap_PricesMatchSpec()
        {
            var iap = new FakeIapService();
            var expected = new Dictionary<string, string>
            {
                { "coins_500", "$0.99" }, { "coins_1500", "$2.99" }, { "coins_5000", "$7.99" }, { "coins_12000", "$14.99" },
                { "remove_ads", "$3.99" }, { "starter_pack", "$4.99" }, { "champion_pack", "$14.99" },
            };
            foreach (var pair in expected) Assert.AreEqual(pair.Value, iap.LocalizedPrice(pair.Key), pair.Key);
        }

        [Test]
        public void FakeIap_RestoreReturnsOwned()
        {
            var iap = new FakeIapService();
            iap.Owned.Add("remove_ads");
            IReadOnlyList<string> restored = null;
            iap.RestorePurchases(ids => restored = ids);
            CollectionAssert.AreEqual(new[] { "remove_ads" }, restored);
        }

        [Test]
        public void FakeConsent_CompletesWithPersonalized()
        {
            var consent = new FakeConsentService();
            Assert.IsTrue(consent.NeedsConsent);
            ConsentAnswer? answer = null;
            consent.RequestConsent(a => answer = a);
            Assert.AreEqual(ConsentAnswer.Granted, answer);
        }
    }
}
