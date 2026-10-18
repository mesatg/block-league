using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class ProgressTests
    {
        private PlayerState _state;
        private Wallet _wallet;
        private ProgressService _progress;

        [SetUp]
        public void SetUp()
        {
            var clock = new FakeClock();
            _state = PlayerState.CreateNew(clock.UtcNow);
            _wallet = new Wallet(_state);
            _progress = new ProgressService(_state, _wallet, new AdPolicy(_state, _wallet, clock, new AdConfig()));
        }

        [Test]
        public void Score1234_Gives12Coins_PlusBestBonus()
        {
            var result = _progress.RecordGameEnd(1234);
            Assert.AreEqual(32, result.Coins);
            Assert.IsTrue(result.NewBest);
            Assert.AreEqual(1234, _state.BestScore);
            Assert.AreEqual(32, _wallet.Coins);
        }

        [Test]
        public void NotABest_NoBonus()
        {
            _state.BestScore = 5000;
            var result = _progress.RecordGameEnd(1234);
            Assert.AreEqual(12, result.Coins);
            Assert.IsFalse(result.NewBest);
            Assert.AreEqual(5000, _state.BestScore);
        }

        [Test]
        public void TieWithBest_NoBonus()
        {
            _state.BestScore = 1234;
            Assert.IsFalse(_progress.RecordGameEnd(1234).NewBest);
        }

        [Test]
        public void ZeroScore_NoCoins_NoBest()
        {
            var result = _progress.RecordGameEnd(0);
            Assert.AreEqual(0, result.Coins);
            Assert.IsFalse(result.NewBest);
            Assert.AreEqual(0, _wallet.Coins);
        }

        [Test]
        public void RecordGameEnd_IncrementsGamesPlayed_AndAdCounter()
        {
            _progress.RecordGameEnd(10);
            _progress.RecordGameEnd(10);
            Assert.AreEqual(2, _state.GamesPlayed);
            Assert.AreEqual(2, _state.Ads.GamesSinceInterstitial);
        }

        [Test]
        public void DoubleCoins_OnlyOnce()
        {
            var result = _progress.RecordGameEnd(500);
            Assert.IsTrue(_progress.TryDoubleCoins(result));
            Assert.IsTrue(result.Doubled);
            Assert.IsFalse(_progress.TryDoubleCoins(result));
            Assert.AreEqual(2 * (5 + 20), _wallet.Coins);
        }

        [Test]
        public void DoubleCoins_ZeroCoins_False()
        {
            Assert.IsFalse(_progress.TryDoubleCoins(_progress.RecordGameEnd(0)));
        }
    }
}
