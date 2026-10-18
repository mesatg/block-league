using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class PieceShapeTests
    {
        [Test]
        public void Constructor_NormalizesCellsToOrigin()
        {
            var shape = new PieceShape("t", 1, new CellPos(2, 3), new CellPos(3, 3));

            CollectionAssert.AreEquivalent(new[] { new CellPos(0, 0), new CellPos(1, 0) }, shape.Cells);
            Assert.AreEqual(2, shape.Width);
            Assert.AreEqual(1, shape.Height);
            Assert.AreEqual(2, shape.CellCount);
        }

        [Test]
        public void Standard_ContainsSpecShapes()
        {
            var expected = new[]
            {
                "1x1", "I2h", "I2v", "I3h", "I3v", "I4h", "I4v", "I5h", "I5v",
                "O2", "O3", "R2x3", "R3x2",
                "L0", "L90", "L180", "L270", "J0", "J90", "J180", "J270",
                "T0", "T90", "T180", "T270", "S_h", "S_v", "Z_h", "Z_v",
                "C2_0", "C2_90", "C2_180", "C2_270", "C3_0", "C3_90", "C3_180", "C3_270",
            };
            var ids = PieceShapeLibrary.Standard.Select(s => s.Id).ToList();

            CollectionAssert.IsSubsetOf(expected, ids);
        }

        [TestCase("O3", 9)]
        [TestCase("I5h", 5)]
        [TestCase("C2_0", 3)]
        [TestCase("C3_0", 5)]
        [TestCase("T0", 4)]
        [TestCase("L0", 4)]
        [TestCase("R2x3", 6)]
        public void Standard_CellCounts(string id, int count)
        {
            Assert.AreEqual(count, PieceShapeLibrary.ById(id).CellCount);
        }

        [Test]
        public void Standard_RotationsAreDistinctShapes()
        {
            var signatures = PieceShapeLibrary.Standard
                .Select(s => string.Join(";", s.Cells.OrderBy(c => c.Y).ThenBy(c => c.X).Select(c => c.X + "," + c.Y)))
                .ToList();

            Assert.AreEqual(signatures.Count, signatures.Distinct().Count());
        }

        [Test]
        public void Standard_IdsAreUnique()
        {
            var ids = PieceShapeLibrary.Standard.Select(s => s.Id).ToList();
            Assert.AreEqual(ids.Count, ids.Distinct().Count());
        }

        [Test]
        public void ById_Unknown_Throws()
        {
            Assert.Throws<KeyNotFoundException>(() => PieceShapeLibrary.ById("nope"));
        }

        [Test]
        public void Standard_SmallShapesWeighMore()
        {
            Assert.Greater(PieceShapeLibrary.ById("1x1").Weight, PieceShapeLibrary.ById("O3").Weight);
            Assert.Greater(PieceShapeLibrary.ById("I2h").Weight, PieceShapeLibrary.ById("I5h").Weight);
        }

        [Test]
        public void Piece_HoldsShapeAndSport()
        {
            var piece = new Piece(PieceShapeLibrary.ById("O2"), 3);
            Assert.AreEqual("O2", piece.Shape.Id);
            Assert.AreEqual(3, piece.Sport);
        }
    }
}
