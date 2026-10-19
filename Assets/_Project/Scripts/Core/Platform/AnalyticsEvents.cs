namespace BlockLeague.Core
{
    /// <summary>Every analytics event name and parameter key from spec §6.5, so call sites never hand-type strings.</summary>
    public static class AnalyticsEvents
    {
        public const string FirstOpen = "first_open";
        public const string TutorialStep = "tutorial_step";
        public const string GameStart = "game_start";
        public const string GameEnd = "game_end";
        public const string Revive = "revive";
        public const string AdShown = "ad_shown";
        public const string AdFailed = "ad_failed";
        public const string CosmeticPurchase = "cosmetic_purchase";
        public const string IapPurchase = "iap_purchase";
        public const string DailyRewardClaim = "daily_reward_claim";
        public const string OfferShown = "offer_shown";

        /// <summary>Value of the offer parameter when the Starter Pack popup is shown.</summary>
        public const string StarterPackOffer = "starter_pack";

        public const string Score = "score";
        public const string DurationSeconds = "seconds";
        public const string Moves = "moves";
        public const string HelpLevel = "assist";
        public const string Step = "step";
        public const string Placement = "placement";
        public const string ProductId = "product";
        public const string ItemId = "item";
        public const string Offer = "offer";
        public const string Day = "day";
        public const string Source = "source";
        public const string Cost = "cost";

        /// <summary>Values of the source parameter on the revive event.</summary>
        public const string ReviveByAd = "ad";
        public const string ReviveByCoins = "coins";
    }
}
