namespace BlockLeague.Core
{
    /// <summary>Analytics facade (Firebase in Plan 4). Event names and parameter keys live in <see cref="AnalyticsEvents"/>.</summary>
    public interface IAnalyticsService
    {
        /// <summary>
        /// Applies the consent once it resolves (and again when it changes): <see cref="ConsentAnswer.Analytics"/>
        /// switches collection and analytics storage, <see cref="ConsentAnswer.AdsPersonalized"/> the ad signals.
        /// </summary>
        void SetConsent(ConsentAnswer consent);

        void Log(string name, params (string key, object value)[] parameters);
    }
}
