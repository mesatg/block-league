using System;
using System.Collections.Generic;
using BlockLeague.Core;

namespace BlockLeague.Services
{
    /// <summary>
    /// Stand-in store with the spec's USD prices (§4.2). Purchases resolve immediately with <see cref="NextOutcome"/>;
    /// <see cref="DeliverLater"/> simulates a purchase arriving without (or after) a Purchase call.
    /// </summary>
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
        public readonly List<string> Confirmed = new List<string>();

        /// <summary>Runs inside <see cref="ConfirmPurchase"/> before it is recorded, so tests can inspect state at confirm time.</summary>
        public Action<string> OnConfirm;

        /// <summary>Keeps the RestorePurchases callback until <see cref="ReleaseRestore"/> (a real store answers asynchronously).</summary>
        public bool DeferRestore;

        private Action<IReadOnlyList<string>> _pendingRestore;

        public event Action<string, string> PurchaseCompleted;

        public void Initialize(Action<bool> ready) => ready?.Invoke(true);

        public string LocalizedPrice(string productId) => Prices.TryGetValue(productId, out var price) ? price : "—";

        public void Purchase(string productId, Action<PurchaseOutcome, string> done)
        {
            string tx = NextOutcome == PurchaseOutcome.Success ? NewTransactionId() : null;
            done?.Invoke(NextOutcome, tx);
        }

        public void RestorePurchases(Action<IReadOnlyList<string>> done)
        {
            if (DeferRestore)
            {
                _pendingRestore = done;
                return;
            }
            done?.Invoke(Owned.ToArray());
        }

        public void ReleaseRestore()
        {
            var done = _pendingRestore;
            _pendingRestore = null;
            done?.Invoke(Owned.ToArray());
        }

        /// <summary>Raises <see cref="PurchaseCompleted"/> with a fresh transaction id and returns that id.</summary>
        public string DeliverLater(string productId)
        {
            string tx = NewTransactionId();
            PurchaseCompleted?.Invoke(productId, tx);
            return tx;
        }

        public void ConfirmPurchase(string transactionId)
        {
            OnConfirm?.Invoke(transactionId);
            Confirmed.Add(transactionId);
        }

        private static string NewTransactionId() => "fake-" + Guid.NewGuid().ToString("N");
    }
}
