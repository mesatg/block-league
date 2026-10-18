using System.Diagnostics;
using System.Linq;
using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class AssistTests
    {
        private readonly ScoringConfig _scoring = new ScoringConfig();
        private static PieceShape S(string id) => PieceShapeLibrary.ById(id);

        private AssistedTraySource Source(uint seed, float level, AssistConfig cfg = null)
        {
            var rng = new XorShiftRandom(seed);
            var gen = new PieceGenerator(PieceShapeLibrary.Standard, 5, rng);
            return new AssistedTraySource(gen, cfg ?? new AssistConfig(), _scoring, rng, level);
        }

        /// <summary>75% full, two holes per row and column, no full lines.</summary>
        private static Board CrowdedBoard()
        {
            var cells = Enumerable.Repeat(1, 64).ToArray();
            for (int y = 0; y < 8; y++)
            {
                cells[y * 8 + y] = Board.Empty;
                cells[y * 8 + (y + 3) % 8] = Board.Empty;
            }
            return Board.FromArray(8, 8, cells);
        }

        [TestCase(0, 1.0f)]
        [TestCase(1, 0.8f)]
        [TestCase(4, 0.2f)]
        [TestCase(5, 0.1f)]
        [TestCase(50, 0.1f)]
        public void LevelForGame_FollowsCurve(int gamesPlayedBefore, float expected)
        {
            Assert.AreEqual(expected, new AssistConfig().LevelForGame(gamesPlayedBefore), 1e-6);
        }

        [Test]
        public void Evaluate_TrayThatCompletesRow_CountsLine()
        {
            var board = new Board(8, 8);
            for (int x = 0; x < 6; x++) board.Place(new Piece(S("1x1"), 0), new CellPos(x, 0));
            var tray = new[] { new Piece(S("I2h"), 0), new Piece(S("1x1"), 1), new Piece(S("O2"), 2) };

            var eval = AssistEvaluator.Evaluate(board, tray, _scoring);

            Assert.IsTrue(eval.AllFit);
            Assert.GreaterOrEqual(eval.LinesCleared, 1);
            Assert.GreaterOrEqual(eval.SportBonusLines, 1, "six football cells plus a football I2h fill the row");
            Assert.AreEqual(100 + 30 * eval.LinesCleared + 20 * eval.SportBonusLines, eval.Score, 1e-6);
        }

        [Test]
        public void Evaluate_TrayThatCannotFit_AllFitFalse()
        {
            var tray = new[] { new Piece(S("O3"), 0), new Piece(S("O3"), 0), new Piece(S("O3"), 0) };
            var eval = AssistEvaluator.Evaluate(CrowdedBoard(), tray, _scoring);
            Assert.IsFalse(eval.AllFit);
        }

        [Test]
        public void Evaluate_DoesNotModifyBoard()
        {
            var board = CrowdedBoard();
            var before = board.ToArray();
            AssistEvaluator.Evaluate(board, new[] { new Piece(S("1x1"), 0), new Piece(S("I2v"), 0), new Piece(S("1x1"), 0) }, _scoring);
            CollectionAssert.AreEqual(before, board.ToArray());
        }

        [Test]
        public void Assisted_LevelOne_PicksBestOfCandidates()
        {
            var board = CrowdedBoard();
            var cfg = new AssistConfig();
            var chosen = Source(77, 1f, cfg).NextTray(board, false);

            var mirror = new PieceGenerator(PieceShapeLibrary.Standard, 5, new XorShiftRandom(77));
            var candidates = Enumerable.Range(0, cfg.Candidates).Select(_ => mirror.NextTray(board, false)).ToList();
            float best = candidates.Max(t => AssistEvaluator.Evaluate(board, t, _scoring).Score);

            Assert.AreEqual(best, AssistEvaluator.Evaluate(board, chosen, _scoring).Score, 1e-6);
        }

        [Test]
        public void Assisted_LevelZero_EqualsPlainGenerator()
        {
            var board = new Board(8, 8);
            var assisted = Source(5, 0f).NextTray(board, false);
            var plain = new PieceGenerator(PieceShapeLibrary.Standard, 5, new XorShiftRandom(5)).NextTray(board, false);
            CollectionAssert.AreEqual(plain.Select(p => p.ToString()), assisted.Select(p => p.ToString()));
        }

        [Test]
        public void Assisted_Mercy_RaisesLevelWhenCrowded()
        {
            var board = CrowdedBoard();
            Assert.Greater(board.FillRatio, new AssistConfig().MercyFillThreshold);

            var mercy = Source(9, 0f);
            var plain = new PieceGenerator(PieceShapeLibrary.Standard, 5, new XorShiftRandom(9));
            double mercyMean = Enumerable.Range(0, 400).Average(_ => AssistEvaluator.Evaluate(board, mercy.NextTray(board, false), _scoring).Score);
            double plainMean = Enumerable.Range(0, 400).Average(_ => AssistEvaluator.Evaluate(board, plain.NextTray(board, false), _scoring).Score);

            Assert.Greater(mercyMean, plainMean);
        }

        [Test]
        public void Assisted_GuaranteedFit_EveryPieceFits()
        {
            var board = CrowdedBoard();
            var tray = Source(4, 1f).NextTray(board, true);
            Assert.IsTrue(tray.All(p => board.CanPlaceAnywhere(p.Shape)));
        }

        [Test]
        public void ReviveTray_IsBestOfGuaranteedFitCandidates()
        {
            var board = CrowdedBoard();
            var cfg = new AssistConfig();
            var chosen = Source(31, 0.1f, cfg).NextTray(board, true);

            var mirror = new PieceGenerator(PieceShapeLibrary.Standard, 5, new XorShiftRandom(31));
            var candidates = Enumerable.Range(0, cfg.ReviveCandidates).Select(_ => mirror.NextTray(board, true)).ToList();
            float best = candidates.Max(t => AssistEvaluator.Evaluate(board, t, _scoring).Score);

            Assert.AreEqual(12, cfg.ReviveCandidates);
            Assert.AreEqual(best, AssistEvaluator.Evaluate(board, chosen, _scoring).Score, 1e-6);
            Assert.IsTrue(AssistEvaluator.Evaluate(board, chosen, _scoring).AllFit);
        }

        [Test]
        public void ReviveTray_ClearsLinesMoreOftenThanPlainFittingTray()
        {
            // A board with two nearly complete rows: a useful revive tray should finish them.
            var cells = Enumerable.Repeat(Board.Empty, 64).ToArray();
            for (int x = 0; x < 6; x++) { cells[0 * 8 + x] = 1; cells[1 * 8 + x] = 2; }
            for (int y = 2; y < 8; y++) cells[y * 8 + (y % 8)] = 3;
            var board = Board.FromArray(8, 8, cells);

            int assistedClears = 0, plainClears = 0;
            for (uint seed = 1; seed <= 40; seed++)
            {
                if (AssistEvaluator.Evaluate(board, Source(seed, 0.1f).NextTray(board, true), _scoring).LinesCleared > 0) assistedClears++;
                var plain = new PieceGenerator(PieceShapeLibrary.Standard, 5, new XorShiftRandom(seed)).NextTray(board, true);
                if (AssistEvaluator.Evaluate(board, plain, _scoring).LinesCleared > 0) plainClears++;
            }

            Assert.Greater(assistedClears, plainClears);
            Assert.GreaterOrEqual(assistedClears, 36, "nearly every revive tray clears a line here");
        }

        [Test]
        public void Evaluate_EightCandidates_Under50ms()
        {
            var board = CrowdedBoard();
            var gen = new PieceGenerator(PieceShapeLibrary.Standard, 5, new XorShiftRandom(1));
            var trays = Enumerable.Range(0, 8).Select(_ => gen.NextTray(board, false)).ToList();
            foreach (var t in trays) AssistEvaluator.Evaluate(board, t, _scoring); // warm-up

            var sw = Stopwatch.StartNew();
            foreach (var t in trays) AssistEvaluator.Evaluate(board, t, _scoring);
            sw.Stop();

            Assert.Less(sw.ElapsedMilliseconds, 50);
        }
    }
}
