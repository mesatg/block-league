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

        /// <summary>(productId, transactionId) of a purchase to grant outside a Purchase call.</summary>
        public event Action<string, string> Delivered;

        public bool Busy => _requestDone != null;

        /// <summary>The product of the open Purchase call, or null. Lets the adapter route a failure that names no product.</summary>
        public string ActiveProduct => _requestProduct;

        /// <summary>Opens a Purchase call. False when one is already open (the caller answers Failed).</summary>
        public bool Begin(string productId, Action<PurchaseOutcome, string> done)
        {
            if (_requestDone != null) return false;
            _requestProduct = productId;
            _requestDone = done ?? ((_, _) => { });
            return true;
        }

        public void OnPending(string productId, string transactionId)
        {
            if (!_outstanding.Add(transactionId)) return;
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
