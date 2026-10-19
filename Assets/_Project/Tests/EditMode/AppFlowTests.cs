using System;
using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class AppFlowTests
    {
        private sealed class StubConsent : IConsentService
        {
            public bool Needs = true;
            public bool NeedsConsent => Needs;
            public void RequestConsent(Action<ConsentAnswer> done) => done(ConsentAnswer.Granted);
            public bool IsShowingForm => false;
            public bool CanShowPrivacyOptions => false;
            public void ShowPrivacyOptions(Action done) => done();
        }

        private FakeClock _clock;
        private PlayerState _state;
        private Wallet _wallet;
        private DailyRewardService _daily;
        private AdPolicy _ads;
        private StubConsent _consent;
        private AppFlow _flow;

        [SetUp]
        public void SetUp()
        {
            _clock = new FakeClock();
            _state = PlayerState.CreateNew(_clock.UtcNow);
            _wallet = new Wallet(_state);
            _daily = new DailyRewardService(_state, _wallet, _clock);
            _ads = new AdPolicy(_state, _wallet, _clock, new AdConfig());
            _consent = new StubConsent();
            _flow = new AppFlow(_state, _daily, new OfferService(_state, _clock), _ads, _consent);
        }

        [Test]
        public void Launch_FirstEver_AsksConsent() => Assert.AreEqual(LaunchStep.Consent, _flow.NextAfterSplash());

        [Test]
        public void Launch_ConsentResolvedThisLaunch_FirstGame()
        {
            _flow.ConsentResolved();
            Assert.AreEqual(LaunchStep.FirstGame, _flow.NextAfterSplash());
        }

        [Test]
        public void Launch_ConsentSavedEarlier_StillAsksEveryLaunch()
        {
            // Google requires the UMP update on every launch (an offline first answer or a changed requirement is
            // only noticed then); UMP shows the form only when it is required.
            _state.Consent.Completed = true;
            Assert.AreEqual(LaunchStep.Consent, _flow.NextAfterSplash());
        }

        [Test]
        public void SavedConsent_NeverAnswered_IsDenied() => Assert.AreEqual(ConsentAnswer.Denied, _state.Consent.Saved);

        [Test]
        public void SavedConsent_Answered_ReturnsBothParts()
        {
            _state.Consent.Remember(new ConsentAnswer(true, false));
            Assert.IsTrue(_state.Consent.Completed);
            Assert.AreEqual(new ConsentAnswer(true, false), _state.Consent.Saved);
        }

        [Test]
        public void Launch_ConsentNotNeeded_FirstGame()
        {
            _consent.Needs = false;
            Assert.AreEqual(LaunchStep.FirstGame, _flow.NextAfterSplash());
        }

        [Test]
        public void Launch_ActiveGameSaved_GoesHome()
        {
            _flow.ConsentResolved();
            _state.HasActiveGame = true;
            Assert.AreEqual(LaunchStep.Home, _flow.NextAfterSplash());
            Assert.IsTrue(_flow.HomePlayResumes);
        }

        [Test]
        public void Launch_Returning_Home()
        {
            _flow.ConsentResolved();
            _state.GamesPlayed = 3;
            Assert.AreEqual(LaunchStep.Home, _flow.NextAfterSplash());
            Assert.IsFalse(_flow.HomePlayResumes);
        }

        [Test]
        public void Home_DailyClaimable_OpensDaily() => Assert.AreEqual(HomeStep.DailyReward, _flow.OnHomeShown());

        [Test]
        public void Home_AlreadyClaimed_None()
        {
            _daily.Claim();
            Assert.AreEqual(HomeStep.None, _flow.OnHomeShown());
        }

        [Test]
        public void DailyClaim_First_LockedGuide() => Assert.AreEqual(AfterDailyClaim.LockedPlayGuide, _flow.OnDailyClaimed(true));

        [Test]
        public void DailyClaim_Later_Pulse() => Assert.AreEqual(AfterDailyClaim.PulsePlay, _flow.OnDailyClaimed(false));

        [Test]
        public void ResultsExit_FirstGame_StarterPopup()
        {
            _state.GamesPlayed = 1;
            Assert.AreEqual(AfterResults.StarterPackPopup, _flow.OnResultsExit());
        }

        [Test]
        public void ResultsExit_StarterBeatsInterstitial()
        {
            _state.GamesPlayed = 5;
            _state.Ads.GamesSinceInterstitial = 5;
            Assert.IsTrue(_ads.ShouldShowInterstitial());
            Assert.AreEqual(AfterResults.StarterPackPopup, _flow.OnResultsExit());
        }

        [Test]
        public void ResultsExit_FifthGame_Interstitial()
        {
            _state.Offers.StarterPopupShown = true;
            _state.GamesPlayed = 5;
            _state.Ads.GamesSinceInterstitial = 2;
            Assert.AreEqual(AfterResults.Interstitial, _flow.OnResultsExit());
        }

        [Test]
        public void ResultsExit_RemoveAds_None()
        {
            _state.Offers.StarterPackBought = true;
            _state.RemoveAds = true;
            _state.GamesPlayed = 9;
            _state.Ads.GamesSinceInterstitial = 9;
            Assert.AreEqual(AfterResults.None, _flow.OnResultsExit());
        }
    }
}
