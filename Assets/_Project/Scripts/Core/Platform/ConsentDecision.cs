namespace BlockLeague.Core
{
    /// <summary>
    /// Pure rule for the consent answer. UMP's <c>CanRequestAds()</c> alone is not consent: it is also true after an
    /// EEA player chose "Do not consent". So, once UMP allows requesting ads, the IAB TCF v2 values UMP writes decide:
    /// where GDPR applies (<c>IABTCF_gdprApplies</c> == 1) analytics needs purpose 1 and personalized ads need purposes
    /// 1, 3 and 4 (<c>IABTCF_PurposeConsents</c>); elsewhere both are allowed. On iOS, App Tracking Transparency must
    /// also be authorized for personalized ads (analytics is first-party and does not depend on ATT).
    /// </summary>
    public static class ConsentDecision
    {
        /// <summary><c>IABTCF_gdprApplies</c> was not written (UMP has not determined it).</summary>
        public const int GdprUnknown = -1;

        /// <param name="canRequestAds">UMP <c>CanRequestAds()</c> (cached from the last session when the update failed).</param>
        /// <param name="gdprApplies"><c>IABTCF_gdprApplies</c>: 1 when GDPR applies, 0 when not, <see cref="GdprUnknown"/> when missing.</param>
        /// <param name="purposeConsents"><c>IABTCF_PurposeConsents</c>: one '0'/'1' per purpose, purpose 1 first; null when missing.</param>
        /// <param name="attApplicable">True on iOS, where ATT must also allow tracking for personalized ads.</param>
        /// <param name="attAuthorized">ATT status is authorized (ignored when not applicable).</param>
        public static ConsentAnswer Decide(bool canRequestAds, int gdprApplies, string purposeConsents, bool attApplicable, bool attAuthorized)
        {
            if (!canRequestAds) return ConsentAnswer.Denied;

            bool analytics = true;
            bool ads = true;
            if (gdprApplies == 1)
            {
                analytics = PurposeConsented(purposeConsents, 1);
                ads = analytics && PurposeConsented(purposeConsents, 3) && PurposeConsented(purposeConsents, 4);
            }
            if (attApplicable && !attAuthorized) ads = false;
            return new ConsentAnswer(analytics, ads);
        }

        /// <summary>Whether TCF purpose <paramref name="purpose"/> (1-based) is '1' in the purpose consent string.</summary>
        public static bool PurposeConsented(string purposeConsents, int purpose) =>
            purposeConsents != null && purpose >= 1 && purpose <= purposeConsents.Length && purposeConsents[purpose - 1] == '1';
    }
}
