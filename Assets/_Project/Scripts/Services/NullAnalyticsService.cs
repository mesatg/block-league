using BlockLeague.Core;

namespace BlockLeague.Services
{
    /// <summary>Analytics that goes nowhere: the default until a real backend is wired.</summary>
    public sealed class NullAnalyticsService : IAnalyticsService
    {
        public void SetConsent(ConsentAnswer consent) { }

        public void Log(string name, params (string key, object value)[] parameters) { }
    }
}
