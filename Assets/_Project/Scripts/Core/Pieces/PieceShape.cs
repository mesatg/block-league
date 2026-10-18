using System;
using System.Collections.Generic;
using System.Linq;

namespace BlockLeague.Core
{
    /// <summary>An immutable block shape. Cells are normalized so the lowest X and Y are 0.</summary>
    public sealed class PieceShape
    {
        public string Id { get; }
        public int Weight { get; }
        public IReadOnlyList<CellPos> Cells { get; }
        public int Width { get; }
        public int Height { get; }
        public int CellCount => Cells.Count;

        public PieceShape(string id, int weight, params CellPos[] cells)
        {
            if (cells == null || cells.Length == 0) throw new ArgumentException("A shape needs at least one cell.", nameof(cells));

            int minX = cells.Min(c => c.X);
            int minY = cells.Min(c => c.Y);
            var normalized = cells.Select(c => new CellPos(c.X - minX, c.Y - minY)).Distinct().ToArray();

            Id = id;
            Weight = weight;
            Cells = normalized;
            Width = normalized.Max(c => c.X) + 1;
            Height = normalized.Max(c => c.Y) + 1;
        }

        /// <summary>Builds a shape from text rows written top to bottom, where '#' marks a cell.</summary>
        public static PieceShape FromRows(string id, int weight, params string[] rows)
        {
            var cells = new List<CellPos>();
            for (int r = 0; r < rows.Length; r++)
            {
                int y = rows.Length - 1 - r;
                for (int x = 0; x < rows[r].Length; x++)
                {
                    if (rows[r][x] == '#') cells.Add(new CellPos(x, y));
                }
            }
            return new PieceShape(id, weight, cells.ToArray());
        }

        public override string ToString() => Id;
    }
}
