using System;

namespace BlockLeague.Core
{
    /// <summary>
    /// The player's privacy answer, split by use: <see cref="Analytics"/> allows measuring how the game is played
    /// (Firebase analytics storage and collection), <see cref="AdsPersonalized"/> allows personalized ads (ad storage,
    /// ad user data, ad personalization). The two can differ, e.g. an EEA player who only accepts TCF purpose 1.
    /// </summary>
    public readonly struct ConsentAnswer : IEquatable<ConsentAnswer>
    {
        public readonly bool Analytics;
        public readonly bool AdsPersonalized;

        public ConsentAnswer(bool analytics, bool adsPersonalized)
        {
            Analytics = analytics;
            AdsPersonalized = adsPersonalized;
        }

        /// <summary>Nothing allowed: the answer for errors, timeouts and missing consent.</summary>
        public static ConsentAnswer Denied => new ConsentAnswer(false, false);

        public static ConsentAnswer Granted => new ConsentAnswer(true, true);

        public bool Equals(ConsentAnswer other) => Analytics == other.Analytics && AdsPersonalized == other.AdsPersonalized;
        public override bool Equals(object obj) => obj is ConsentAnswer other && Equals(other);
        public override int GetHashCode() => (Analytics ? 1 : 0) | (AdsPersonalized ? 2 : 0);
        public override string ToString() => $"(analytics={Analytics}, adsPersonalized={AdsPersonalized})";
    }
}
