namespace BlockLeague.Core
{
    /// <summary>Analytics facade (Firebase in Plan 4). Event names and parameter keys live in <see cref="AnalyticsEvents"/>.</summary>
    public interface IAnalyticsService
    {
        /// <summary>Whether analytics collection is allowed; called once consent resolves.</summary>
        void SetConsent(bool granted);

        void Log(string name, params (string key, object value)[] parameters);
    }
}
