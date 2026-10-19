using System;

namespace BlockLeague.Core
{
    /// <summary>Reconnect delay for the store: 2, 4, 8 ... capped at 60 seconds; <see cref="Reset"/> after a success.</summary>
    public sealed class IapBackoff
    {
        private const float MaxSeconds = 60f;
        private int _failures;

        public float NextDelay()
        {
            _failures = Math.Min(_failures + 1, 16);
            return Math.Min(MaxSeconds, (float)Math.Pow(2, _failures));
        }

        public void Reset() => _failures = 0;
    }
}
