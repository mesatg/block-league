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

                return new AppServices
                {
                    Ads = config.HasAdKeys(platform) && _ads != null
                        ? _ads(config)
                        : new FakeAdsService { Ready = false },
                    Iap = _iap != null ? _iap(config) : new FakeIapService(),
                    Consent = _consent != null ? _consent(config) : new FakeConsentService { Needs = false },
                    Analytics = _analytics != null ? _analytics(config) : new NullAnalyticsService(),
                    Haptics = _haptics != null ? _haptics(config) : new FakeHapticsService(),
                    Clock = new SystemClock(),
                };
            }
            finally
            {
                if (owned) UnityEngine.Object.DestroyImmediate(config);
            }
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
