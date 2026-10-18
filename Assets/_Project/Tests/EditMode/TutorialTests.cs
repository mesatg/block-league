using System.Linq;
using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class TutorialTests
    {
        private sealed class FixedSource : ITraySource
        {
            public int Calls;
            public uint RngState { get; set; } = 123;

            public Piece[] NextTray(Board board, bool guaranteedFit)
            {
                Calls++;
                var one = PieceShapeLibrary.ById("1x1");
                return new[] { new Piece(one, 0), new Piece(one, 1), new Piece(one, 2) };
            }
        }

        [Test]
        public void Tutorial_HintMoves_ClearThenComboThenPerfect()
        {
            var scenario = TutorialScenario.Default();
            var scoring = new ScoringConfig();
            var board = Board.FromArray(8, 8, scenario.InitialBoard);
            var combo = new ComboTracker(scoring);

            var first = scenario.FirstTray[scenario.HintTrayIndices[0]];
            board.Place(first, scenario.HintOrigins[0]);
            var clear1 = board.ClearFullLines();
            combo.Register(clear1.Lines.Count > 0);
            Assert.AreEqual(1, clear1.Lines.Count);
            Assert.AreEqual(1, combo.Combo);
            Assert.IsEmpty(ScoreCalculator.Score(2, clear1, combo.Multiplier, board.IsEmpty, scoring).Bonuses);

            var second = scenario.FirstTray[scenario.HintTrayIndices[1]];
            board.Place(second, scenario.HintOrigins[1]);
            var clear2 = board.ClearFullLines();
            combo.Register(clear2.Lines.Count > 0);
            Assert.AreEqual(1, clear2.Lines.Count);
            Assert.AreEqual(2, combo.Combo);
            var bonus = ScoreCalculator.Score(2, clear2, combo.Multiplier, board.IsEmpty, scoring).Bonuses.Single();
            Assert.IsTrue(bonus.Perfect);
            Assert.AreEqual(0, bonus.Sport);
        }

        [Test]
        public void TutorialTraySource_FirstCallReturnsScenarioTray()
        {
            var scenario = TutorialScenario.Default();
            var source = new TutorialTraySource(scenario, new FixedSource());
            var tray = source.NextTray(Board.FromArray(8, 8, scenario.InitialBoard), false);
            CollectionAssert.AreEqual(scenario.FirstTray.Select(p => p.ToString()), tray.Select(p => p.ToString()));
        }

        [Test]
        public void TutorialTraySource_SecondCallDelegates()
        {
            var next = new FixedSource();
            var source = new TutorialTraySource(TutorialScenario.Default(), next);
            var board = new Board(8, 8);
            source.NextTray(board, false);
            source.NextTray(board, false);
            Assert.AreEqual(1, next.Calls);
            Assert.AreEqual(123u, source.RngState);
        }
    }
}
