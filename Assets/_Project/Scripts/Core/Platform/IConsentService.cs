using System;

namespace BlockLeague.Core
{
    /// <summary>Privacy consent facade (Google UMP + iOS ATT in Plan 4).</summary>
    public interface IConsentService
    {
        bool NeedsConsent { get; }

        /// <param name="done">
        /// Receives whether ads may be personalized. Always invoked exactly once; errors and timeouts answer false.
        /// </param>
        void RequestConsent(Action<bool> done);

        /// <summary>True when the player can reopen the privacy choices form (e.g. UMP privacy options required).</summary>
        bool CanShowPrivacyOptions { get; }

        /// <param name="done">Invoked once when the form is closed (or could not be shown).</param>
        void ShowPrivacyOptions(Action done);
    }
}
