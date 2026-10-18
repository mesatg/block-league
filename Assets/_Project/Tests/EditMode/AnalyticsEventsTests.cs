using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class AnalyticsEventsTests
    {
        [Test]
        public void AnalyticsEvents_NamesMatchSpec()
        {
            Assert.AreEqual("first_open", AnalyticsEvents.FirstOpen);
            Assert.AreEqual("tutorial_step", AnalyticsEvents.TutorialStep);
            Assert.AreEqual("game_start", AnalyticsEvents.GameStart);
            Assert.AreEqual("game_end", AnalyticsEvents.GameEnd);
            Assert.AreEqual("revive", AnalyticsEvents.Revive);
            Assert.AreEqual("ad_shown", AnalyticsEvents.AdShown);
            Assert.AreEqual("ad_failed", AnalyticsEvents.AdFailed);
            Assert.AreEqual("cosmetic_purchase", AnalyticsEvents.CosmeticPurchase);
            Assert.AreEqual("iap_purchase", AnalyticsEvents.IapPurchase);
            Assert.AreEqual("daily_reward_claim", AnalyticsEvents.DailyRewardClaim);
            Assert.AreEqual("offer_shown", AnalyticsEvents.OfferShown);
        }

        [Test]
        public void AnalyticsEvents_ParameterKeysMatchSpec()
        {
            Assert.AreEqual("score", AnalyticsEvents.Score);
            Assert.AreEqual("duration_seconds", AnalyticsEvents.DurationSeconds);
            Assert.AreEqual("moves", AnalyticsEvents.Moves);
            Assert.AreEqual("help_level", AnalyticsEvents.HelpLevel);
            Assert.AreEqual("step", AnalyticsEvents.Step);
            Assert.AreEqual("placement", AnalyticsEvents.Placement);
            Assert.AreEqual("product_id", AnalyticsEvents.ProductId);
            Assert.AreEqual("item_id", AnalyticsEvents.ItemId);
            Assert.AreEqual("offer", AnalyticsEvents.Offer);
            Assert.AreEqual("streak", AnalyticsEvents.Streak);
        }
    }
}
