using System;

namespace BlockLeague.Core
{
    /// <summary>Privacy consent facade (Google UMP + iOS ATT in Plan 4).</summary>
    public interface IConsentService
    {
        /// <summary>True when the launch flow must ask this service (every launch for the real UMP service).</summary>
        bool NeedsConsent { get; }

        /// <param name="done">
        /// Receives the analytics and ad-personalization answer. Always invoked exactly once; errors answer
        /// <see cref="ConsentAnswer.Denied"/>.
        /// </param>
        void RequestConsent(Action<ConsentAnswer> done);

        /// <summary>
        /// True while a consent form or the ATT prompt is on screen waiting for the player. The launch timeout is
        /// suspended meanwhile: it only covers an SDK that does not answer, never a player who is still reading.
        /// </summary>
        bool IsShowingForm { get; }

        /// <summary>True when the player can reopen the privacy choices form (e.g. UMP privacy options required).</summary>
        bool CanShowPrivacyOptions { get; }

        /// <param name="done">Invoked once when the form is closed (or could not be shown).</param>
        void ShowPrivacyOptions(Action done);
    }
}
