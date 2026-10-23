using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class GameSessionTests
    {
        private static PieceShape S(string id) => PieceShapeLibrary.ById(id);
        private static Piece P(string id, int sport = 0) => new Piece(S(id), sport);

        /// <summary>Serves queued trays in order; guaranteed-fit requests get the fit tray.</summary>
        private sealed class QueueSource : ITraySource
        {
            private readonly Queue<Piece[]> _trays;
            public Piece[] FitTray = { P("1x1"), P("1x1"), P("1x1") };
            public uint RngState { get; set; }

            public QueueSource(params Piece[][] trays)
            {
                _trays = new Queue<Piece[]>(trays);
            }

            public Piece[] NextTray(Board board, bool guaranteedFit) =>
                guaranteedFit ? (Piece[])FitTray.Clone() : _trays.Dequeue();
        }

        private static GameSession Session(Board board, params Piece[][] trays) =>
            new GameSession(board, new QueueSource(trays), new ScoringConfig());

        private static Board FullBoard(params CellPos[] holes)
        {
            var cells = Enumerable.Repeat(0, 64).ToArray();
            foreach (var h in holes) cells[h.Y * 8 + h.X] = Board.Empty;
            return Board.FromArray(8, 8, cells);
        }

        private static Piece[] Ones() => new[] { P("1x1"), P("1x1"), P("1x1") };

        [Test]
        public void NewSession_IsPlayingWithFullTray()
        {
            var session = Session(new Board(8, 8), Ones());
            Assert.AreEqual(SessionState.Playing, session.State);
            Assert.AreEqual(3, session.Tray.Count(p => p.HasValue));
        }

        [Test]
        public void TryPlace_Valid_UpdatesBoardScoreAndEmptiesSlot()
        {
            var session = Session(new Board(8, 8), new[] { P("O2"), P("1x1"), P("1x1") });

            Assert.IsTrue(session.TryPlace(0, new CellPos(2, 2), out var outcome));

            Assert.AreEqual(0, session.Board.Get(new CellPos(3, 3)));
            Assert.AreEqual(4, session.Score);
            Assert.AreEqual(4, outcome.Score.Total);
            Assert.IsFalse(session.Tray[0].HasValue);
            Assert.AreEqual(1, session.MovesMade);
        }

        [Test]
        public void TryPlace_Invalid_ReturnsFalseAndChangesNothing()
        {
            var session = Session(new Board(8, 8), new[] { P("O2"), P("1x1"), P("1x1") }, Ones());
            session.TryPlace(1, new CellPos(0, 0), out _);
            var before = session.Board.ToArray();

            Assert.IsFalse(session.TryPlace(0, new CellPos(0, 0), out _), "occupied");
            Assert.IsFalse(session.TryPlace(0, new CellPos(7, 7), out _), "out of bounds");
            Assert.IsFalse(session.TryPlace(1, new CellPos(5, 5), out _), "empty slot");
            Assert.IsFalse(session.TryPlace(3, new CellPos(5, 5), out _), "bad index");
            Assert.IsFalse(session.TryPlace(-1, new CellPos(5, 5), out _), "negative index");

            CollectionAssert.AreEqual(before, session.Board.ToArray());
            Assert.AreEqual(1, session.MovesMade);
        }

        [Test]
        public void TryPlace_ThirdPiece_RefillsTray()
        {
            var session = Session(new Board(8, 8), Ones(), new[] { P("O2"), P("O2"), P("O2") });
            session.TryPlace(0, new CellPos(0, 0), out _);
            session.TryPlace(1, new CellPos(2, 0), out var second);
            session.TryPlace(2, new CellPos(4, 0), out var third);

            Assert.IsFalse(second.TrayRefilled);
            Assert.IsTrue(third.TrayRefilled);
            Assert.IsTrue(session.Tray.All(p => p.HasValue && p.Value.Shape.Id == "O2"));
        }

        [Test]
        public void TryPlace_ClearsLine_RaisesPlacedWithClear()
        {
            var board = new Board(8, 8);
            for (int x = 0; x < 7; x++) board.Place(P("1x1", 2), new CellPos(x, 0));
            var session = Session(board, new[] { P("1x1", 2), P("1x1"), P("1x1") });
            PlaceOutcome raised = null;
            session.Placed += o => raised = o;

            session.TryPlace(0, new CellPos(7, 0), out var outcome);

            Assert.AreSame(outcome, raised);
            Assert.AreEqual(1, outcome.Clear.Lines.Count);
            Assert.AreEqual(1, outcome.Combo);
            Assert.AreEqual(1 + 160 + 300, session.Score, "placement + perfect row + clean sheet");
        }

        [Test]
        public void Place_RefillThatFitsNowhere_TriggersGameOver()
        {
            var cells = new int[64];
            for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
                cells[y * 8 + x] = y == 0 ? (x == 7 ? Board.Empty : 1) : ((x + y) % 2 == 0 ? 1 : Board.Empty);
            var session = Session(Board.FromArray(8, 8, cells), Ones(), new[] { P("O3"), P("O3"), P("O3") });
            var states = new List<SessionState>();
            session.StateChanged += states.Add;

            session.TryPlace(0, new CellPos(0, 3), out var first);
            session.TryPlace(1, new CellPos(2, 3), out _);
            Assert.IsFalse(first.GameOver);
            Assert.AreEqual(SessionState.Playing, session.State);

            session.TryPlace(2, new CellPos(7, 0), out var last);

            Assert.AreEqual(1, last.Clear.Lines.Count, "the last piece completes row 0");
            Assert.IsTrue(last.TrayRefilled);
            Assert.IsTrue(last.GameOver);
            Assert.AreEqual(SessionState.AwaitingRevive, session.State);
            CollectionAssert.AreEqual(new[] { SessionState.AwaitingRevive }, states);
        }

        [Test]
        public void Place_RefillThatFitsOnlyAfterClear_KeepsPlaying()
        {
            var cells = new int[64];
            for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
                cells[y * 8 + x] = y == 0 ? (x == 7 ? Board.Empty : 1) : ((x + y) % 2 == 0 ? 1 : Board.Empty);
            var session = Session(Board.FromArray(8, 8, cells), Ones(), new[] { P("I5h"), P("I5h"), P("I5h") });

            session.TryPlace(0, new CellPos(0, 3), out _);
            session.TryPlace(1, new CellPos(2, 3), out _);
            session.TryPlace(2, new CellPos(7, 0), out var last);

            Assert.IsTrue(last.TrayRefilled);
            Assert.IsFalse(last.GameOver, "row 0 was cleared by this move, so the I5h refill fits there");
            Assert.AreEqual(SessionState.Playing, session.State);
        }

        [Test]
        public void GameOver_FirstTime_AwaitsRevive()
        {
            var session = Session(FullBoard(new CellPos(0, 0)), new[] { P("O2"), P("O2"), P("O2") });
            Assert.AreEqual(SessionState.AwaitingRevive, session.State);
            Assert.IsTrue(session.CanRevive);
        }

        [Test]
        public void Revive_GivesFittingTrayAndResumes()
        {
            var session = Session(FullBoard(new CellPos(0, 0)), new[] { P("O2"), P("O2"), P("O2") });
            session.Revive(ReviveSource.Ad);

            Assert.AreEqual(63 - 3 * 8, session.Board.FilledCount, "revive clears the three fullest lines");
            Assert.AreEqual(SessionState.Playing, session.State);
            Assert.IsTrue(session.AdReviveUsed);
            Assert.IsFalse(session.CanRevive, "not awaiting a revive any more");
            Assert.IsTrue(session.Tray.All(p => p.HasValue && p.Value.Shape.Id == "1x1"));
            Assert.IsTrue(session.TryPlace(0, new CellPos(0, 0), out _));
        }

        [Test]
        public void Revive_RaisesRevivedWithClearedLines()
        {
            var session = Session(FullBoard(new CellPos(0, 0)), new[] { P("O2"), P("O2"), P("O2") });
            IReadOnlyList<Line> lines = null;
            SessionState stateAtEvent = default;
            session.Revived += l => { lines = l; stateAtEvent = session.State; };

            session.Revive(ReviveSource.Ad);

            Assert.IsNotNull(lines);
            Assert.AreEqual(GameSession.ReviveClearedLines, lines.Count);
            Assert.AreEqual(SessionState.Playing, stateAtEvent, "raised once the session is playing again");
        }

        [Test]
        public void Revive_WhenNotAwaiting_DoesNotRaiseRevived()
        {
            var session = Session(new Board(8, 8), Ones());
            bool raised = false;
            session.Revived += _ => raised = true;
            session.Revive(ReviveSource.Ad);
            Assert.IsFalse(raised);
        }

        [Test]
        public void Revive_SecondGameOver_Ends()
        {
            // Same stuck-after-refill board as Place_RefillThatFitsNowhere_TriggersGameOver, but the revive is spent.
            var cells = new int[64];
            for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
                cells[y * 8 + x] = y == 0 ? (x == 7 ? Board.Empty : 1) : ((x + y) % 2 == 0 ? 1 : Board.Empty);
            var snapshot = Session(Board.FromArray(8, 8, cells), Ones()).ToSnapshot();
            snapshot.ReviveUsed = true;
            snapshot.CoinRevivesUsed = GameSession.MaxCoinRevives;
            var session = GameSession.FromSnapshot(snapshot, new QueueSource(new[] { P("O3"), P("O3"), P("O3") }), new ScoringConfig());

            session.TryPlace(0, new CellPos(0, 3), out _);
            session.TryPlace(1, new CellPos(2, 3), out _);
            session.TryPlace(2, new CellPos(7, 0), out var outcome);

            Assert.IsTrue(outcome.GameOver);
            Assert.AreEqual(SessionState.Ended, session.State);
            Assert.IsFalse(session.CanRevive);
        }

        [Test]
        public void Revive_WhenNotAwaiting_IsIgnored()
        {
            var session = Session(new Board(8, 8), Ones());
            session.Revive(ReviveSource.Ad);
            session.Revive(ReviveSource.Coins);
            Assert.IsFalse(session.AdReviveUsed);
            Assert.AreEqual(0, session.CoinRevivesUsed);
            Assert.AreEqual(SessionState.Playing, session.State);
        }

        [Test]
        public void DeclineRevive_Ends()
        {
            var session = Session(FullBoard(new CellPos(0, 0)), new[] { P("O2"), P("O2"), P("O2") });
            session.DeclineRevive();
            Assert.AreEqual(SessionState.Ended, session.State);
            Assert.IsFalse(session.TryPlace(0, new CellPos(0, 0), out _));
        }

        [Test]
        public void Revive_FullBoard_ClearsSpaceAndContinues()
        {
            var session = Session(FullBoard(), Ones());
            Assert.AreEqual(SessionState.AwaitingRevive, session.State);

            Assert.DoesNotThrow(() => session.Revive(ReviveSource.Ad));

            Assert.AreEqual(64 - 24, session.Board.FilledCount);
            Assert.AreEqual(SessionState.Playing, session.State);
        }

        [Test]
        public void Revive_ClearsWithoutScoring_AndRaisesPlaying()
        {
            var session = Session(FullBoard(new CellPos(0, 0)), new[] { P("O2"), P("O2"), P("O2") });
            var states = new System.Collections.Generic.List<SessionState>();
            session.StateChanged += states.Add;
            int score = session.Score;

            session.Revive(ReviveSource.Coins);

            Assert.AreEqual(score, session.Score);
            CollectionAssert.AreEqual(new[] { SessionState.Playing }, states);
        }

        private static GameSession AwaitingRevive(bool adUsed, int coinRevivesUsed)
        {
            var snapshot = Session(FullBoard(new CellPos(0, 0)), new[] { P("O2"), P("O2"), P("O2") }).ToSnapshot();
            snapshot.ReviveUsed = adUsed;
            snapshot.CoinRevivesUsed = coinRevivesUsed;
            return GameSession.FromSnapshot(snapshot, new QueueSource(), new ScoringConfig());
        }

        [TestCase(0, 100)]
        [TestCase(1, 200)]
        [TestCase(2, 400)]
        public void CoinRevive_CostRisesEachTime(int used, int cost)
        {
            var session = AwaitingRevive(adUsed: false, coinRevivesUsed: used);
            Assert.IsTrue(session.CanCoinRevive);
            Assert.AreEqual(cost, session.NextCoinReviveCost);
        }

        [Test]
        public void CoinRevive_AfterThree_IsGone()
        {
            var session = AwaitingRevive(adUsed: false, coinRevivesUsed: 3);
            Assert.IsFalse(session.CanCoinRevive);
            Assert.AreEqual(0, session.NextCoinReviveCost);
            Assert.IsTrue(session.CanRevive, "the ad revive is still there");

            session.Revive(ReviveSource.Coins);
            Assert.AreEqual(SessionState.AwaitingRevive, session.State);
            Assert.AreEqual(3, session.CoinRevivesUsed);
        }

        [Test]
        public void CoinRevive_CountsAndResumes()
        {
            var session = AwaitingRevive(adUsed: false, coinRevivesUsed: 1);
            session.Revive(ReviveSource.Coins);

            Assert.AreEqual(SessionState.Playing, session.State);
            Assert.AreEqual(2, session.CoinRevivesUsed);
            Assert.IsFalse(session.AdReviveUsed);
        }

        [Test]
        public void AdRevive_OnlyOnce_CoinsStillOffered()
        {
            var session = AwaitingRevive(adUsed: true, coinRevivesUsed: 0);
            Assert.IsFalse(session.CanAdRevive);
            Assert.IsTrue(session.CanCoinRevive);
            Assert.IsTrue(session.CanRevive);

            session.Revive(ReviveSource.Ad);
            Assert.AreEqual(SessionState.AwaitingRevive, session.State, "a spent ad revive is ignored");

            session.Revive(ReviveSource.Coins);
            Assert.AreEqual(SessionState.Playing, session.State);
        }

        [Test]
        public void GameOver_AdUsedButCoinsLeft_StillAwaitsRevive()
        {
            var cells = new int[64];
            for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
                cells[y * 8 + x] = y == 0 ? (x == 7 ? Board.Empty : 1) : ((x + y) % 2 == 0 ? 1 : Board.Empty);
            var snapshot = Session(Board.FromArray(8, 8, cells), Ones()).ToSnapshot();
            snapshot.ReviveUsed = true;
            snapshot.CoinRevivesUsed = 2;
            var session = GameSession.FromSnapshot(snapshot, new QueueSource(new[] { P("O3"), P("O3"), P("O3") }), new ScoringConfig());

            session.TryPlace(0, new CellPos(0, 3), out _);
            session.TryPlace(1, new CellPos(2, 3), out _);
            session.TryPlace(2, new CellPos(7, 0), out var outcome);

            Assert.IsTrue(outcome.GameOver);
            Assert.AreEqual(SessionState.AwaitingRevive, session.State);
            Assert.AreEqual(400, session.NextCoinReviveCost);
        }

        [Test]
        public void Snapshot_KeepsReviveCounters()
        {
            var session = AwaitingRevive(adUsed: true, coinRevivesUsed: 2);
            var restored = GameSession.FromSnapshot(session.ToSnapshot(), new QueueSource(), new ScoringConfig());
            Assert.IsTrue(restored.AdReviveUsed);
            Assert.AreEqual(2, restored.CoinRevivesUsed);
        }

        [Test]
        public void Snapshot_RoundTrip_RestoresBoardTrayScoreCombo()
        {
            var board = new Board(8, 8);
            for (int x = 0; x < 7; x++) board.Place(P("1x1", 3), new CellPos(x, 0));
            var session = Session(board, new[] { P("1x1", 3), P("O2", 1), P("I3v", 4) });
            session.TryPlace(0, new CellPos(7, 0), out _);
            session.TryPlace(1, new CellPos(4, 4), out _);

            var snap = session.ToSnapshot();
            var restored = GameSession.FromSnapshot(snap, new QueueSource(), new ScoringConfig());

            CollectionAssert.AreEqual(session.Board.ToArray(), restored.Board.ToArray());
            CollectionAssert.AreEqual(session.Tray.Select(p => p?.ToString()), restored.Tray.Select(p => p?.ToString()));
            Assert.AreEqual(session.Score, restored.Score);
            Assert.AreEqual(session.Combo, restored.Combo);
            Assert.AreEqual(session.MovesMade, restored.MovesMade);
            Assert.AreEqual(session.State, restored.State);
            Assert.AreEqual(new[] { null, null, "I3v" }, snap.TrayShapeIds);
            Assert.AreEqual(new[] { -1, -1, 4 }, snap.TraySports);
        }

        [Test]
        public void Snapshot_RestoresComboWindow()
        {
            var board = new Board(8, 8);
            for (int x = 0; x < 7; x++) board.Place(P("1x1"), new CellPos(x, 0));
            var session = Session(board, new[] { P("1x1"), P("1x1"), P("1x1") }, Ones());
            session.TryPlace(0, new CellPos(7, 0), out _);
            session.TryPlace(1, new CellPos(0, 5), out _);
            session.TryPlace(2, new CellPos(2, 5), out _);

            var snap = session.ToSnapshot();
            Assert.AreEqual(1, snap.Combo);
            Assert.AreEqual(2, snap.MovesSinceClear);
        }

        [Test]
        public void Snapshot_Restore_ContinuesSameRandomSequence()
        {
            var genA = new PieceGenerator(PieceShapeLibrary.Standard, 5, new XorShiftRandom(1));
            var a = new GameSession(new Board(8, 8), genA, new ScoringConfig());
            for (int move = 0; move < 5; move++)
            {
                int slot = Enumerable.Range(0, 3).First(i => a.Tray[i].HasValue && a.Board.CanPlaceAnywhere(a.Tray[i].Value.Shape));
                a.TryPlace(slot, a.Board.ValidOrigins(a.Tray[slot].Value.Shape).First(), out _);
            }

            var genB = new PieceGenerator(PieceShapeLibrary.Standard, 5, new XorShiftRandom(999));
            var b = GameSession.FromSnapshot(a.ToSnapshot(), genB, new ScoringConfig());

            CollectionAssert.AreEqual(genA.NextTray(a.Board, false).Select(p => p.ToString()),
                                      genB.NextTray(b.Board, false).Select(p => p.ToString()));
        }
    }
}
