using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using BlockLeague.Core;
using BlockLeague.Services;
using BlockLeague.UI;
using UnityEngine;
using UnityEngine.Purchasing;

namespace BlockLeague.Platform.Iap
{
    /// <summary>
    /// <see cref="IIapService"/> on Unity IAP 5 (<see cref="StoreController"/>). Every store event is queued from
    /// whatever thread the SDK uses and handled on the main thread by <see cref="MainThreadPump"/>, so each game
    /// callback runs on the main thread. A paid order arrives as a pending order; <see cref="IapPurchaseRouter"/> hands
    /// it to the open Purchase call or to <see cref="PurchaseCompleted"/> (never both). The order is confirmed with the
    /// store only when the app calls <see cref="ConfirmPurchase"/> after saving the grant, so an unconfirmed order is
    /// delivered again on the next launch (FetchPurchases runs on every launch). Purchases have no timeout.
    /// </summary>
    public sealed class UnityIapService : IIapService, IMainThreadTickable
    {
        private const float ConnectTimeoutSeconds = 30f;
        private const float RestoreTimeoutSeconds = 30f;

        private readonly ConcurrentQueue<Action> _events = new ConcurrentQueue<Action>();
        private readonly IapPurchaseRouter _router = new IapPurchaseRouter();
        private readonly Dictionary<string, PendingOrder> _pendingOrders = new Dictionary<string, PendingOrder>();
        private readonly List<MainThreadOnce<IReadOnlyList<string>>> _restores = new List<MainThreadOnce<IReadOnlyList<string>>>();

        private StoreController _controller;
        private MainThreadOnce<bool> _ready;
        private bool _initializeCalled;
        private bool _productsLoaded;
        private bool _purchasesFetchedThisCycle;
        private readonly IapRetryPolicy _retry = new IapRetryPolicy();
        private float? _retryDelayRequested;
        private float? _retryDueAt;

        public UnityIapService()
        {
            _router.Delivered += (productId, transactionId) => PurchaseCompleted?.Invoke(productId, transactionId);
            _router.Restored += (productId, transactionId) => PurchaseRestored?.Invoke(productId, transactionId);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterWithFactory()
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            ServiceFactory.RegisterIap(_ => new UnityIapService());
#endif
        }

        public event Action<string, string> PurchaseCompleted;
        public event Action<string, string> PurchaseRestored;
        public event Action<IReadOnlyList<string>> StoreOwnedFetched;

        public bool Done => false; // lives for the whole session on the pump

        public void Initialize(Action<bool> ready)
        {
            if (_initializeCalled)
            {
                ready?.Invoke(_productsLoaded);
                return;
            }
            _initializeCalled = true;

            _ready = new MainThreadOnce<bool>(ready, ConnectTimeoutSeconds, false);
            MainThreadPump.Register(_ready);
            MainThreadPump.Register(this);

            try
            {
                _controller = UnityIAPServices.StoreController();
                Subscribe(_controller);
                ConnectCycle();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Unity IAP init failed: {e.GetType().Name}: {e.Message}");
                _ready.Post(false);
            }
        }

        private void Subscribe(StoreController c)
        {
            c.OnPurchasePending += order => Enqueue(() => HandlePending(order));
            c.OnPurchaseConfirmed += order => Enqueue(() => HandleConfirmed(order));
            c.OnPurchaseFailed += failed => Enqueue(() => HandleFailed(failed));
            c.OnPurchaseDeferred += deferred => Enqueue(() => _router.OnDeferred(ProductIdOf(deferred) ?? _router.ActiveProduct));
            c.OnPurchasesFetched += orders => Enqueue(() => HandlePurchasesFetched(orders));
            c.OnPurchasesFetchFailed += failure => Enqueue(() =>
            {
                Debug.LogWarning($"Unity IAP: fetching purchases failed: {failure?.Message}");
                CompleteRestores(Array.Empty<string>());
            });
            c.OnProductsFetched += products => Enqueue(() => HandleProductsFetched(products));
            c.OnProductsFetchFailed += failure => Enqueue(() =>
            {
                Debug.LogWarning($"Unity IAP: fetching products failed: {failure?.FailureReason}");
                _ready.Post(false);
                // Orders are routed by product id, so interrupted purchases can still replay without product metadata.
                FetchPurchasesOnce();
                ScheduleRetry(_retry.ProductsFetched(false));
            });
            c.OnStoreDisconnected += failure => Enqueue(() =>
            {
                Debug.LogWarning($"Unity IAP: store disconnected: {failure?.message}");
                _ready.Post(false);
                _router.OnDisconnected(); // the open call can no longer finish; a late order still arrives as a delivery
                ScheduleRetry(_retry.Disconnected());
            });
        }

