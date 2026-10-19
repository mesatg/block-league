using System;
using System.Collections.Generic;

namespace BlockLeague.Core
{
    public enum PurchaseOutcome
    {
        Success,
        Cancelled,
        Failed,
        /// <summary>The store is waiting on something outside the app (parental approval, slow payment). Nothing is granted yet.</summary>
        Pending,
    }

    /// <summary>
    /// Store facade (Unity IAP in Plan 4). The transaction id is null unless the purchase succeeded.
    /// Contract: <see cref="Purchase"/> answers Success/Cancelled/Failed/Pending. A Pending purchase, and any purchase the
    /// store delivers without a Purchase call (interrupted, restored, approved later), arrives through
    /// <see cref="PurchaseCompleted"/>. The app calls <see cref="ConfirmPurchase"/> only after the grant is saved, so the
    /// store re-delivers an unconfirmed purchase on the next launch.
    /// </summary>
    public interface IIapService
    {
        /// <param name="ready">Invoked once with whether the store connected and the catalog loaded.</param>
        void Initialize(Action<bool> ready);

        string LocalizedPrice(string productId);
        void Purchase(string productId, Action<PurchaseOutcome, string> done);
        void RestorePurchases(Action<IReadOnlyList<string>> done);

        /// <summary>A purchase to grant: (productId, transactionId). Raised for deliveries outside a Purchase call.</summary>
        event Action<string, string> PurchaseCompleted;

        /// <summary>
        /// A non-consumable the store re-delivered as a restore (old transaction): (productId, transactionId). The app
        /// grants its entitlements only, never coins, then calls <see cref="ConfirmPurchase"/>.
        /// </summary>
        event Action<string, string> PurchaseRestored;

        /// <summary>
        /// The non-consumables the store reports as already owned (finished purchases), raised after each purchase
        /// fetch (every launch). The app grants their entitlements only, never coins, so a reinstall shows them owned.
        /// </summary>
        event Action<IReadOnlyList<string>> StoreOwnedFetched;

        /// <summary>Tells the store the grant for this transaction is saved, so it can finish the transaction.</summary>
        void ConfirmPurchase(string transactionId);
    }
}
