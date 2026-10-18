namespace BlockLeague.Core
{
    public readonly struct TrayEvaluation
    {
        public readonly bool AllFit;
        public readonly int LinesCleared;
        public readonly int SportBonusLines;
        public readonly float Score;

        public TrayEvaluation(bool allFit, int linesCleared, int sportBonusLines)
        {
            AllFit = allFit;
            LinesCleared = linesCleared;
            SportBonusLines = sportBonusLines;
            Score = (allFit ? 100f : 0f) + 30f * linesCleared + 20f * sportBonusLines;
        }
    }

    /// <summary>Estimates how good a tray is for the player by greedily playing it on a copy of the board.</summary>
    public static class AssistEvaluator
    {
        private static readonly int[][] Orders =
        {
            new[] { 0, 1, 2 }, new[] { 0, 2, 1 }, new[] { 1, 0, 2 },
            new[] { 1, 2, 0 }, new[] { 2, 0, 1 }, new[] { 2, 1, 0 },
        };

        public static TrayEvaluation Evaluate(Board board, Piece[] tray, ScoringConfig c)
        {
            var best = new TrayEvaluation(false, 0, 0);
            bool any = false;
            foreach (var order in Orders)
            {
                var eval = PlayOrder(board, tray, order, c);
                if (!any || eval.Score > best.Score)
                {
                    best = eval;
                    any = true;
                }
            }
            return best;
        }

        private static TrayEvaluation PlayOrder(Board board, Piece[] tray, int[] order, ScoringConfig c)
        {
            var work = board.Clone();
            bool allFit = true;
            int lines = 0, bonusLines = 0;

            foreach (int index in order)
            {
                if (index >= tray.Length) continue;
                var piece = tray[index];
                if (!TryBestOrigin(work, piece, out var origin))
                {
                    allFit = false;
                    continue;
                }

                work.Place(piece, origin);
                var clear = work.ClearFullLines();
                lines += clear.Lines.Count;
                foreach (var line in clear.Lines)
                    if (line.DominantCount >= c.SportBonusThreshold) bonusLines++;
            }
            return new TrayEvaluation(allFit, lines, bonusLines);
        }

        /// <summary>The origin that completes the most lines; ties keep the first one found (lowest Y, then X).</summary>
        private static bool TryBestOrigin(Board board, Piece piece, out CellPos best)
        {
            best = default;
            int bestLines = -1;
            foreach (var origin in board.ValidOrigins(piece.Shape))
            {
                var trial = board.Clone();
                trial.Place(piece, origin);
                int lines = trial.ClearFullLines().Lines.Count;
                if (lines > bestLines)
                {
                    bestLines = lines;
                    best = origin;
                }
            }
            return bestLines >= 0;
        }
    }
}
