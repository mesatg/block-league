namespace BlockLeague.Core
{
    /// <summary>Ad frequency rules (spec §4.4).</summary>
    public sealed class AdConfig
    {
        public int FreeGames = 3;
        public int InterstitialEveryGames = 2;
        public int MinSecondsBetween = 90;
        public int RewardedCoinsPerDay = 5;
        public int RewardedCoinsAmount = 25;
    }
}
