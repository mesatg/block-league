using System;
using BlockLeague.Core;
using BlockLeague.Data;
using BlockLeague.Services;
using UnityEngine;

namespace BlockLeague.UI
{
    /// <summary>
    /// Chooses the platform services: fakes in the Editor (or when forced), real SDK adapters on a device.
    /// Adapters live in their own assemblies and register a creator here at startup, so this assembly never
    /// references an SDK. A service with no registered adapter falls back to its fake.
    /// </summary>
    public static class ServiceFactory
    {
        private static Func<PlatformConfig, IAdsService> _ads;
        private static Func<PlatformConfig, IIapService> _iap;
        private static Func<PlatformConfig, IConsentService> _consent;
        private static Func<PlatformConfig, IAnalyticsService> _analytics;
        private static Func<PlatformConfig, IHapticsService> _haptics;

        public static void RegisterAds(Func<PlatformConfig, IAdsService> create) => _ads = create;
        public static void RegisterIap(Func<PlatformConfig, IIapService> create) => _iap = create;
        public static void RegisterConsent(Func<PlatformConfig, IConsentService> create) => _consent = create;
        public static void RegisterAnalytics(Func<PlatformConfig, IAnalyticsService> create) => _analytics = create;
        public static void RegisterHaptics(Func<PlatformConfig, IHapticsService> create) => _haptics = create;

        /// <summary>Clears every registered adapter. Tests call this to start clean.</summary>
        public static void ResetRegistrations()
        {
            _ads = null;
            _iap = null;
            _consent = null;
            _analytics = null;
            _haptics = null;
        }

        public static AppServices Create(PlatformConfig config, RuntimePlatform platform, bool isEditor)
        {
            bool owned = config == null;
            if (owned) config = ScriptableObject.CreateInstance<PlatformConfig>();
            try
            {
                if (isEditor || config.forceFakesOnDevice) return Fakes();

                var consent = Safe("Consent", _consent, config, () => new FakeConsentService { Needs = false }, out bool realConsent);
                // Real ads only run together with real consent: never show ads without a consent adapter in place.
                var ads = config.HasAdKeys(platform) && realConsent
                    ? Safe("Ads", _ads, config, () => new FakeAdsService { Ready = false }, out _)
                    : new FakeAdsService { Ready = false };

                return new AppServices
                {
                    Ads = ads,
                    Iap = Safe("Iap", _iap, config, () => new FakeIapService(), out _),
                    Consent = consent,
                    Analytics = Safe("Analytics", _analytics, config, () => new NullAnalyticsService(), out _),
                    Haptics = Safe("Haptics", _haptics, config, () => new FakeHapticsService(), out _),
                    Clock = new SystemClock(),
                };
            }
            finally
            {
                if (owned) UnityEngine.Object.DestroyImmediate(config);
            }
        }

        /// <summary>
        /// Runs a registered hook. No hook: the fallback, silently. A hook that throws or returns null: the fallback
        /// plus one warning, so a broken adapter degrades to a fake instead of breaking startup.
        /// </summary>
        private static T Safe<T>(string name, Func<PlatformConfig, T> create, PlatformConfig config, Func<T> fallback, out bool real)
            where T : class
        {
            real = false;
            if (create == null) return fallback();
            try
            {
                var service = create(config);
                if (service != null)
                {
                    real = true;
                    return service;
                }
                Debug.LogWarning($"{name} adapter returned null; using the fake.");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"{name} adapter failed ({e.GetType().Name}: {e.Message}); using the fake.");
            }
            return fallback();
        }

        private static AppServices Fakes() => new AppServices
        {
            Ads = new FakeAdsService(),
            Iap = new FakeIapService(),
            Consent = new FakeConsentService { Needs = false },
            Analytics = new NullAnalyticsService(),
            Haptics = new FakeHapticsService(),
            Clock = new SystemClock(),
        };
    }
}
