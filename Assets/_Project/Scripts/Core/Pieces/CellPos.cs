using System;

namespace BlockLeague.Core
{
    /// <summary>A grid coordinate. X is the column (left to right), Y is the row (bottom to top).</summary>
    public readonly struct CellPos : IEquatable<CellPos>
    {
        public readonly int X;
        public readonly int Y;

        public CellPos(int x, int y)
        {
            X = x;
            Y = y;
        }

        public static CellPos operator +(CellPos a, CellPos b) => new CellPos(a.X + b.X, a.Y + b.Y);

        public bool Equals(CellPos other) => X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is CellPos other && Equals(other);
        public override int GetHashCode() => (X * 397) ^ Y;
        public override string ToString() => $"({X},{Y})";
    }
}
