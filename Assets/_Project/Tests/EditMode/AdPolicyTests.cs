using System;
using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class AdPolicyTests
    {
        private FakeClock _clock;
        private PlayerState _state;
        private Wallet _wallet;
        private AdPolicy _ads;

        [SetUp]
        public void SetUp()
        {
            _clock = new FakeClock();
            _state = PlayerState.CreateNew(_clock.UtcNow);
            _wallet = new Wallet(_state);
            _ads = new AdPolicy(_state, _wallet, _clock, new AdConfig());
        }

        /// <summary>Simulates what ProgressService does at the end of a game, a few minutes apart.</summary>
        private void EndGame()
        {
            _clock.Advance(TimeSpan.FromMinutes(3));
            _state.GamesPlayed++;
            _ads.OnGameEnded();
        }

        [Test]
        public void NoInterstitial_DuringFirstThreeGames()
        {
            for (int i = 0; i < 3; i++)
            {
                EndGame();
                Assert.IsFalse(_ads.ShouldShowInterstitial(), $"game {i + 1}");
            }
        }

        [Test]
        public void Interstitial_OnFourthGameEnd()
        {
            for (int i = 0; i < 4; i++) EndGame();
            Assert.IsTrue(_ads.ShouldShowInterstitial());
        }

        [Test]
        public void Interstitial_EverySecondGameAfterThat()
        {
            for (int i = 0; i < 4; i++) EndGame();
            _ads.OnInterstitialShown();

            EndGame();
            Assert.IsFalse(_ads.ShouldShowInterstitial(), "game 5");
            EndGame();
            Assert.IsTrue(_ads.ShouldShowInterstitial(), "game 6");
        }

        [Test]
        public void Interstitial_RespectsNinetySeconds()
        {
            for (int i = 0; i < 4; i++) EndGame();
            _ads.OnInterstitialShown();
            _clock.Advance(TimeSpan.FromSeconds(10));
            _state.GamesPlayed += 2;
            _ads.OnGameEnded();
            _ads.OnGameEnded();

            Assert.IsFalse(_ads.ShouldShowInterstitial(), "only 10 s since the last one");
            _clock.Advance(TimeSpan.FromSeconds(80));
            Assert.IsTrue(_ads.ShouldShowInterstitial());
        }

        [Test]
        public void Interstitial_NeverWithRemoveAds()
        {
            _state.RemoveAds = true;
            for (int i = 0; i < 10; i++) EndGame();
            Assert.IsFalse(_ads.ShouldShowInterstitial());
        }

        [Test]
        public void RewardedCoins_FivePerDay_ThenRefused()
        {
            for (int i = 0; i < 5; i++)
            {
                Assert.IsTrue(_ads.CanWatchForCoins);
                Assert.AreEqual(25, _ads.GrantRewardedCoins());
            }
            Assert.IsFalse(_ads.CanWatchForCoins);
            Assert.AreEqual(0, _ads.RewardedCoinsLeftToday);
            Assert.Throws<InvalidOperationException>(() => _ads.GrantRewardedCoins());
            Assert.AreEqual(125, _wallet.Coins);
        }

        [Test]
        public void RewardedCoins_ResetNextLocalDay()
        {
            for (int i = 0; i < 5; i++) _ads.GrantRewardedCoins();
            _clock.Advance(TimeSpan.FromDays(1));
            Assert.IsTrue(_ads.CanWatchForCoins);
            Assert.AreEqual(5, _ads.RewardedCoinsLeftToday);
        }
    }
}