        /// <summary>
        /// Connects (if needed), then fetches products. A failed Connect does not throw (the SDK raises
        /// OnStoreDisconnected and completes the task), so the real connection state decides whether it worked.
        /// </summary>
        private async void ConnectCycle()
        {
            _retry.BeginCycle();
            try
            {
                if (_controller.GetConnectionState() != ConnectionState.Connected) await _controller.Connect();
                Enqueue(() => OnConnectReturned(_controller.GetConnectionState() == ConnectionState.Connected));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Unity IAP: connect failed: {e.GetType().Name}: {e.Message}");
                _ready.Post(false);
                Enqueue(() => OnConnectReturned(false));
            }
        }

        private void OnConnectReturned(bool connected)
        {
            var retry = _retry.ConnectFinished(connected);
            if (!connected)
            {
                ScheduleRetry(retry);
                return;
            }
            _purchasesFetchedThisCycle = false;
            try
            {
                _controller.FetchProducts(ProductDefinitions());
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Unity IAP: product fetch failed to start: {e.GetType().Name}: {e.Message}");
                FetchPurchasesOnce();
                ScheduleRetry(_retry.ProductsFetched(false));
            }
        }

        /// <summary>Replays pending and interrupted orders through OnPurchasePending; once per connect cycle.</summary>
        private void FetchPurchasesOnce()
        {
            if (_purchasesFetchedThisCycle) return;
            _purchasesFetchedThisCycle = true;
            try { _controller.FetchPurchases(); }
            catch (Exception e) { Debug.LogWarning($"Unity IAP: purchase fetch failed to start: {e.GetType().Name}: {e.Message}"); }
        }

        /// <summary>Main thread. Asks for another connect cycle after the policy's delay (2, 4 ... 60 s); null means none.</summary>
        private void ScheduleRetry(float? delay)
        {
            if (delay.HasValue) _retryDelayRequested = delay;
        }

        private static List<ProductDefinition> ProductDefinitions()
        {
            var list = new List<ProductDefinition>();
            foreach (var p in IapCatalog.Products)
                list.Add(new ProductDefinition(p.Id, p.Kind == ProductKind.Consumable ? ProductType.Consumable : ProductType.NonConsumable));
            return list;
        }

        public string LocalizedPrice(string productId)
        {
            try
            {
                string price = _controller?.GetProductById(productId)?.metadata?.localizedPriceString;
                if (!string.IsNullOrEmpty(price)) return price;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Unity IAP: price lookup failed: {e.Message}");
            }
            return IapCatalog.FallbackPrice(productId) ?? "—";
        }

        public void Purchase(string productId, Action<PurchaseOutcome, string> done)
        {
            Product product = null;
            try { product = _controller?.GetProductById(productId); }
            catch (Exception e) { Debug.LogWarning($"Unity IAP: product lookup failed: {e.Message}"); }

            if (product != null && !_router.StoreOwnedKnown && IapCatalog.IsNonConsumable(productId))
            {
                // What the store says is owned is not known yet (fetch pending or failed): ask again, refuse for now.
                Debug.LogWarning("Unity IAP: purchases not fetched yet; non-consumable purchase refused, fetching again.");
                try { _controller.FetchPurchases(); }
                catch (Exception e) { Debug.LogWarning($"Unity IAP: purchase fetch failed to start: {e.Message}"); }
                done?.Invoke(PurchaseOutcome.Failed, null);
                return;
            }
            if (product == null || !product.availableToPurchase || !_router.Begin(productId, done))
            {
                done?.Invoke(PurchaseOutcome.Failed, null);
                return;
            }
            try
            {
                _controller.PurchaseProduct(product);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Unity IAP: purchase start failed: {e.GetType().Name}: {e.Message}");
                _router.OnFailed(productId, false);
            }
        }

