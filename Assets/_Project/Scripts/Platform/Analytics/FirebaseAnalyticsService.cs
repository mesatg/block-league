using System;
using System.Collections.Generic;
using BlockLeague.Core;
using BlockLeague.UI;
using Firebase.Analytics;
using UnityEngine;

namespace BlockLeague.Platform.Analytics
{
    /// <summary>
    /// <see cref="IAnalyticsService"/> on Firebase Analytics. Events logged before Firebase is ready and consent is
    /// known wait in a queue (max 50, oldest dropped). If Firebase cannot start (no config files, no Play services,
    /// any exception) the service becomes a silent no-op after exactly one warning. Denied analytics consent disables
    /// collection and discards the queue; the ad signals (ad storage, ad user data, ad personalization) follow the
    /// separate ad-personalization consent. All calls run on the main thread.
    /// </summary>
    public sealed class FirebaseAnalyticsService : IAnalyticsService
    {
        private const int MaxQueued = 50;

        private enum State { Pending, Ready, Disabled }

        private readonly Queue<(string name, (string key, object value)[] parameters)> _queue =
            new Queue<(string, (string, object)[])>();
        private State _state = State.Pending;
        private ConsentAnswer? _consent;
        private bool _consentApplied;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterWithFactory()
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            ServiceFactory.RegisterAnalytics(_ => new FirebaseAnalyticsService(new FirebaseDependencyChecker()));
#endif
        }

        public FirebaseAnalyticsService(IAnalyticsDependencyChecker checker)
        {
            try { checker.Check(OnChecked); }
            catch (Exception e) { Disable($"{e.GetType().Name}: {e.Message}"); }
        }

        public int QueuedCount => _queue.Count;
        public bool IsDisabled => _state == State.Disabled;

        public void SetConsent(ConsentAnswer consent)
        {
            if (_state == State.Disabled) return;
            _consent = consent;
            _consentApplied = false;
            if (_state == State.Ready) Apply();
        }

        public void Log(string name, params (string key, object value)[] parameters)
        {
            if (_state == State.Disabled || string.IsNullOrEmpty(name)) return;
            if (_state == State.Ready && _consent.HasValue)
            {
                if (_consent.Value.Analytics) Send(name, parameters);
                return;
            }
            if (_queue.Count >= MaxQueued) _queue.Dequeue();
            _queue.Enqueue((name, parameters));
        }

        private void OnChecked(bool ok)
        {
            if (_state != State.Pending) return;
            if (!ok) { Disable("Firebase is unavailable (missing config or dependencies)"); return; }
            _state = State.Ready;
            if (_consent.HasValue) Apply();
        }

        // Applies the stored consent to Firebase, then flushes (granted) or discards (denied) the queue.
        private void Apply()
        {
            try
            {
                bool granted = _consent.Value.Analytics;
                if (!_consentApplied)
                {
                    FirebaseAnalytics.SetAnalyticsCollectionEnabled(granted);
                    var analytics = granted ? ConsentStatus.Granted : ConsentStatus.Denied;
                    var ads = _consent.Value.AdsPersonalized ? ConsentStatus.Granted : ConsentStatus.Denied;
                    FirebaseAnalytics.SetConsent(new Dictionary<ConsentType, ConsentStatus>
                    {
                        { ConsentType.AnalyticsStorage, analytics },
                        { ConsentType.AdStorage, ads },
                        { ConsentType.AdUserData, ads },
                        { ConsentType.AdPersonalization, ads },
                    });
                    _consentApplied = true;
                }
                if (granted)
                {
                    while (_queue.Count > 0)
                    {
                        var e = _queue.Dequeue();
                        Send(e.name, e.parameters);
                    }
                }
                else _queue.Clear();
            }
            catch (Exception e) { Disable($"{e.GetType().Name}: {e.Message}"); }
        }

        private void Send(string name, (string key, object value)[] parameters)
        {
            try
            {
                var mapped = AnalyticsParamMapper.Map(parameters);
                var list = new Parameter[mapped.Length];
                for (int i = 0; i < mapped.Length; i++)
                {
                    switch (mapped[i].value)
                    {
                        case long l: list[i] = new Parameter(mapped[i].key, l); break;
                        case double d: list[i] = new Parameter(mapped[i].key, d); break;
                        default: list[i] = new Parameter(mapped[i].key, (string)mapped[i].value); break;
                    }
                }
                FirebaseAnalytics.LogEvent(name, list);
            }
            catch (Exception e) { Disable($"{e.GetType().Name}: {e.Message}"); }
        }

        private void Disable(string reason)
        {
            if (_state == State.Disabled) return;
            _state = State.Disabled;
            _queue.Clear();
            Debug.LogWarning($"Firebase Analytics disabled: {reason}.");
        }
    }
}
