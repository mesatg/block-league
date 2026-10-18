namespace BlockLeague.Core
{
    /// <summary>Supplies the next three pieces for a board.</summary>
    public interface ITraySource
    {
        /// <param name="guaranteedFit">When true every returned piece fits the board on its own (used by Revive).</param>
        Piece[] NextTray(Board board, bool guaranteedFit);

        uint RngState { get; set; }
    }
}