        public void RestorePurchases(Action<IReadOnlyList<string>> done)
        {
            if (_controller == null)
            {
                done?.Invoke(Array.Empty<string>());
                return;
            }
            var waiter = new MainThreadOnce<IReadOnlyList<string>>(done, RestoreTimeoutSeconds, Array.Empty<string>());
            _restores.Add(waiter);
            MainThreadPump.Register(waiter);
            try
            {
                if (Application.platform == RuntimePlatform.IPhonePlayer)
                {
                    // The result arrives through OnPurchasesFetched; the callback only reports a failed request.
                    _controller.RestoreTransactions((success, error) =>
                    {
                        if (success) return;
                        Debug.LogWarning($"Unity IAP: restore failed: {error}");
                        Enqueue(() => CompleteRestores(Array.Empty<string>()));
                    });
                }
                else
                {
                    _controller.FetchPurchases();
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Unity IAP: restore failed: {e.GetType().Name}: {e.Message}");
                CompleteRestores(Array.Empty<string>());
            }
        }

        public void ConfirmPurchase(string transactionId)
        {
            if (transactionId == null) return;
            // Release the id right away: if the store re-delivers it before confirming, the grant is deduplicated in
            // Core and the app confirms again, which is the retry.
            _router.OnConfirmed(transactionId);
            if (!_pendingOrders.TryGetValue(transactionId, out var order)) return;
            try { _controller.ConfirmPurchase(order); }
            catch (Exception e) { Debug.LogWarning($"Unity IAP: confirm failed: {e.GetType().Name}: {e.Message}"); }
        }

        /// <summary>Main thread, every frame: runs the queued store events.</summary>
        public void Tick(float unscaledNow)
        {
            while (_events.TryDequeue(out var action))
            {
                try { action(); }
                catch (Exception e) { Debug.LogException(e); }
            }

            if (_retryDelayRequested.HasValue)
            {
                _retryDueAt = unscaledNow + _retryDelayRequested.Value;
                _retryDelayRequested = null;
            }
            if (_retryDueAt.HasValue && unscaledNow >= _retryDueAt.Value)
            {
                _retryDueAt = null;
                ConnectCycle();
            }
        }

        private void Enqueue(Action action) => _events.Enqueue(action);

        private void HandleProductsFetched(IReadOnlyList<Product> products)
        {
            _productsLoaded = products != null && products.Count > 0;
            _ready.Post(_productsLoaded);
            ScheduleRetry(_retry.ProductsFetched(_productsLoaded));
            FetchPurchasesOnce();
        }

        private void HandlePending(PendingOrder order)
        {
            string productId = ProductIdOf(order);
            if (productId == null)
            {
                Debug.LogWarning("Unity IAP: pending order for an unknown product left unconfirmed.");
                return;
            }
            string key = TransactionKey(order, productId);
            _pendingOrders[key] = order;
            _router.OnPending(productId, key, IsRestore(order, key));
        }

        private void HandleConfirmed(Order order)
        {
            if (order is FailedOrder failed)
            {
                Debug.LogWarning($"Unity IAP: confirming an order failed ({failed.FailureReason}); it will be delivered again.");
                return;
            }
            string productId = ProductIdOf(order);
            string key = TransactionKey(order, productId);
            _pendingOrders.Remove(key);
            _router.OnConfirmed(key);
        }

        private void HandleFailed(FailedOrder failed)
        {
            string productId = ProductIdOf(failed) ?? _router.ActiveProduct;
            _router.OnFailed(productId, failed.FailureReason == PurchaseFailureReason.UserCancelled);
        }

        private void HandlePurchasesFetched(Orders orders)
        {
            var owned = new List<string>();
            var finished = new List<string>();
            if (orders != null)
            {
                foreach (var o in orders.ConfirmedOrders) finished.Add(ProductIdOf(o));
                owned.AddRange(finished);
                foreach (var o in orders.PendingOrders) owned.Add(ProductIdOf(o));
            }
            // Finished non-consumables are owned already: a later order for one is a restore (StoreKit 2 re-purchase
            // after a reinstall looks like a new transaction), and the app shows them owned right away.
            var storeOwned = IapCatalog.OwnedNonConsumables(finished);
            _router.SetStoreOwned(storeOwned);
            CompleteRestores(IapCatalog.OwnedNonConsumables(owned));
            if (storeOwned.Count > 0) StoreOwnedFetched?.Invoke(storeOwned);
        }

        private void CompleteRestores(IReadOnlyList<string> owned)
        {
            var waiters = _restores.ToArray();
            _restores.Clear();
            foreach (var w in waiters) w.Post(owned);
        }

        /// <summary>The catalog product an order is for (the first catalog item of its cart), or null.</summary>
        private static string ProductIdOf(Order order)
        {
            var items = order?.CartOrdered?.Items();
            if (items == null) return null;
            foreach (var item in items)
            {
                string id = item?.Product?.definition?.id;
                if (id != null && IapCatalog.FallbackPrice(id) != null) return id;
            }
            return null;
        }

        /// <summary>
        /// Apple marks a restored transaction by an original transaction id that differs from its own id (the package's
        /// own rule for non-subscription restores). A first purchase has the two equal.
        /// </summary>
        private static bool IsRestore(Order order, string transactionId)
        {
            string original = order?.Info?.Apple?.OriginalTransactionID;
            return !string.IsNullOrEmpty(original) && original != transactionId;
        }

        /// <summary>The store transaction id; an order without one gets a stable stand-in so it can still be granted and confirmed.</summary>
        private static string TransactionKey(Order order, string productId)
        {
            string tx = order?.Info?.TransactionID;
            if (!string.IsNullOrEmpty(tx)) return tx;
            return $"noid-{productId}-{order?.Info?.Receipt?.GetHashCode() ?? 0}";
        }
    }
}
