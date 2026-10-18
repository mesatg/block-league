using System;
using System.Collections.Generic;

namespace BlockLeague.Core
{
    public enum PurchaseOutcome
    {
        Success,
        Cancelled,
        Failed,
    }

    /// <summary>Store facade (Unity IAP in Plan 4). The transaction id is null unless the purchase succeeded.</summary>
    public interface IIapService
    {
        string LocalizedPrice(string productId);
        void Purchase(string productId, Action<PurchaseOutcome, string> done);
        void RestorePurchases(Action<IReadOnlyList<string>> done);
    }
}
