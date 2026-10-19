namespace BlockLeague.Core
{
    /// <summary>
    /// Decides when the store adapter tries to connect again. Told what happened, it answers "retry after N seconds" or
    /// null. Delays grow 2, 4, 8 ... 60 s across consecutive failed cycles and reset only after products were really
    /// fetched, never on a bare connect (a failed Connect can complete without throwing). One retry is pending at a
    /// time, and a disconnect raised while a cycle is connecting is part of that cycle's failure, not a second one.
    /// Main thread only.
    /// </summary>
    public sealed class IapRetryPolicy
    {
        private readonly IapBackoff _backoff = new IapBackoff();
        private bool _cycleActive;
        private bool _retryPending;

        /// <summary>A connect cycle starts (first launch, or the scheduled retry came due).</summary>
        public void BeginCycle()
        {
            _retryPending = false;
            _cycleActive = true;
        }

        /// <summary>The Connect call returned; <paramref name="connected"/> is the real connection state afterwards.</summary>
        public float? ConnectFinished(bool connected)
        {
            _cycleActive = false;
            return connected ? (float?)null : Fail();
        }

        /// <summary>The product fetch ended. Success resets the backoff.</summary>
        public float? ProductsFetched(bool ok)
        {
            if (ok)
            {
                _backoff.Reset();
                return null;
            }
            return Fail();
        }

        /// <summary>The store dropped the connection.</summary>
        public float? Disconnected() => _cycleActive ? (float?)null : Fail();

        private float? Fail()
        {
            if (_retryPending) return null;
            _retryPending = true;
            return _backoff.NextDelay();
        }
    }
}
