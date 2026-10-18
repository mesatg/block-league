using System;
using BlockLeague.Core;

namespace BlockLeague.Services
{
    /// <summary>Stand-in consent flow: always needed until answered, answers <see cref="Personalized"/> (true by default).</summary>
    public sealed class FakeConsentService : IConsentService
    {
        public bool Needs = true;
        public bool Personalized = true;

        /// <summary>Never calls back, like a hung consent form; the app's timeout must resolve it.</summary>
        public bool NeverAnswer;

        /// <summary>Keeps the callback until <see cref="Release"/>, like a user who takes a while with the form.</summary>
        public bool Withhold;

        private Action<bool> _held;

        public bool CanShowPrivacyOptions { get; set; }
        public int PrivacyOptionsShown { get; private set; }

        public bool NeedsConsent => Needs;

        public void RequestConsent(Action<bool> done)
        {
            if (NeverAnswer) return;
            if (Withhold)
            {
                _held = done;
                return;
            }
            done?.Invoke(Personalized);
        }

        public void Release(bool personalized)
        {
            var done = _held;
            _held = null;
            done?.Invoke(personalized);
        }

        public void ShowPrivacyOptions(Action done)
        {
            PrivacyOptionsShown++;
            done?.Invoke();
        }
    }
}
