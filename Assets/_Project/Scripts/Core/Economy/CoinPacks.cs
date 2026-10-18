using System.Collections.Generic;

namespace BlockLeague.Core
{
    /// <summary>Real-money coin packs, smallest first (spec §4.2).</summary>
    public static class CoinPacks
    {
        public static IReadOnlyList<(string Id, int Coins)> All { get; } = new[]
        {
            ("coins_500", 500),
            ("coins_1500", 1500),
            ("coins_5000", 5000),
            ("coins_12000", 12000),
        };

        /// <summary>The smallest pack that covers the shortfall, or the largest pack when none does.</summary>
        public static string SmallestCovering(int shortfall)
        {
            foreach (var pack in All)
                if (pack.Coins >= shortfall) return pack.Id;
            return All[All.Count - 1].Id;
        }

        public static bool TryGetCoins(string productId, out int coins)
        {
            foreach (var pack in All)
            {
                if (pack.Id != productId) continue;
                coins = pack.Coins;
                return true;
            }
            coins = 0;
            return false;
        }
    }
}
