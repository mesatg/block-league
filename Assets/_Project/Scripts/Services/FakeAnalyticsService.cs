using System.Collections.Generic;
using BlockLeague.Core;

namespace BlockLeague.Services
{
    /// <summary>Records every event so tests can assert what the app reported.</summary>
    public sealed class FakeAnalyticsService : IAnalyticsService
    {
        public readonly List<(string name, Dictionary<string, object> p)> Events = new List<(string, Dictionary<string, object>)>();

        /// <summary>The last consent answer, or null before consent resolved.</summary>
        public ConsentAnswer? Consent { get; private set; }

        /// <summary>Whether analytics collection was last allowed, or null before consent resolved.</summary>
        public bool? ConsentGranted => Consent?.Analytics;

        public void SetConsent(ConsentAnswer consent) => Consent = consent;

        public void Log(string name, params (string key, object value)[] parameters)
        {
            var p = new Dictionary<string, object>();
            if (parameters != null)
                foreach (var (key, value) in parameters) p[key] = value;
            Events.Add((name, p));
        }
    }
}
