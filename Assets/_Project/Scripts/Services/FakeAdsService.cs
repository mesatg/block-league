using System;
using BlockLeague.Core;

namespace BlockLeague.Services
{
    /// <summary>
    /// Stand-in ad network for the Editor and tests. Answers immediately with a configurable result, or, with
    /// <see cref="Withhold"/>, keeps the callback until the test releases it (like a real SDK answering late or never).
    /// </summary>
    public sealed class FakeAdsService : IAdsService
    {
        public AdResult NextResult = AdResult.Completed;
        public bool Ready = true;
        public bool Withhold;
        public bool? InitializedPersonalized { get; private set; }
        public int InitializeCount { get; private set; }
        public int RewardedCount { get; private set; }
        public int InterstitialCount { get; private set; }

        private Action<AdResult> _pendingRewarded;
        private Action _pendingInterstitial;

        public bool IsRewardedReady => Ready;
        public bool IsInterstitialReady => Ready;

        public void Initialize(bool personalized)
        {
            InitializeCount++;
            InitializedPersonalized = personalized;
        }

        public void ShowRewarded(string placement, Action<AdResult> done)
        {
            RewardedCount++;
            if (Withhold)
            {
                _pendingRewarded = done;
                return;
            }
            done?.Invoke(Ready ? NextResult : AdResult.Failed);
        }

        public void ShowInterstitial(string placement, Action done)
        {
            if (Ready) InterstitialCount++;
            if (Withhold)
            {
                _pendingInterstitial = done;
                return;
            }
            done?.Invoke();
        }

        public void ReleaseRewarded(AdResult result)
        {
            var done = _pendingRewarded;
            _pendingRewarded = null;
            done?.Invoke(result);
        }

        public void ReleaseInterstitial()
        {
            var done = _pendingInterstitial;
            _pendingInterstitial = null;
            done?.Invoke();
        }
    }
}
