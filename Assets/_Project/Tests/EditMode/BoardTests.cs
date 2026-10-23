using System.Collections.Generic;
using System;
using System.Linq;
using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class BoardTests
    {
        private static PieceShape S(string id) => PieceShapeLibrary.ById(id);

        private static void FillRow(Board board, int y, int sport = 0, int skipX = -1)
        {
            for (int x = 0; x < board.Width; x++)
                if (x != skipX) board.Place(new Piece(S("1x1"), sport), new CellPos(x, y));
        }

        [Test]
        public void NewBoard_IsEmpty()
        {
            var board = new Board(8, 8);
            Assert.IsTrue(board.IsEmpty);
            Assert.AreEqual(Board.Empty, board.Get(new CellPos(3, 3)));
        }

        [Test]
        public void CanPlace_InsideEmpty_True()
        {
            Assert.IsTrue(new Board(8, 8).CanPlace(S("O3"), new CellPos(5, 5)));
        }

        [Test]
        public void CanPlace_Overlap_False()
        {
            var board = new Board(8, 8);
            board.Place(new Piece(S("1x1"), 0), new CellPos(1, 1));
            Assert.IsFalse(board.CanPlace(S("O2"), new CellPos(0, 0)));
        }

        [Test]
        public void CanPlace_PartlyOutOfBounds_False()
        {
            Assert.IsFalse(new Board(8, 8).CanPlace(S("I3h"), new CellPos(6, 0)));
        }

        [Test]
        public void CanPlace_NegativeOrigin_False()
        {
            Assert.IsFalse(new Board(8, 8).CanPlace(S("1x1"), new CellPos(-1, 0)));
        }

        [Test]
        public void Place_WritesSportIntoCells()
        {
            var board = new Board(8, 8);
            board.Place(new Piece(S("I2h"), 3), new CellPos(2, 4));

            Assert.AreEqual(3, board.Get(new CellPos(2, 4)));
            Assert.AreEqual(3, board.Get(new CellPos(3, 4)));
            Assert.AreEqual(Board.Empty, board.Get(new CellPos(4, 4)));
            Assert.AreEqual(2, board.FilledCount);
        }

        [Test]
        public void Place_Invalid_Throws()
        {
            var board = new Board(8, 8);
            Assert.Throws<InvalidOperationException>(() => board.Place(new Piece(S("I3h"), 0), new CellPos(7, 0)));
        }

        [Test]
        public void ClearFullLines_SingleRow_ClearsEightCells()
        {
            var board = new Board(8, 8);
            FillRow(board, 0);
            board.Place(new Piece(S("1x1"), 1), new CellPos(0, 1));

            var result = board.ClearFullLines();

            Assert.AreEqual(8, result.UniqueCellsCleared);
            Assert.AreEqual(1, result.Lines.Count);
            Assert.IsTrue(result.Lines[0].Line.IsRow);
            Assert.AreEqual(0, result.Lines[0].Line.Index);
            Assert.AreEqual(1, board.FilledCount);
            Assert.AreEqual(1, board.Get(new CellPos(0, 1)), "no gravity: row 1 stays where it was");
        }

        [Test]
        public void ClearFullLines_RowAndColumn_IntersectionCountedOnce()
        {
            var board = new Board(8, 8);
            FillRow(board, 0);
            for (int y = 1; y < 8; y++) board.Place(new Piece(S("1x1"), 0), new CellPos(0, y));

            var result = board.ClearFullLines();

            Assert.AreEqual(15, result.UniqueCellsCleared);
            Assert.AreEqual(2, result.Lines.Count);
            Assert.IsTrue(board.IsEmpty);
        }

        [Test]
        public void ClearFullLines_ReportsDominantSport()
        {
            var board = new Board(8, 8);
            for (int x = 0; x < 6; x++) board.Place(new Piece(S("1x1"), 2), new CellPos(x, 0));
            board.Place(new Piece(S("I2h"), 4), new CellPos(6, 0));

            var info = board.ClearFullLines().Lines.Single();

            Assert.AreEqual(2, info.DominantSport);
            Assert.AreEqual(6, info.DominantCount);
            Assert.AreEqual(8, info.Length);
        }

        [Test]
        public void ClearFullLines_NoFullLines_ReturnsNone()
        {
            var board = new Board(8, 8);
            FillRow(board, 0, skipX: 3);

            var result = board.ClearFullLines();

            Assert.AreEqual(0, result.Lines.Count);
            Assert.AreEqual(0, result.UniqueCellsCleared);
            Assert.AreEqual(7, board.FilledCount);
        }

        [Test]
        public void CanPlaceAnywhere_FullBoardExceptOneCell()
        {
            var cells = Enumerable.Repeat(0, 64).ToArray();
            cells[5 * 8 + 5] = Board.Empty;
            var board = Board.FromArray(8, 8, cells);

            Assert.IsTrue(board.CanPlaceAnywhere(S("1x1")));
            Assert.IsFalse(board.CanPlaceAnywhere(S("I2h")));
            CollectionAssert.AreEqual(new[] { new CellPos(5, 5) }, board.ValidOrigins(S("1x1")).ToArray());
        }

        [Test]
        public void FillRatio_CountsFilledCells()
        {
            var board = new Board(8, 8);
            FillRow(board, 0);
            FillRow(board, 1, skipX: 0);
            Assert.AreEqual(15f / 64f, board.FillRatio, 1e-6);
        }

        [Test]
        public void ClearFullestLines_PicksMostFilledFirst()
        {
            var board = new Board(8, 8);
            for (int x = 0; x < 7; x++) board.Place(new Piece(S("1x1"), 0), new CellPos(x, 4)); // row 4: 7
            for (int x = 0; x < 5; x++) board.Place(new Piece(S("1x1"), 1), new CellPos(x, 7)); // row 7: 5
            for (int y = 0; y < 4; y++) board.Place(new Piece(S("1x1"), 2), new CellPos(6, y)); // col 6: 4 (+1 in row 4)

            // Greedy: row 4 (7), then row 7 (5), then column 6 (4 left after row 4 went).
            Assert.AreEqual(16, board.ClearFullestLines(3));
            Assert.IsTrue(board.IsEmpty);
        }

        [Test]
        public void ClearFullestLines_StopsAtTheCount()
        {
            var board = new Board(8, 8);
            for (int y = 0; y < 4; y++)
            for (int x = 0; x < 8 - y; x++)
                board.Place(new Piece(S("1x1"), 0), new CellPos(x, y)); // rows of 8, 7, 6, 5

            Assert.AreEqual(8 + 7 + 6, board.ClearFullestLines(3));
            Assert.AreEqual(5, board.FilledCount, "the least filled row stays");
        }

        [Test]
        public void Board_CopyFrom_IsIndependentCopy()
        {
            var source = new Board(8, 8);
            source.Place(new Piece(S("1x1"), 2), new CellPos(3, 4));
            var copy = new Board(8, 8);
            copy.Place(new Piece(S("1x1"), 0), new CellPos(0, 0)); // stale content must be replaced

            copy.CopyFrom(source);

            Assert.AreEqual(2, copy.Get(new CellPos(3, 4)));
            Assert.AreEqual(Board.Empty, copy.Get(new CellPos(0, 0)));
            Assert.AreEqual(1, copy.FilledCount);

            source.Place(new Piece(S("1x1"), 1), new CellPos(5, 5));
            Assert.AreEqual(Board.Empty, copy.Get(new CellPos(5, 5)), "later changes of the source do not leak into the copy");
            Assert.AreEqual(1, copy.FilledCount);
        }

        [Test]
        public void Board_CopyFrom_DifferentSize_Throws()
        {
            Assert.Throws<System.ArgumentException>(() => new Board(8, 8).CopyFrom(new Board(6, 6)));
        }

        [Test]
        public void ClearFullestLines_ReportsTheClearedLines()
        {
            var board = new Board(8, 8);
            for (int x = 0; x < 7; x++) board.Place(new Piece(S("1x1"), 0), new CellPos(x, 4));
            for (int x = 0; x < 5; x++) board.Place(new Piece(S("1x1"), 1), new CellPos(x, 7));

            var lines = new List<Line>();
            board.ClearFullestLines(3, lines);

            Assert.AreEqual(2, lines.Count, "only lines that held cells are reported");
            Assert.IsTrue(lines[0].IsRow && lines[0].Index == 4);
            Assert.IsTrue(lines[1].IsRow && lines[1].Index == 7);
        }

        [Test]
        public void ClearFullestLines_EmptyBoard_ReturnsZero()
        {
            Assert.AreEqual(0, new Board(8, 8).ClearFullestLines(3));
        }

        [Test]
        public void FromArray_ToArray_RoundTrips()
        {
            var cells = Enumerable.Range(0, 64).Select(i => i % 3 == 0 ? Board.Empty : i % 5).ToArray();
            CollectionAssert.AreEqual(cells, Board.FromArray(8, 8, cells).ToArray());
        }

        [Test]
        public void FromArray_WrongLength_Throws()
        {
            Assert.Throws<ArgumentException>(() => Board.FromArray(8, 8, new int[10]));
        }

        [Test]
        public void Clone_IsIndependent()
        {
            var board = new Board(8, 8);
            var clone = board.Clone();
            clone.Place(new Piece(S("1x1"), 1), new CellPos(0, 0));

            Assert.IsTrue(board.IsEmpty);
            Assert.AreEqual(1, clone.FilledCount);
        }
    }
}
