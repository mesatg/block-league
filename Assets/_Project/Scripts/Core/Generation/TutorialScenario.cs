using System.Linq;

namespace BlockLeague.Core
{
    /// <summary>The scripted opening of the very first game: clear a line, then a combo with a PERFECT football row.</summary>
    public sealed class TutorialScenario
    {
        public int[] InitialBoard;
        public Piece[] FirstTray;
        public CellPos[] HintOrigins;
        public int[] HintTrayIndices;

        public static TutorialScenario Default()
        {
            const int width = 8;
            var board = Enumerable.Repeat(Board.Empty, width * 8).ToArray();
            int[] mixedRow = { 1, 2, 3, 4, 1, 2 };
            for (int x = 0; x < mixedRow.Length; x++)
            {
                board[0 * width + x] = mixedRow[x];
                board[1 * width + x] = 0; // football
            }

            var bar = PieceShapeLibrary.ById("I2h");
            return new TutorialScenario
            {
                InitialBoard = board,
                FirstTray = new[] { new Piece(bar, 1), new Piece(bar, 0), new Piece(PieceShapeLibrary.ById("O2"), 2) },
                HintOrigins = new[] { new CellPos(6, 0), new CellPos(6, 1) },
                HintTrayIndices = new[] { 0, 1 },
            };
        }
    }
}
