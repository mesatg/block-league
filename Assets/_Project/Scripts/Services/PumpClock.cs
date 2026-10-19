namespace BlockLeague.Services
{
    /// <summary>
    /// The pump's clock. It stops while the app is paused (a full-screen ad runs in its own activity) and resumes
    /// where it stopped, so time spent in the ad counts against no timeout, and the first resumed frame cannot expire
    /// a deadline before the SDK's queued callbacks have been delivered.
    /// </summary>
    public sealed class PumpClock
    {
        private float _offset;
        private bool _paused;
        private float _frozen;

        /// <summary>Call on pause/unpause or focus loss/gain; repeats of the same state are ignored.</summary>
        public void SetPaused(bool paused, float rawNow)
        {
            if (paused == _paused) return;
            _paused = paused;
            if (paused) _frozen = rawNow - _offset;
            else _offset = rawNow - _frozen;
        }

        /// <summary>Virtual time for this frame.</summary>
        public float Advance(float rawNow) => _paused ? _frozen : rawNow - _offset;
    }
}
