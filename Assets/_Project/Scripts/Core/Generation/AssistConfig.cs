namespace BlockLeague.Core
{
    /// <summary>How much the generator helps (spec §3.5). Mirrored by GameConfigAsset for tuning.</summary>
    public sealed class AssistConfig
    {
        /// <summary>Assist level by number of games played before this one; later games use <see cref="BaseLevel"/>.</summary>
        public float[] CurveByGame = { 1.0f, 0.8f, 0.6f, 0.4f, 0.2f };
        public float BaseLevel = 0.1f;
        public int Candidates = 8;

        /// <summary>Fitting trays compared when picking a revive tray: the most useful one is handed out.</summary>
        public int ReviveCandidates = 12;
        public float MercyFillThreshold = 0.7f;
        public float MercyLevel = 0.5f;

        public float LevelForGame(int gamesPlayedBefore)
        {
            if (gamesPlayedBefore >= 0 && gamesPlayedBefore < CurveByGame.Length) return CurveByGame[gamesPlayedBefore];
            return BaseLevel;
        }
    }
}
