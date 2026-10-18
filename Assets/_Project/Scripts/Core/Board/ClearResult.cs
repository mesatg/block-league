using System;
using System.Collections.Generic;

namespace BlockLeague.Core
{
    /// <summary>A cleared line with its sport make-up, captured before the cells were removed.</summary>
    public sealed class LineInfo
    {
        public Line Line { get; }
        public int DominantSport { get; }
        public int DominantCount { get; }
        public int Length { get; }

        public LineInfo(Line line, int dominantSport, int dominantCount, int length)
        {
            Line = line;
            DominantSport = dominantSport;
            DominantCount = dominantCount;
            Length = length;
        }
    }

    public sealed class ClearResult
    {
        public static readonly ClearResult None = new ClearResult(Array.Empty<LineInfo>(), 0);

        public IReadOnlyList<LineInfo> Lines { get; }
        public int UniqueCellsCleared { get; }

        public ClearResult(IReadOnlyList<LineInfo> lines, int uniqueCellsCleared)
        {
            Lines = lines;
            UniqueCellsCleared = uniqueCellsCleared;
        }
    }
}
