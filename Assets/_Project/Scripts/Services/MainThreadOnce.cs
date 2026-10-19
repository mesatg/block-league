using System;

namespace BlockLeague.Services
{
    /// <summary>Something <see cref="MainThreadPump"/> can tick every frame until it reports done.</summary>
    public interface IMainThreadTickable
    {
        bool Done { get; }
        void Tick(float unscaledNow);
    }

    /// <summary>
    /// Bridges an SDK callback to game code with three guarantees: the target runs on the main thread (the SDK may
    /// post from any thread), at most once (first <see cref="Post"/> wins), and always (if nothing is posted within
    /// the timeout, the timeout value is delivered instead). The timeout clock starts at the first
    /// <see cref="Tick"/>, which <see cref="MainThreadPump"/> calls every frame.
    /// </summary>
    public sealed class MainThreadOnce<T> : IMainThreadTickable
    {
        private readonly object _lock = new object();
        private readonly Action<T> _target;
        private readonly float _timeoutSeconds;
        private readonly T _timeoutValue;
        private bool _posted;
        private T _value;
        private bool _delivered;
        private float? _deadline;

        public MainThreadOnce(Action<T> target, float timeoutSeconds, T timeoutValue)
        {
            _target = target;
            _timeoutSeconds = timeoutSeconds;
            _timeoutValue = timeoutValue;
        }

        /// <summary>True once the target has been invoked (with the posted value or the timeout value).</summary>
        public bool Done
        {
            get { lock (_lock) return _delivered; }
        }

        /// <summary>Any thread. The first call wins; later calls, and calls after delivery, are ignored.</summary>
        public void Post(T value)
        {
            lock (_lock)
            {
                if (_posted || _delivered) return;
                _posted = true;
                _value = value;
            }
        }

        /// <summary>Main thread. Delivers the posted value, or the timeout value once the deadline has passed.</summary>
        public void Tick(float unscaledNow)
        {
            T deliver;
            lock (_lock)
            {
                if (_delivered) return;
                if (!_deadline.HasValue) _deadline = unscaledNow + _timeoutSeconds;
                if (_posted) deliver = _value;
                else if (unscaledNow >= _deadline.Value) deliver = _timeoutValue;
                else return;
                _delivered = true;
            }
            _target?.Invoke(deliver);
        }
    }
}
