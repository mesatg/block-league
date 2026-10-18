using System;
using System.Globalization;

namespace BlockLeague.Core
{
    /// <summary>
    /// When ads may show (spec §4.4). Interstitials only after a game ends, never in the first games, at most
    /// every Nth game and some seconds apart, never with Remove Ads. Shop "watch ad for coins" is capped per day.
    /// </summary>
    public sealed class AdPolicy
    {
        private const string DateFormat = "yyyy-MM-dd";

        private readonly PlayerState _state;
        private readonly Wallet _wallet;
        private readonly IClock _clock;
        private readonly AdConfig _config;

        public AdPolicy(PlayerState state, Wallet wallet, IClock clock, AdConfig config)
        {
            _state = state;
            _wallet = wallet;
            _clock = clock;
            _config = config;
        }

        public void OnGameEnded() => _state.Ads.GamesSinceInterstitial++;

        public bool ShouldShowInterstitial()
        {
            if (_state.RemoveAds) return false;
            if (_state.GamesPlayed <= _config.FreeGames) return false;
            if (_state.Ads.GamesSinceInterstitial < _config.InterstitialEveryGames) return false;
            if (_state.Ads.LastInterstitialUtcTicks == 0) return true;

            var since = _clock.UtcNow - new DateTime(_state.Ads.LastInterstitialUtcTicks, DateTimeKind.Utc);
            return since.TotalSeconds >= _config.MinSecondsBetween;
        }

        public void OnInterstitialShown()
        {
            _state.Ads.GamesSinceInterstitial = 0;
            _state.Ads.LastInterstitialUtcTicks = _clock.UtcNow.Ticks;
        }

        public int RewardedCoinsLeftToday =>
            Math.Max(0, _config.RewardedCoinsPerDay - (_state.Ads.RewardedCoinsDate == Today ? _state.Ads.RewardedCoinsToday : 0));

        public bool CanWatchForCoins => RewardedCoinsLeftToday > 0;

        public int GrantRewardedCoins()
        {
            if (!CanWatchForCoins) throw new InvalidOperationException("Daily rewarded-coins limit reached.");

            if (_state.Ads.RewardedCoinsDate != Today)
            {
                _state.Ads.RewardedCoinsDate = Today;
                _state.Ads.RewardedCoinsToday = 0;
            }
            _state.Ads.RewardedCoinsToday++;
            _wallet.Add(_config.RewardedCoinsAmount);
            return _config.RewardedCoinsAmount;
        }

        private string Today => _clock.LocalNow.Date.ToString(DateFormat, CultureInfo.InvariantCulture);
    }
}
