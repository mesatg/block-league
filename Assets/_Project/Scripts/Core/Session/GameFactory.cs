using System;

namespace BlockLeague.Core
{
    /// <summary>Creates new games (tutorial on the very first one) and rebuilds saved ones.</summary>
    public sealed class GameFactory
    {
        private readonly ScoringConfig _scoring;
        private readonly AssistConfig _assist;
        private readonly int _width;
        private readonly int _height;
        private readonly int _sportCount;

        public GameFactory(ScoringConfig scoring, AssistConfig assist, int width, int height, int sportCount)
        {
            _scoring = scoring;
            _assist = assist;
            _width = width;
            _height = height;
            _sportCount = sportCount;
        }

        public GameHandle Start(int gamesPlayedBefore, uint seed)
        {
            bool tutorial = gamesPlayedBefore == 0;
            float level = _assist.LevelForGame(gamesPlayedBefore);
            ITraySource source = AssistedSource(seed, level);

            Board board;
            if (tutorial)
            {
                var scenario = TutorialScenario.Default();
                board = Board.FromArray(_width, _height, scenario.InitialBoard);
                source = new TutorialTraySource(scenario, source);
            }
            else
            {
                board = new Board(_width, _height);
            }

            return new GameHandle(new GameSession(board, source, _scoring), level, tutorial);
        }

        /// <summary>Rebuilds a saved game, or returns null when the data is unusable (start a new game instead).</summary>
        public GameHandle Resume(ActiveGame saved)
        {
            try
            {
                if (saved?.Snapshot == null || !IsValid(saved.Snapshot)) return null;

                float level = Math.Max(0f, Math.Min(1f, saved.AssistLevel));
                // Never the tutorial source: a pending tutorial tray is already inside the snapshot.
                var source = AssistedSource(saved.Snapshot.RngState, level);
                var session = GameSession.FromSnapshot(saved.Snapshot, source, _scoring);
                return new GameHandle(session, level, saved.IsTutorial);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private AssistedTraySource AssistedSource(uint seed, float level)
        {
            var rng = new XorShiftRandom(seed);
            var generator = new PieceGenerator(PieceShapeLibrary.Standard, _sportCount, rng);
            return new AssistedTraySource(generator, _assist, _scoring, rng, level);
        }

        private bool IsValid(GameSnapshot s)
        {
            if (s.State != SessionState.Playing) return false;
            if (s.Width != _width || s.Height != _height) return false;
            if (s.Cells == null || s.Cells.Length != _width * _height) return false;
            foreach (int cell in s.Cells)
                if (cell < Board.Empty || cell >= _sportCount) return false;

            if (s.TrayShapeIds == null || s.TraySports == null) return false;
            if (s.TrayShapeIds.Length != PieceGenerator.TraySize || s.TraySports.Length != PieceGenerator.TraySize) return false;
            for (int i = 0; i < PieceGenerator.TraySize; i++)
            {
                if (string.IsNullOrEmpty(s.TrayShapeIds[i])) continue;
                PieceShapeLibrary.ById(s.TrayShapeIds[i]); // throws for unknown ids → caught by Resume
                if (s.TraySports[i] < 0 || s.TraySports[i] >= _sportCount) return false;
            }
            return true;
        }
    }
}
