using System;
using System.Collections.Generic;
using BlockLeague.Core;

namespace BlockLeague.Services
{
    /// <summary>
    /// Stand-in store with the spec's USD prices (§4.2, <see cref="IapCatalog"/>). Purchases resolve immediately with <see cref="NextOutcome"/>;
    /// <see cref="DeliverLater"/> simulates a purchase arriving without (or after) a Purchase call.
    /// </summary>
    public sealed class FakeIapService : IIapService
    {
        public PurchaseOutcome NextOutcome = PurchaseOutcome.Success;
        public readonly List<string> Owned = new List<string>();
        public readonly List<string> Confirmed = new List<string>();

        /// <summary>Runs inside <see cref="ConfirmPurchase"/> before it is recorded, so tests can inspect state at confirm time.</summary>
        public Action<string> OnConfirm;

        /// <summary>Keeps the RestorePurchases callback until <see cref="ReleaseRestore"/> (a real store answers asynchronously).</summary>
        public bool DeferRestore;

        private Action<IReadOnlyList<string>> _pendingRestore;

        public event Action<string, string> PurchaseCompleted;

        public event Action<string, string> PurchaseRestored;

        public event Action<IReadOnlyList<string>> StoreOwnedFetched;

        /// <summary>Raises <see cref="StoreOwnedFetched"/>, like the store's launch fetch on a reinstall.</summary>
        public void RaiseStoreOwnedFetched(params string[] productIds) => StoreOwnedFetched?.Invoke(productIds);

        /// <summary>Raises <see cref="PurchaseRestored"/> with a fresh transaction id and returns that id.</summary>
        public string DeliverRestoredLater(string productId)
        {
            string tx = NewTransactionId();
            PurchaseRestored?.Invoke(productId, tx);
            return tx;
        }

        public void Initialize(Action<bool> ready) => ready?.Invoke(true);

        public string LocalizedPrice(string productId) => IapCatalog.FallbackPrice(productId) ?? "—";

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

        /// <summary>Raises <see cref="PurchaseCompleted"/> again for an unconfirmed transaction, like the store's next launch.</summary>
        public void Redeliver(string productId, string transactionId) => PurchaseCompleted?.Invoke(productId, transactionId);

        public void ConfirmPurchase(string transactionId)
        {
            OnConfirm?.Invoke(transactionId);
            Confirmed.Add(transactionId);
        }

        private static string NewTransactionId() => "fake-" + Guid.NewGuid().ToString("N");
    }
}
