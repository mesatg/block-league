using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class GeneratorTests
    {
        private const int Sports = 5;

        private static PieceGenerator Gen(uint seed) =>
            new PieceGenerator(PieceShapeLibrary.Standard, Sports, new XorShiftRandom(seed));

        /// <summary>Full board except the given empty cells.</summary>
        private static Board BoardWithHoles(params CellPos[] holes)
        {
            var cells = Enumerable.Repeat(0, 64).ToArray();
            foreach (var h in holes) cells[h.Y * 8 + h.X] = Board.Empty;
            return Board.FromArray(8, 8, cells);
        }

        [Test]
        public void XorShift_SameSeed_SameSequence()
        {
            var a = new XorShiftRandom(42);
            var b = new XorShiftRandom(42);
            for (int i = 0; i < 1000; i++) Assert.AreEqual(a.Next(1000), b.Next(1000));
        }

        [Test]
        public void XorShift_DifferentSeeds_Differ()
        {
            var a = new XorShiftRandom(1);
            var b = new XorShiftRandom(2);
            Assert.IsFalse(Enumerable.Range(0, 20).All(_ => a.Next(1000) == b.Next(1000)));
        }

        [Test]
        public void XorShift_ZeroSeed_StillRandom()
        {
            var r = new XorShiftRandom(0);
            Assert.AreNotEqual(0u, r.State);
            Assert.IsFalse(Enumerable.Range(0, 10).Select(_ => r.Next(100)).Distinct().Count() == 1);
        }

        [Test]
        public void XorShift_StateRoundTrip_ContinuesSequence()
        {
            var a = new XorShiftRandom(7);
            for (int i = 0; i < 50; i++) a.Next(10);
            var b = new XorShiftRandom(99) { State = a.State };
            for (int i = 0; i < 100; i++) Assert.AreEqual(a.Next(1000), b.Next(1000));
        }

        [Test]
        public void XorShift_NextIsInRange()
        {
            var r = new XorShiftRandom(3);
            for (int i = 0; i < 10000; i++)
            {
                int v = r.Next(7);
                Assert.That(v, Is.InRange(0, 6));
                double d = r.NextDouble();
                Assert.That(d, Is.GreaterThanOrEqualTo(0.0).And.LessThan(1.0));
            }
        }

        [Test]
        public void NextPiece_SportsRoughlyUniform()
        {
            var gen = Gen(11);
            var counts = new int[Sports];
            for (int i = 0; i < 10000; i++) counts[gen.NextPiece().Sport]++;
            foreach (int c in counts) Assert.That(c / 10000.0, Is.InRange(0.18, 0.22));
        }

        [Test]
        public void NextPiece_RespectsWeights()
        {
            var gen = Gen(12);
            var ids = Enumerable.Range(0, 20000).Select(_ => gen.NextPiece().Shape.Id).ToList();
            Assert.Greater(ids.Count(id => id == "1x1"), ids.Count(id => id == "O3") * 2);
        }

        [Test]
        public void NextTray_SameSeed_SameTray()
        {
            var board = new Board(8, 8);
            var a = Gen(5).NextTray(board, false);
            var b = Gen(5).NextTray(board, false);
            CollectionAssert.AreEqual(a.Select(p => p.ToString()), b.Select(p => p.ToString()));
            Assert.AreEqual(3, a.Length);
        }

        [Test]
        public void NextTray_AtLeastOneFits_WhenPossible()
        {
            var board = BoardWithHoles(new CellPos(3, 3), new CellPos(4, 3), new CellPos(3, 4), new CellPos(4, 4));
            var gen = Gen(21);
            for (int i = 0; i < 200; i++)
            {
                var tray = gen.NextTray(board, false);
                Assert.IsTrue(tray.Any(p => board.CanPlaceAnywhere(p.Shape)), $"tray {i}: {string.Join(",", tray)}");
            }
        }

        [Test]
        public void NextTray_GuaranteedFit_EveryPieceFits()
        {
            var board = BoardWithHoles(new CellPos(2, 6), new CellPos(3, 6), new CellPos(4, 6));
            var gen = Gen(22);
            for (int i = 0; i < 100; i++)
            {
                var tray = gen.NextTray(board, true);
                Assert.IsTrue(tray.All(p => board.CanPlaceAnywhere(p.Shape)), $"tray {i}: {string.Join(",", tray)}");
            }
        }

        [Test]
        public void NextTray_GuaranteedFit_WholeTrayIsPlayable()
        {
            // One 2x2 pocket (plus (2,0) touching it) and single holes elsewhere, so every row and column stays
            // incomplete even after the pocket is filled: only one 2-cell-or-larger piece can ever be played.
            var holes = new List<CellPos>
            {
                new CellPos(0, 0), new CellPos(1, 0), new CellPos(0, 1), new CellPos(1, 1), new CellPos(2, 0),
                new CellPos(3, 1), new CellPos(5, 2), new CellPos(4, 3), new CellPos(6, 4), new CellPos(0, 5),
                new CellPos(7, 6), new CellPos(1, 7),
            };
            var board = BoardWithHoles(holes.ToArray());
            var scoring = new ScoringConfig();
            var gen = Gen(24);

            for (int i = 0; i < 100; i++)
            {
                var tray = gen.NextTray(board, true);
                Assert.IsTrue(AssistEvaluator.Evaluate(board, tray, scoring).AllFit, $"tray {i}: {string.Join(",", tray)}");
            }
        }

        [Test]
        public void NextTray_GuaranteedFit_FullBoard_ReturnsTrayWithoutThrowing()
        {
            var tray = Gen(23).NextTray(BoardWithHoles(), true);
            Assert.AreEqual(3, tray.Length);
        }

        [Test]
        public void RngState_RoundTrip_ContinuesTraySequence()
        {
            var board = new Board(8, 8);
            var a = Gen(30);
            a.NextTray(board, false);
            var b = Gen(31);
            b.RngState = a.RngState;
            CollectionAssert.AreEqual(a.NextTray(board, false).Select(p => p.ToString()),
                                      b.NextTray(board, false).Select(p => p.ToString()));
        }
    }
}
