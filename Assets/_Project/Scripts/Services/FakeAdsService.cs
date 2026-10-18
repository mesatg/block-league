using System;
using BlockLeague.Core;

namespace BlockLeague.Services
{
    /// <summary>Stand-in ad network for the Editor and tests: answers immediately with a configurable result.</summary>
    public sealed class FakeAdsService : IAdsService
    {
        public AdResult NextResult = AdResult.Completed;
        public bool Ready = true;
        public int RewardedCount { get; private set; }
        public int InterstitialCount { get; private set; }

        public bool IsRewardedReady => Ready;
        public bool IsInterstitialReady => Ready;

        public void ShowRewarded(string placement, Action<AdResult> done)
        {
            RewardedCount++;
            done?.Invoke(Ready ? NextResult : AdResult.Failed);
        }

        public void ShowInterstitial(string placement, Action done)
        {
            if (Ready) InterstitialCount++;
            done?.Invoke();
        }
    }
}
