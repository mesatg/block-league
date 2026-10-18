using System.Collections.Generic;

namespace BlockLeague.Core
{
    /// <summary>A cleared line that triggered its sport's celebration.</summary>
    public readonly struct SportBonus
    {
        public readonly Line Line;
        public readonly int Sport;
        public readonly bool Perfect;

        public SportBonus(Line line, int sport, bool perfect)
        {
            Line = line;
            Sport = sport;
            Perfect = perfect;
        }
    }

    public sealed class MoveScore
    {
        public int PlacementPoints { get; }
        public int ClearPoints { get; }
        public int CleanSheetPoints { get; }
        public int Total => PlacementPoints + ClearPoints + CleanSheetPoints;
        public IReadOnlyList<SportBonus> Bonuses { get; }

        public MoveScore(int placementPoints, int clearPoints, int cleanSheetPoints, IReadOnlyList<SportBonus> bonuses)
        {
            PlacementPoints = placementPoints;
            ClearPoints = clearPoints;
            CleanSheetPoints = cleanSheetPoints;
            Bonuses = bonuses;
        }
    }
}
