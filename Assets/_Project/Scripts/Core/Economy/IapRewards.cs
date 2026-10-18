namespace BlockLeague.Core
{
    public enum GrantResult
    {
        Granted,
        AlreadyProcessed,
        UnknownProduct,
    }

    /// <summary>
    /// What each real-money product gives (spec §4.2). Purchases grant coins and entitlements once per transaction;
    /// restores grant entitlements only. Owned parts of a bundle are skipped, the coins are always given.
    /// </summary>
    public sealed class IapRewards
    {
        public const string RemoveAdsId = "remove_ads";
        public const string StarterPackId = "starter_pack";
        public const string ChampionPackId = "champion_pack";
        private const int MaxRememberedTransactions = 200;

        private readonly PlayerState _state;
        private readonly Wallet _wallet;
        private readonly Inventory _inventory;

        public IapRewards(PlayerState state, Wallet wallet, Inventory inventory)
        {
            _state = state;
            _wallet = wallet;
            _inventory = inventory;
        }

        public GrantResult Apply(string productId, string transactionId)
        {
            if (!IsKnown(productId)) return GrantResult.UnknownProduct;
            if (!string.IsNullOrEmpty(transactionId) && _state.ProcessedTransactions.Contains(transactionId))
                return GrantResult.AlreadyProcessed;

            // Coins last: Wallet.Changed triggers a save, which must already contain the rest of the grant.
            GrantEntitlements(productId);
            Remember(transactionId);
            int coins = CoinsFor(productId);
            if (coins > 0) _wallet.Add(coins);
            return GrantResult.Granted;
        }

        public void Restore(string productId)
        {
            if (IsKnown(productId)) GrantEntitlements(productId);
        }

        public bool IsOwnedNonConsumable(string productId)
        {
            switch (productId)
            {
                case RemoveAdsId: return _state.RemoveAds;
                case StarterPackId: return _state.RemoveAds && _inventory.Owns("blocks_neon");
                case ChampionPackId: return _state.RemoveAds && _inventory.Owns("blocks_neon") && _inventory.Owns("blocks_gold");
                default: return false;
            }
        }

        private static bool IsKnown(string productId) =>
            CoinPacks.TryGetCoins(productId, out _) || productId == RemoveAdsId || productId == StarterPackId || productId == ChampionPackId;

        private static int CoinsFor(string productId)
        {
            if (CoinPacks.TryGetCoins(productId, out int coins)) return coins;
            switch (productId)
            {
                case StarterPackId: return 1000;
                case ChampionPackId: return 4000;
                default: return 0;
            }
        }

        private void GrantEntitlements(string productId)
        {
            switch (productId)
            {
                case RemoveAdsId:
                    _state.RemoveAds = true;
                    break;
                case StarterPackId:
                    _state.RemoveAds = true;
                    _inventory.Grant("blocks_neon");
                    _state.Offers.StarterPackBought = true;
                    break;
                case ChampionPackId:
                    _state.RemoveAds = true;
                    _inventory.Grant("blocks_neon");
                    _inventory.Grant("blocks_gold");
                    break;
            }
        }

        private void Remember(string transactionId)
        {
            if (string.IsNullOrEmpty(transactionId)) return;
            _state.ProcessedTransactions.Add(transactionId);
            int excess = _state.ProcessedTransactions.Count - MaxRememberedTransactions;
            if (excess > 0) _state.ProcessedTransactions.RemoveRange(0, excess);
        }
    }
}
