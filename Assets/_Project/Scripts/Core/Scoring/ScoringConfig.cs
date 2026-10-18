namespace BlockLeague.Core
{
    /// <summary>Every scoring number in one place (spec §3.2). Mirrored by GameConfigAsset for tuning.</summary>
    public sealed class ScoringConfig
    {
        public int PointsPerPlacedCell = 1;
        public int PointsPerClearedCell = 10;
        public float ComboStep = 0.5f;
        public int ComboResetAfterMoves = 3;
        public int SportBonusThreshold = 6;
        public float SportBonusMultiplier = 1.5f;
        public float PerfectMultiplier = 2f;
        public int CleanSheetBonus = 300;
    }
}
