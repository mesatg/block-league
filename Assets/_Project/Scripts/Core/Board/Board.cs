using System;
using System.Collections.Generic;

namespace BlockLeague.Core
{
    /// <summary>The play grid. Each cell holds a sport index or <see cref="Empty"/>. Clearing never shifts cells.</summary>
    public sealed class Board
    {
        public const int Empty = -1;

        private readonly int[] _cells;

        public int Width { get; }
        public int Height { get; }
        public int FilledCount { get; private set; }
        public float FillRatio => (float)FilledCount / _cells.Length;
        public bool IsEmpty => FilledCount == 0;

        public Board(int width, int height)
        {
            if (width <= 0 || height <= 0) throw new ArgumentException("Board size must be positive.");
            Width = width;
            Height = height;
            _cells = new int[width * height];
            for (int i = 0; i < _cells.Length; i++) _cells[i] = Empty;
        }

        public static Board FromArray(int width, int height, int[] cells)
        {
            if (cells == null || cells.Length != width * height)
                throw new ArgumentException($"Expected {width * height} cells.", nameof(cells));

            var board = new Board(width, height);
            for (int i = 0; i < cells.Length; i++)
            {
                board._cells[i] = cells[i] < 0 ? Empty : cells[i];
                if (board._cells[i] != Empty) board.FilledCount++;
            }
            return board;
        }

        public int[] ToArray() => (int[])_cells.Clone();

        public Board Clone() => FromArray(Width, Height, _cells);

        /// <summary>Overwrites this board with the contents of another one of the same size (a reusable snapshot, no allocation).</summary>
        public void CopyFrom(Board other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            if (other.Width != Width || other.Height != Height)
                throw new ArgumentException($"Board sizes differ: {Width}x{Height} vs {other.Width}x{other.Height}.", nameof(other));

            Array.Copy(other._cells, _cells, _cells.Length);
            FilledCount = other.FilledCount;
        }

        public bool InBounds(CellPos p) => p.X >= 0 && p.Y >= 0 && p.X < Width && p.Y < Height;

        public int Get(CellPos p) => _cells[Index(p)];

        public bool CanPlace(PieceShape shape, CellPos origin)
        {
            foreach (var cell in shape.Cells)
            {
                var p = origin + cell;
                if (!InBounds(p) || _cells[Index(p)] != Empty) return false;
            }
            return true;
        }

        public void Place(Piece piece, CellPos origin)
        {
            if (!CanPlace(piece.Shape, origin))
                throw new InvalidOperationException($"Cannot place {piece} at {origin}.");

            foreach (var cell in piece.Shape.Cells) _cells[Index(origin + cell)] = piece.Sport;
            FilledCount += piece.Shape.CellCount;
        }

        public IEnumerable<CellPos> ValidOrigins(PieceShape shape)
        {
            for (int y = 0; y <= Height - shape.Height; y++)
            for (int x = 0; x <= Width - shape.Width; x++)
            {
                var origin = new CellPos(x, y);
                if (CanPlace(shape, origin)) yield return origin;
            }
        }

        public bool CanPlaceAnywhere(PieceShape shape)
        {
            foreach (var _ in ValidOrigins(shape)) return true;
            return false;
        }

        /// <summary>Clears every full row and column at once and reports what was in them.</summary>
        public ClearResult ClearFullLines()
        {
            var lines = new List<LineInfo>();
            for (int y = 0; y < Height; y++)
                if (IsRowFull(y)) lines.Add(Describe(new Line(true, y)));
            for (int x = 0; x < Width; x++)
                if (IsColumnFull(x)) lines.Add(Describe(new Line(false, x)));

            if (lines.Count == 0) return ClearResult.None;

            int cleared = 0;
            foreach (var info in lines)
            {
                foreach (var p in CellsOf(info.Line))
                {
                    int i = Index(p);
                    if (_cells[i] == Empty) continue; // intersection already cleared
                    _cells[i] = Empty;
                    cleared++;
                }
            }
            FilledCount -= cleared;
            return new ClearResult(lines, cleared);
        }

        /// <summary>
        /// Empties the most filled rows or columns, one at a time (ties: rows first, then the lower index), without
        /// scoring. Used by Revive to open up a stuck board. Returns how many cells were emptied; the lines that held
        /// cells are added to <paramref name="clearedLines"/> when given.
        /// </summary>
        public int ClearFullestLines(int count, List<Line> clearedLines = null)
        {
            int cleared = 0;
            for (int n = 0; n < count; n++)
            {
                Line best = default;
                int bestFilled = 0;
                for (int y = 0; y < Height; y++)
                {
                    int filled = CountFilled(new Line(true, y));
                    if (filled > bestFilled) { bestFilled = filled; best = new Line(true, y); }
                }
                for (int x = 0; x < Width; x++)
                {
                    int filled = CountFilled(new Line(false, x));
                    if (filled > bestFilled) { bestFilled = filled; best = new Line(false, x); }
                }
                if (bestFilled == 0) break;

                clearedLines?.Add(best);
                foreach (var p in CellsOf(best))
                {
                    int i = Index(p);
                    if (_cells[i] == Empty) continue;
                    _cells[i] = Empty;
                    cleared++;
                }
            }
            FilledCount -= cleared;
            return cleared;
        }

        private int CountFilled(Line line)
        {
            int filled = 0;
            foreach (var p in CellsOf(line))
                if (_cells[Index(p)] != Empty) filled++;
            return filled;
        }

        private bool IsRowFull(int y)
        {
            for (int x = 0; x < Width; x++)
                if (_cells[y * Width + x] == Empty) return false;
            return true;
        }

        private bool IsColumnFull(int x)
        {
            for (int y = 0; y < Height; y++)
                if (_cells[y * Width + x] == Empty) return false;
            return true;
        }

        private LineInfo Describe(Line line)
        {
            var counts = new Dictionary<int, int>();
            int length = 0;
            foreach (var p in CellsOf(line))
            {
                int sport = _cells[Index(p)];
                counts.TryGetValue(sport, out int n);
                counts[sport] = n + 1;
                length++;
            }

            int bestSport = Empty, bestCount = 0;
            foreach (var pair in counts)
            {
                if (pair.Value > bestCount || (pair.Value == bestCount && pair.Key < bestSport))
                {
                    bestSport = pair.Key;
                    bestCount = pair.Value;
                }
            }
            return new LineInfo(line, bestSport, bestCount, length);
        }

        private IEnumerable<CellPos> CellsOf(Line line)
        {
            if (line.IsRow)
                for (int x = 0; x < Width; x++) yield return new CellPos(x, line.Index);
            else
                for (int y = 0; y < Height; y++) yield return new CellPos(line.Index, y);
        }

        private int Index(CellPos p) => p.Y * Width + p.X;
    }
}
