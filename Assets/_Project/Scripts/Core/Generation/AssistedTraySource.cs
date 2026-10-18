namespace BlockLeague.Core
{
    /// <summary>
    /// Picks the best of several candidate trays with probability equal to the assist level, raised by the mercy
    /// rule on crowded boards. Shares one <see cref="IRandom"/> with its generator so a single state saves both.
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
            if (guaranteedFit) return _generator.NextTray(board, true);

            float level = _assistLevel;
            if (board.FillRatio > _config.MercyFillThreshold && _config.MercyLevel > level) level = _config.MercyLevel;

            // Levels of exactly 0 or 1 skip the roll so they reproduce the plain/best-of sequences exactly.
            bool assist = level >= 1f || (level > 0f && _rng.NextDouble() < level);
            if (!assist) return _generator.NextTray(board, false);

            Piece[] best = null;
            float bestScore = float.MinValue;
            for (int i = 0; i < _config.Candidates; i++)
            {
                var candidate = _generator.NextTray(board, false);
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
