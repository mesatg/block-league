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

        public const string Score = "score";
        public const string DurationSeconds = "duration_seconds";
        public const string Moves = "moves";
        public const string HelpLevel = "help_level";
        public const string Step = "step";
        public const string Placement = "placement";
        public const string ProductId = "product_id";
        public const string ItemId = "item_id";
        public const string Offer = "offer";
        public const string Streak = "streak";
    }
}
