using System;
using BlockLeague.Core;

namespace BlockLeague.Services
{
    /// <summary>Stand-in consent flow: always needed until answered, always answers "personalized".</summary>
    public sealed class FakeConsentService : IConsentService
    {
        public bool Needs = true;

        public bool NeedsConsent => Needs;

        public void RequestConsent(Action<bool> done) => done?.Invoke(true);
    }
}
