using System;

namespace BlockLeague.Core.Tests
{
    /// <summary>Controllable clock for tests; local time is UTC+3 (Türkiye) unless set otherwise.</summary>
    public sealed class FakeClock : IClock
    {
        public DateTime UtcNow { get; set; }
        public TimeSpan Offset { get; set; } = TimeSpan.FromHours(3);
        public DateTime LocalNow => UtcNow + Offset;

        public FakeClock(DateTime utcNow)
        {
            UtcNow = utcNow;
        }

        public FakeClock() : this(new DateTime(2026, 10, 18, 9, 0, 0, DateTimeKind.Utc))
        {
        }

        public void Advance(TimeSpan t) => UtcNow += t;
    }
}
