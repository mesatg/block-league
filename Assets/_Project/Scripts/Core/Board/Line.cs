namespace BlockLeague.Core
{
    /// <summary>A full row or column of the board.</summary>
    public readonly struct Line
    {
        public readonly bool IsRow;
        public readonly int Index;

        public Line(bool isRow, int index)
        {
            IsRow = isRow;
            Index = index;
        }

        public override string ToString() => (IsRow ? "row " : "col ") + Index;
    }
}
