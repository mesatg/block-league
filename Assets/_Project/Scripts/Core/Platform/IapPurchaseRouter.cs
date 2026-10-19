using System;
using System.Collections.Generic;

namespace BlockLeague.Core
{
    /// <summary>
    /// Decides where a store event goes, so a purchase is granted through exactly one path. While the player has a
    /// Purchase call open, the matching pending order answers that call; every other pending order (interrupted,
    /// restored, approved later) is raised through <see cref="Delivered"/>. An order is handed out once until it is
    /// confirmed. The call is answered exactly once: success, cancel, failure, or deferred (Pending, with the later
    /// approval arriving as a normal delivery). Main thread only; the store adapter queues SDK events onto it.
    /// </summary>
    public sealed class IapPurchaseRouter
    {
        private string _requestProduct;
        private Action<PurchaseOutcome, string> _requestDone;
        private readonly HashSet<string> _outstanding = new HashSet<string>();
        private readonly HashSet<string> _storeOwned = new HashSet<string>();
        private bool _storeOwnedKnown;

        /// <summary>(productId, transactionId) of a purchase to grant outside a Purchase call.</summary>
        public event Action<string, string> Delivered;

        /// <summary>
        /// (productId, transactionId) of a non-consumable the store re-delivered as a restore (an old transaction, not a
        /// new payment). The app grants its entitlements only, never coins, and confirms it.
        /// </summary>
        public event Action<string, string> Restored;

        public bool Busy => _requestDone != null;

        /// <summary>The product of the open Purchase call, or null. Lets the adapter route a failure that names no product.</summary>
        public string ActiveProduct => _requestProduct;

        /// <summary>True once a purchase fetch has answered this session (<see cref="SetStoreOwned"/>).</summary>
        public bool StoreOwnedKnown => _storeOwnedKnown;

        /// <summary>
        /// Opens a Purchase call. False when one is already open, or for a non-consumable before any purchase fetch
        /// has answered (an owned pack bought again could not be told from a new purchase yet); the caller answers
        /// Failed.
        /// </summary>
        public bool Begin(string productId, Action<PurchaseOutcome, string> done)
        {
            if (_requestDone != null) return false;
            if (!_storeOwnedKnown && IapCatalog.IsNonConsumable(productId)) return false;
            _requestProduct = productId;
            _requestDone = done ?? ((_, _) => { });
            return true;
        }

        /// <summary>
        /// The non-consumables the store's latest purchase fetch lists as already owned (finished orders). A later
        /// order for one of them is a restore, whatever its ids say: StoreKit 2 answers a re-purchase of an owned
        /// non-consumable after a reinstall with a transaction that looks new, and granting its coins again would be
        /// free money. Replaces the previous list; null clears it.
        /// </summary>
        public void SetStoreOwned(IEnumerable<string> productIds)
        {
            _storeOwned.Clear();
            foreach (var id in IapCatalog.OwnedNonConsumables(productIds)) _storeOwned.Add(id);
            _storeOwnedKnown = true;
        }

        /// <param name="restored">The store marked the order as a restore (e.g. Apple's original transaction id differs).</param>
        public void OnPending(string productId, string transactionId, bool restored = false)
        {
            if (!_outstanding.Add(transactionId)) return;
            if ((restored || _storeOwned.Contains(productId)) && IapCatalog.IsNonConsumable(productId))
            {
                // Nothing was bought: a Purchase call for this product ends without a charge, the entitlement still arrives.
                if (_requestDone != null && _requestProduct == productId) Answer(PurchaseOutcome.Cancelled, null);
                Restored?.Invoke(productId, transactionId);
                return;
            }
            if (_requestDone != null && _requestProduct == productId)
            {
                Answer(PurchaseOutcome.Success, transactionId);
                return;
            }
            Delivered?.Invoke(productId, transactionId);
        }

        public void OnFailed(string productId, bool cancelled)
        {
            if (_requestDone != null && _requestProduct == productId)
                Answer(cancelled ? PurchaseOutcome.Cancelled : PurchaseOutcome.Failed, null);
        }

        /// <summary>The store connection dropped: the open call can no longer finish, so it fails and the router is free.
        /// An order that completes later still arrives through <see cref="Delivered"/>.</summary>
        public void OnDisconnected()
        {
            if (_requestDone != null) Answer(PurchaseOutcome.Failed, null);
        }

        public void OnDeferred(string productId)
        {
            if (_requestDone != null && _requestProduct == productId) Answer(PurchaseOutcome.Pending, null);
        }

        /// <summary>The store finished the transaction; a later re-delivery of the same id is handed out again.</summary>
        public void OnConfirmed(string transactionId) => _outstanding.Remove(transactionId);

        private void Answer(PurchaseOutcome outcome, string transactionId)
        {
            var done = _requestDone;
            _requestDone = null;
            _requestProduct = null;
            done(outcome, transactionId);
        }
    }
}
