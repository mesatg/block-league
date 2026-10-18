namespace BlockLeague.Core
{
    /// <summary>A shape coloured with one sport (an index into the mode's sport list).</summary>
    public readonly struct Piece
    {
        public readonly PieceShape Shape;
        public readonly int Sport;

        public Piece(PieceShape shape, int sport)
        {
            Shape = shape;
            Sport = sport;
        }

        public override string ToString() => $"{Shape.Id}/s{Sport}";
    }
}
