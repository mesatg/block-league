using BlockLeague.Core;
using BlockLeague.Data;
using BlockLeague.Services;
using BlockLeague.UI;
using NUnit.Framework;
using UnityEngine.TestTools;
using UnityEngine;

namespace BlockLeague.Core.Tests
{
    public class ServiceFactoryTests
    {
        private PlatformConfig _empty;
        private PlatformConfig _keyed;

        [SetUp]
        public void SetUp()
        {
            ServiceFactory.ResetRegistrations();
            _empty = ScriptableObject.CreateInstance<PlatformConfig>();
            _keyed = ScriptableObject.CreateInstance<PlatformConfig>();
            _keyed.levelPlayAppKeyAndroid = "k";
            _keyed.rewardedAdUnitAndroid = "r";
            _keyed.interstitialAdUnitAndroid = "i";
        }

        [TearDown]
        public void TearDown()
        {
            ServiceFactory.ResetRegistrations();
            Object.DestroyImmediate(_empty);
            Object.DestroyImmediate(_keyed);
        }

        [Test]
        public void Factory_Editor_UsesFakes()
        {
            var s = ServiceFactory.Create(_keyed, RuntimePlatform.WindowsEditor, true);
            Assert.IsInstanceOf<FakeAdsService>(s.Ads);
            Assert.IsTrue(s.Ads.IsRewardedReady);
            Assert.IsInstanceOf<FakeIapService>(s.Iap);
            Assert.IsFalse(s.Consent.NeedsConsent);
            Assert.IsInstanceOf<NullAnalyticsService>(s.Analytics);
            Assert.IsInstanceOf<FakeHapticsService>(s.Haptics);
            Assert.IsInstanceOf<SystemClock>(s.Clock);
        }

        [Test]
        public void Factory_EmptyKeys_UsesFakesWithNoFill()
        {
            var s = ServiceFactory.Create(_empty, RuntimePlatform.Android, false);
            Assert.IsInstanceOf<FakeAdsService>(s.Ads);
            Assert.IsFalse(s.Ads.IsRewardedReady);
            Assert.IsFalse(s.Ads.IsInterstitialReady);
        }

        [Test]
        public void Factory_NullConfig_TreatedAsEmpty()
        {
            var s = ServiceFactory.Create(null, RuntimePlatform.Android, false);
            Assert.IsFalse(s.Ads.IsRewardedReady);
        }

        [Test]
        public void Factory_DeviceWithKeys_UsesRegisteredAdapters()
        {
            var ads = new FakeAdsService();
            var iap = new FakeIapService();
            var consent = new FakeConsentService();
            var analytics = new NullAnalyticsService();
            var haptics = new FakeHapticsService();
            PlatformConfig seen = null;
            ServiceFactory.RegisterAds(c => { seen = c; return ads; });
            ServiceFactory.RegisterIap(_ => iap);
            ServiceFactory.RegisterConsent(_ => consent);
            ServiceFactory.RegisterAnalytics(_ => analytics);
            ServiceFactory.RegisterHaptics(_ => haptics);

            var s = ServiceFactory.Create(_keyed, RuntimePlatform.Android, false);

            Assert.AreSame(ads, s.Ads);
            Assert.AreSame(_keyed, seen);
            Assert.AreSame(iap, s.Iap);
            Assert.AreSame(consent, s.Consent);
            Assert.AreSame(analytics, s.Analytics);
            Assert.AreSame(haptics, s.Haptics);
        }

        [Test]
        public void Factory_DeviceEmptyKeys_DoesNotUseRegisteredAds()
        {
            ServiceFactory.RegisterAds(_ => new FakeAdsService());
            var s = ServiceFactory.Create(_empty, RuntimePlatform.Android, false);
            Assert.IsFalse(s.Ads.IsRewardedReady);
        }

        [Test]
        public void Factory_DeviceWithoutHooks_FallsBackToFakes()
        {
            var s = ServiceFactory.Create(_keyed, RuntimePlatform.Android, false);
            Assert.IsInstanceOf<FakeIapService>(s.Iap);
            Assert.IsInstanceOf<FakeHapticsService>(s.Haptics);
            Assert.IsNotNull(s.Consent);
            Assert.IsNotNull(s.Analytics);
        }

        [Test]
        public void Factory_ForceFakes_Overrides()
        {
            _keyed.forceFakesOnDevice = true;
            ServiceFactory.RegisterIap(_ => throw new System.Exception("must not be called"));
            var s = ServiceFactory.Create(_keyed, RuntimePlatform.Android, false);
            Assert.IsInstanceOf<FakeIapService>(s.Iap);
            Assert.IsTrue(s.Ads.IsRewardedReady);
        }

        [Test]
        public void Factory_ThrowingHook_FallsBackToFakeWithOneWarning()
        {
            ServiceFactory.RegisterIap(_ => throw new System.Exception("boom"));
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Iap"));
            var s = ServiceFactory.Create(_keyed, RuntimePlatform.Android, false);
            Assert.IsInstanceOf<FakeIapService>(s.Iap);
        }

        [Test]
        public void Factory_NullReturningHook_FallsBackToFakeWithOneWarning()
        {
            ServiceFactory.RegisterHaptics(_ => null);
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Haptics"));
            var s = ServiceFactory.Create(_keyed, RuntimePlatform.Android, false);
            Assert.IsInstanceOf<FakeHapticsService>(s.Haptics);
        }

        [Test]
        public void Factory_ThrowingAdsHook_FallsBackToNoFillFake()
        {
            ServiceFactory.RegisterConsent(_ => new FakeConsentService());
            ServiceFactory.RegisterAds(_ => throw new System.Exception("boom"));
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Ads"));
            var s = ServiceFactory.Create(_keyed, RuntimePlatform.Android, false);
            Assert.IsInstanceOf<FakeAdsService>(s.Ads);
            Assert.IsFalse(s.Ads.IsRewardedReady);
        }

        [Test]
        public void Factory_RealAdsWithoutConsentHook_FallsBackToNoFillFake()
        {
            var ads = new FakeAdsService();
            ServiceFactory.RegisterAds(_ => ads);
            var s = ServiceFactory.Create(_keyed, RuntimePlatform.Android, false);
            Assert.AreNotSame(ads, s.Ads);
            Assert.IsFalse(s.Ads.IsRewardedReady);
        }

        [Test]
        public void Factory_RealAdsWithFailedConsentHook_FallsBackToNoFillFake()
        {
            var ads = new FakeAdsService();
            ServiceFactory.RegisterAds(_ => ads);
            ServiceFactory.RegisterConsent(_ => throw new System.Exception("boom"));
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Consent"));
            var s = ServiceFactory.Create(_keyed, RuntimePlatform.Android, false);
            Assert.AreNotSame(ads, s.Ads);
            Assert.IsFalse(s.Ads.IsRewardedReady);
        }
    }
}
