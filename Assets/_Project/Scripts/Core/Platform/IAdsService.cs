using System;

namespace BlockLeague.Core
{
    public enum AdResult
    {
        Completed,
        Skipped,
        Failed,
    }

    /// <summary>Ad network facade (LevelPlay in Plan 4). Callbacks always arrive, even on failure.</summary>
    public interface IAdsService
    {
        /// <summary>
        /// Starts the network. Called once by the app right after consent resolves (answer or timeout); before that
        /// <see cref="IsRewardedReady"/> and <see cref="IsInterstitialReady"/> are false.
        /// </summary>
        void Initialize(bool personalized);

        bool IsRewardedReady { get; }
        bool IsInterstitialReady { get; }
        void ShowRewarded(string placement, Action<AdResult> done);
        void ShowInterstitial(string placement, Action done);
    }

    public static class AdPlacements
    {
        public const string Revive = "revive";
        public const string DoubleCoins = "double_coins";
        public const string ShopCoins = "shop_coins";
        public const string ResultsExit = "results_exit";
    }
}
