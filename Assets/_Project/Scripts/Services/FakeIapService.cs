using System;
using System.Collections.Generic;
using BlockLeague.Core;

namespace BlockLeague.Services
{
    /// <summary>Stand-in store with the spec's USD prices (§4.2); purchases resolve immediately.</summary>
    public sealed class FakeIapService : IIapService
    {
        private static readonly Dictionary<string, string> Prices = new Dictionary<string, string>
        {
            { "coins_500", "$0.99" },
            { "coins_1500", "$2.99" },
            { "coins_5000", "$7.99" },
            { "coins_12000", "$14.99" },
            { IapRewards.RemoveAdsId, "$3.99" },
            { IapRewards.StarterPackId, "$4.99" },
            { IapRewards.ChampionPackId, "$14.99" },
        };

        public PurchaseOutcome NextOutcome = PurchaseOutcome.Success;
        public readonly List<string> Owned = new List<string>();

        public string LocalizedPrice(string productId) => Prices.TryGetValue(productId, out var price) ? price : "—";

        public void Purchase(string productId, Action<PurchaseOutcome, string> done)
        {
            string tx = NextOutcome == PurchaseOutcome.Success ? "fake-" + Guid.NewGuid().ToString("N") : null;
            done?.Invoke(NextOutcome, tx);
        }

        public void RestorePurchases(Action<IReadOnlyList<string>> done) => done?.Invoke(Owned.ToArray());
    }
}
