namespace BlockLeague.Core
{
    /// <summary>Everything a view needs to animate one successful placement.</summary>
    public sealed class PlaceOutcome
    {
        public Piece Piece { get; }
        public CellPos Origin { get; }
        public ClearResult Clear { get; }
        public MoveScore Score { get; }
        public int Combo { get; }
        public bool TrayRefilled { get; }
        public bool GameOver { get; }

        public PlaceOutcome(Piece piece, CellPos origin, ClearResult clear, MoveScore score, int combo, bool trayRefilled, bool gameOver)
        {
            Piece = piece;
            Origin = origin;
            Clear = clear;
            Score = score;
            Combo = combo;
            TrayRefilled = trayRefilled;
            GameOver = gameOver;
        }
    }
}
