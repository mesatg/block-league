using System.Collections.Generic;

namespace BlockLeague.Core
{
    public enum ProductKind
    {
        Consumable,
        NonConsumable,
    }

    /// <summary>
    /// The real-money products (spec §4.2), identical on both stores. Engine-free so the ids can be checked against
    /// <see cref="IapRewards"/> in plain tests; the store adapter turns this list into its own product definitions.
    /// </summary>
    public static class IapCatalog
    {
        public static readonly IReadOnlyList<(string Id, ProductKind Kind)> Products = new List<(string, ProductKind)>
        {
            ("coins_500", ProductKind.Consumable),
            ("coins_1500", ProductKind.Consumable),
            ("coins_5000", ProductKind.Consumable),
            ("coins_12000", ProductKind.Consumable),
            (IapRewards.RemoveAdsId, ProductKind.NonConsumable),
            (IapRewards.StarterPackId, ProductKind.NonConsumable),
            (IapRewards.ChampionPackId, ProductKind.NonConsumable),
        };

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

        /// <summary>The spec's USD price, shown until the store reports the real localized one. Null for an unknown id.</summary>
        public static string FallbackPrice(string productId) =>
            productId != null && Prices.TryGetValue(productId, out var price) ? price : null;

        public static bool IsNonConsumable(string productId)
        {
            foreach (var p in Products)
                if (p.Id == productId) return p.Kind == ProductKind.NonConsumable;
            return false;
        }

        /// <summary>What a restore reports: the distinct non-consumable catalog ids among the owned ones, in input order.</summary>
        public static IReadOnlyList<string> OwnedNonConsumables(IEnumerable<string> ownedIds)
        {
            var result = new List<string>();
            if (ownedIds == null) return result;
            foreach (var id in ownedIds)
                if (IsNonConsumable(id) && !result.Contains(id)) result.Add(id);
            return result;
        }
    }
}
