namespace BlockLeague.Core
{
    /// <summary>
    /// Pure rule for the consent answer: ads may be personalized only when Google UMP allows requesting ads and, on
    /// platforms with App Tracking Transparency (iOS), the player authorized tracking. Any failure answers false.
    /// </summary>
    public static class ConsentDecision
    {
        /// <param name="umpFailed">UMP update or form reported an error.</param>
        /// <param name="canRequestAds">UMP <c>CanRequestAds()</c>.</param>
        /// <param name="attApplicable">True on iOS, where ATT must also allow tracking.</param>
        /// <param name="attAuthorized">ATT status is authorized (ignored when not applicable).</param>
        public static bool Personalized(bool umpFailed, bool canRequestAds, bool attApplicable, bool attAuthorized)
        {
            if (umpFailed || !canRequestAds) return false;
            return !attApplicable || attAuthorized;
        }
    }
}
