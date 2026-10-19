using System;
using BlockLeague.Core;

namespace BlockLeague.Services
{
    /// <summary>
    /// Stand-in consent flow: needed on every launch (like real UMP) unless <see cref="Needs"/> is off, answers
    /// <see cref="Analytics"/> and <see cref="Personalized"/> (both true by default).
    /// </summary>
    public sealed class FakeConsentService : IConsentService
    {
        public bool Needs = true;
        public bool Personalized = true;
        public bool Analytics = true;

        /// <summary>Never calls back, like a hung consent SDK; the app's timeout must resolve it.</summary>
        public bool NeverAnswer;

        /// <summary>Keeps the callback until <see cref="Release"/>, like a user who takes a while with the form.</summary>
        public bool Withhold;

        private Action<ConsentAnswer> _held;

        public int RequestCount { get; private set; }

        /// <summary>Tests set this to simulate a consent form or ATT prompt on screen.</summary>
        public bool IsShowingForm { get; set; }

        public bool CanShowPrivacyOptions { get; set; }
        public int PrivacyOptionsShown { get; private set; }

        public bool NeedsConsent => Needs;

        public void RequestConsent(Action<ConsentAnswer> done)
        {
            RequestCount++;
            if (NeverAnswer) return;
            if (Withhold)
            {
                _held = done;
                return;
            }
            done?.Invoke(new ConsentAnswer(Analytics, Personalized));
        }

        public void Release(ConsentAnswer answer)
        {
            var done = _held;
            _held = null;
            done?.Invoke(answer);
        }

        public void ShowPrivacyOptions(Action done)
        {
            PrivacyOptionsShown++;
            done?.Invoke();
        }
    }
}
