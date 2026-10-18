using System;
using System.Collections.Generic;

namespace BlockLeague.Core
{
    public static class ScoreCalculator
    {
        /// <summary>
        /// Clear points = floor(perCell × uniqueCells × lineCount × combo × mean(lineBonus)), where a line's bonus is
        /// the perfect multiplier when one sport fills it, the sport multiplier at or above the threshold, else 1.
        /// </summary>
        public static MoveScore Score(int placedCells, ClearResult clear, float comboMultiplier, bool boardEmptyAfter, ScoringConfig c)
        {
            int placement = placedCells * c.PointsPerPlacedCell;
            int lineCount = clear.Lines.Count;
            if (lineCount == 0) return new MoveScore(placement, 0, 0, Array.Empty<SportBonus>());

            var bonuses = new List<SportBonus>();
            double bonusSum = 0;
            foreach (var line in clear.Lines)
            {
                bool perfect = line.DominantCount == line.Length;
                if (perfect)
                {
                    bonusSum += c.PerfectMultiplier;
                    bonuses.Add(new SportBonus(line.Line, line.DominantSport, true));
                }
                else if (line.DominantCount >= c.SportBonusThreshold)
                {
                    bonusSum += c.SportBonusMultiplier;
                    bonuses.Add(new SportBonus(line.Line, line.DominantSport, false));
                }
                else
                {
                    bonusSum += 1;
                }
            }

            double raw = (double)c.PointsPerClearedCell * clear.UniqueCellsCleared * lineCount * comboMultiplier * (bonusSum / lineCount);
            int clearPoints = (int)Math.Floor(raw + 1e-6);
            int cleanSheet = boardEmptyAfter ? c.CleanSheetBonus : 0;
            return new MoveScore(placement, clearPoints, cleanSheet, bonuses);
        }
    }
}
