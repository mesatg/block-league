namespace BlockLeague.Core
{
    public enum LaunchStep
    {
        Consent,
        FirstGame,
        Home,
    }

    public enum HomeStep
    {
        None,
        DailyReward,
    }

    public enum AfterDailyClaim
    {
        LockedPlayGuide,
        PulsePlay,
    }

    public enum AfterResults
    {
        StarterPackPopup,
        Interstitial,
        None,
    }

    /// <summary>
    /// "What comes next?" decisions of spec §5, kept out of the screens so they can be tested.
    /// At most one interruption per Results exit; the Starter Pack wins over an interstitial.
    /// </summary>
    public sealed class AppFlow
    {
        private readonly PlayerState _state;
        private readonly DailyRewardService _daily;
        private readonly OfferService _offers;
        private readonly AdPolicy _ads;
        private readonly IConsentService _consent;
        private bool _consentResolved;

        public AppFlow(PlayerState state, DailyRewardService daily, OfferService offers, AdPolicy ads, IConsentService consent)
        {
            _state = state;
            _daily = daily;
            _offers = offers;
            _ads = ads;
            _consent = consent;
        }

        public bool HomePlayResumes => _state.HasActiveGame;

        /// <summary>
        /// Consent comes first on every launch while the service needs it (the real UMP service always does: Google
        /// requires the consent information update each launch, and it only shows a form when one is required).
        /// </summary>
        public LaunchStep NextAfterSplash()
        {
            if (_consent.NeedsConsent && !_consentResolved) return LaunchStep.Consent;
            if (_state.GamesPlayed == 0 && !_state.HasActiveGame) return LaunchStep.FirstGame;
            return LaunchStep.Home;
        }

        /// <summary>The launch consent step finished this launch (answered or timed out); it is not asked again until the next launch.</summary>
        public void ConsentResolved() => _consentResolved = true;

        public HomeStep OnHomeShown() => _daily.CanClaim ? HomeStep.DailyReward : HomeStep.None;

        public AfterDailyClaim OnDailyClaimed(bool wasFirstClaimEver) =>
            wasFirstClaimEver ? AfterDailyClaim.LockedPlayGuide : AfterDailyClaim.PulsePlay;

        public AfterResults OnResultsExit()
        {
            if (_offers.ShouldShowStarterPopup) return AfterResults.StarterPackPopup;
            if (_ads.ShouldShowInterstitial()) return AfterResults.Interstitial;
            return AfterResults.None;
        }
    }
}
