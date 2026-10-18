namespace BlockLeague.Core
{
    /// <summary>
    /// Picks the best of several candidate trays with probability equal to the assist level, raised by the mercy
    /// rule on crowded boards. Revive trays are always the best of several fully playable trays.
    /// Shares one <see cref="IRandom"/> with its generator so a single state saves both.
    /// </summary>
    public sealed class AssistedTraySource : ITraySource
    {
        private readonly PieceGenerator _generator;
        private readonly AssistConfig _config;
        private readonly ScoringConfig _scoring;
        private readonly IRandom _rng;
        private readonly float _assistLevel;

        public uint RngState
        {
            get => _rng.State;
            set => _rng.State = value;
        }

        public AssistedTraySource(PieceGenerator generator, AssistConfig config, ScoringConfig scoring, IRandom rng, float assistLevel)
        {
            _generator = generator;
            _config = config;
            _scoring = scoring;
            _rng = rng;
            _assistLevel = assistLevel;
        }

        public Piece[] NextTray(Board board, bool guaranteedFit)
        {
            // Revive: always the most useful of several fully playable trays, so the second chance feels real.
            if (guaranteedFit) return BestOf(_config.ReviveCandidates, () => _generator.NextTray(board, true), board);

            float level = _assistLevel;
            if (board.FillRatio > _config.MercyFillThreshold && _config.MercyLevel > level) level = _config.MercyLevel;

            // Levels of exactly 0 or 1 skip the roll so they reproduce the plain/best-of sequences exactly.
            bool assist = level >= 1f || (level > 0f && _rng.NextDouble() < level);
            if (!assist) return _generator.NextTray(board, false);
            return BestOf(_config.Candidates, () => _generator.NextTray(board, false), board);
        }

        /// <summary>Draws <paramref name="count"/> trays and keeps the best one (ties: the first drawn).</summary>
        private Piece[] BestOf(int count, System.Func<Piece[]> draw, Board board)
        {
            Piece[] best = null;
            float bestScore = float.MinValue;
            for (int i = 0; i < count || best == null; i++)
            {
                var candidate = draw();
                float score = AssistEvaluator.Evaluate(board, candidate, _scoring).Score;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }
            return best;
        }
    }
}
