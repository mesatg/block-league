using System;
using BlockLeague.Core;
using BlockLeague.Game;

namespace BlockLeague.UI
{
    /// <summary>
    /// Wraps the ad service so every full-screen ad that actually shows silences the game audio while it is up. LevelPlay does not raise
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

        // The audio is suspended only if the ad really shows: when the service answers at once (no fill, not ready) the callback has
        // already fired when the call returns, and silencing then would restart the music loop and cut effect voices for nothing.
        public void ShowRewarded(string placement, Action<AdResult> done)
        {
            bool finished = false, suspended = false;
            _inner.ShowRewarded(placement, result =>
            {
                finished = true;
                if (suspended) _audio.ResumeAudio();
                done?.Invoke(result);
            });
            if (finished) return;
            _audio.SuspendAudio();
            suspended = true;
        }

        public void ShowInterstitial(string placement, Action done)
        {
            bool finished = false, suspended = false;
            _inner.ShowInterstitial(placement, () =>
            {
                finished = true;
                if (suspended) _audio.ResumeAudio();
                done?.Invoke();
            });
            if (finished) return;
            _audio.SuspendAudio();
            suspended = true;
        }
    }
}
