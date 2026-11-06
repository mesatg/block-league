using System;
using BlockLeague.Core;
using BlockLeague.Game;

namespace BlockLeague.UI
{
    /// <summary>
    /// Wraps the ad service so every full-screen ad silences the game audio while it shows. LevelPlay does not raise
    /// OnApplicationPause on iOS, so without this the music keeps playing under the ad. The audio comes back first thing in the
    /// callback, before the caller reacts (the coin sound after a reward must play). The money flow is untouched: the
    /// callback and its result pass through unchanged.
    /// </summary>
    public sealed class AdAudioGate : IAdsService
    {
        private readonly IAdsService _inner;
        private readonly AudioController _audio;

        public AdAudioGate(IAdsService inner, AudioController audio)
        {
            _inner = inner;
            _audio = audio;
        }

        public void Initialize(bool personalized) => _inner.Initialize(personalized);

        public bool IsRewardedReady => _inner.IsRewardedReady;
        public bool IsInterstitialReady => _inner.IsInterstitialReady;

        public void ShowRewarded(string placement, Action<AdResult> done)
        {
            _audio.SetSuspended(true);
            _inner.ShowRewarded(placement, result =>
            {
                _audio.SetSuspended(false);
                done?.Invoke(result);
            });
        }

        public void ShowInterstitial(string placement, Action done)
        {
            _audio.SetSuspended(true);
            _inner.ShowInterstitial(placement, () =>
            {
                _audio.SetSuspended(false);
                done?.Invoke();
            });
        }
    }
}
