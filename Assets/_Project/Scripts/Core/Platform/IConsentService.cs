using System;

namespace BlockLeague.Core
{
    /// <summary>Privacy consent facade (Google UMP + iOS ATT in Plan 4).</summary>
    public interface IConsentService
    {
        bool NeedsConsent { get; }

        /// <param name="done">Receives whether ads may be personalized.</param>
        void RequestConsent(Action<bool> done);
    }
}
