using System;
using System.Globalization;

namespace BlockLeague.UI
{
    /// <summary>English number and time formats regardless of the device language (UI is English in v1).</summary>
    public static class UiFormat
    {
        public static string Number(int value) => value.ToString("N0", CultureInfo.InvariantCulture);

        public static string Countdown(TimeSpan t) =>
            $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}";
    }
}
