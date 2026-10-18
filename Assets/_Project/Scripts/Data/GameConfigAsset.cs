using BlockLeague.Core;
using UnityEngine;

namespace BlockLeague.Data
{
    /// <summary>Designer-tunable copy of every Core number. Defaults must match ScoringConfig and AssistConfig.</summary>
    [CreateAssetMenu(menuName = "Block League/Game Config", fileName = "GameConfig")]
    public sealed class GameConfigAsset : ScriptableObject
    {
        [Header("Scoring")]
        public int pointsPerPlacedCell = 1;
        public int pointsPerClearedCell = 10;
        public float comboStep = 0.5f;
        public int comboResetAfterMoves = 3;
        public int sportBonusThreshold = 6;
        public float sportBonusMultiplier = 1.5f;
        public float perfectMultiplier = 2f;
        public int cleanSheetBonus = 300;

        [Header("Assist")]
        public float[] assistCurveByGame = { 1.0f, 0.8f, 0.6f, 0.4f, 0.2f };
        public float assistBaseLevel = 0.1f;
        public int assistCandidates = 8;
        public int reviveCandidates = 12;
        [Range(0f, 1f)] public float mercyFillThreshold = 0.7f;
        [Range(0f, 1f)] public float mercyLevel = 0.5f;

        public ScoringConfig ToScoring() => new ScoringConfig
        {
            PointsPerPlacedCell = pointsPerPlacedCell,
            PointsPerClearedCell = pointsPerClearedCell,
            ComboStep = comboStep,
            ComboResetAfterMoves = comboResetAfterMoves,
            SportBonusThreshold = sportBonusThreshold,
            SportBonusMultiplier = sportBonusMultiplier,
            PerfectMultiplier = perfectMultiplier,
            CleanSheetBonus = cleanSheetBonus,
        };

        public AssistConfig ToAssist() => new AssistConfig
        {
            CurveByGame = (float[])assistCurveByGame.Clone(),
            BaseLevel = assistBaseLevel,
            Candidates = assistCandidates,
            ReviveCandidates = reviveCandidates,
            MercyFillThreshold = mercyFillThreshold,
            MercyLevel = mercyLevel,
        };
    }
}
