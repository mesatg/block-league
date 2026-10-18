using System.Collections.Generic;

namespace BlockLeague.Core
{
    /// <summary>The standard v1 shape set with relative spawn weights (small shapes appear more often).</summary>
    public static class PieceShapeLibrary
    {
        private const int Tiny = 10;  // 1-2 cells
        private const int Three = 9;
        private const int Four = 8;
        private const int Five = 6;
        private const int Rect = 4;   // 2x3 / 3x2
        private const int Big = 3;    // 3x3

        public static IReadOnlyList<PieceShape> Standard { get; } = new[]
        {
            PieceShape.FromRows("1x1", Tiny, "#"),
            PieceShape.FromRows("I2h", Tiny, "##"),
            PieceShape.FromRows("I2v", Tiny, "#", "#"),
            PieceShape.FromRows("I3h", Three, "###"),
            PieceShape.FromRows("I3v", Three, "#", "#", "#"),
            PieceShape.FromRows("I4h", Four, "####"),
            PieceShape.FromRows("I4v", Four, "#", "#", "#", "#"),
            PieceShape.FromRows("I5h", Five, "#####"),
            PieceShape.FromRows("I5v", Five, "#", "#", "#", "#", "#"),
            PieceShape.FromRows("O2", Four, "##", "##"),
            PieceShape.FromRows("O3", Big, "###", "###", "###"),
            PieceShape.FromRows("R2x3", Rect, "##", "##", "##"),
            PieceShape.FromRows("R3x2", Rect, "###", "###"),
            PieceShape.FromRows("L0", Four, "#.", "#.", "##"),
            PieceShape.FromRows("L90", Four, "###", "#.."),
            PieceShape.FromRows("L180", Four, "##", ".#", ".#"),
            PieceShape.FromRows("L270", Four, "..#", "###"),
            PieceShape.FromRows("J0", Four, ".#", ".#", "##"),
            PieceShape.FromRows("J90", Four, "#..", "###"),
            PieceShape.FromRows("J180", Four, "##", "#.", "#."),
            PieceShape.FromRows("J270", Four, "###", "..#"),
            PieceShape.FromRows("T0", Four, "###", ".#."),
            PieceShape.FromRows("T90", Four, "#.", "##", "#."),
            PieceShape.FromRows("T180", Four, ".#.", "###"),
            PieceShape.FromRows("T270", Four, ".#", "##", ".#"),
            PieceShape.FromRows("S_h", Four, ".##", "##."),
            PieceShape.FromRows("S_v", Four, "#.", "##", ".#"),
            PieceShape.FromRows("Z_h", Four, "##.", ".##"),
            PieceShape.FromRows("Z_v", Four, ".#", "##", "#."),
            PieceShape.FromRows("C2_0", Three, "#.", "##"),
            PieceShape.FromRows("C2_90", Three, "##", "#."),
            PieceShape.FromRows("C2_180", Three, "##", ".#"),
            PieceShape.FromRows("C2_270", Three, ".#", "##"),
            PieceShape.FromRows("C3_0", Five, "#..", "#..", "###"),
            PieceShape.FromRows("C3_90", Five, "###", "#..", "#.."),
            PieceShape.FromRows("C3_180", Five, "###", "..#", "..#"),
            PieceShape.FromRows("C3_270", Five, "..#", "..#", "###"),
        };

        private static readonly Dictionary<string, PieceShape> ByIdMap = BuildMap();

        public static PieceShape ById(string id)
        {
            if (id != null && ByIdMap.TryGetValue(id, out var shape)) return shape;
            throw new KeyNotFoundException($"Unknown shape id '{id}'.");
        }

        private static Dictionary<string, PieceShape> BuildMap()
        {
            var map = new Dictionary<string, PieceShape>();
            foreach (var shape in Standard) map.Add(shape.Id, shape);
            return map;
        }
    }
}
