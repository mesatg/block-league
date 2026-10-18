namespace BlockLeague.Core
{
    public sealed class GameResult
    {
        public int Score { get; }
        public int Coins { get; }
        public bool NewBest { get; }
        public bool Doubled { get; internal set; }

        public GameResult(int score, int coins, bool newBest)
        {
            Score = score;
            Coins = coins;
            NewBest = newBest;
        }
    }

    /// <summary>
    /// Game-end bookkeeping: coins for the score, best score, games played (spec §4.1).
    /// A new best is celebrated but pays nothing extra, so inching past the best each game is not a coin farm.
    /// </summary>
    public sealed class ProgressService
    {
        public const int PointsPerCoin = 100;

        private readonly PlayerState _state;
        private readonly Wallet _wallet;
        private readonly AdPolicy _ads;

        public ProgressService(PlayerState state, Wallet wallet, AdPolicy ads)
        {
            _state = state;
            _wallet = wallet;
            _ads = ads;
        }

        public GameResult RecordGameEnd(int score)
        {
            bool newBest = score > _state.BestScore;
            int coins = score / PointsPerCoin;

            if (newBest) _state.BestScore = score;
            _state.GamesPlayed++;
            _ads.OnGameEnded();
            if (coins > 0) _wallet.Add(coins);
            return new GameResult(score, coins, newBest);
        }

        /// <summary>The rewarded "2x Coins": pays the game's coins once more.</summary>
        public bool TryDoubleCoins(GameResult result)
        {
            if (result.Doubled || result.Coins <= 0) return false;
            result.Doubled = true;
            _wallet.Add(result.Coins);
            return true;
        }
    }
}
