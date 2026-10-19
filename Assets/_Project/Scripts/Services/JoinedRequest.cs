using System;
using System.Collections.Generic;

namespace BlockLeague.Services
{
    /// <summary>
    /// Lets overlapping callers share one underlying operation. The first <see cref="Join"/> starts it; later
    /// joins while it is in flight only queue their callback. <see cref="Complete"/> hands the same answer to every
    /// waiter exactly once. Main thread only.
    /// </summary>
    public sealed class JoinedRequest<T>
    {
        private readonly List<Action<T>> _waiters = new List<Action<T>>();
        private bool _inFlight;

        public bool InFlight => _inFlight;

        /// <summary>Queues <paramref name="callback"/>; calls <paramref name="start"/> only if nothing is in flight.</summary>
        public void Join(Action<T> callback, Action start)
        {
            if (callback != null) _waiters.Add(callback);
            if (_inFlight) return;
            _inFlight = true;
            start();
        }

        public void Complete(T value)
        {
            var waiters = _waiters.ToArray();
            _waiters.Clear();
            _inFlight = false;
            foreach (var w in waiters) w(value);
        }
    }

    /// <summary>
    /// Runs jobs one at a time in arrival order. A job receives a <c>finished</c> callback it must call exactly once
    /// when done; the next queued job starts then. Used so two UMP forms never overlap. Main thread only.
    /// </summary>
    public sealed class SerialGate
    {
        private readonly Queue<Action<Action>> _queue = new Queue<Action<Action>>();
        private bool _running;

        public void Run(Action<Action> job)
        {
            _queue.Enqueue(job);
            if (!_running) Next();
        }

        private void Next()
        {
            if (_queue.Count == 0) { _running = false; return; }
            _running = true;
            var job = _queue.Dequeue();
            bool finished = false;
            job(() =>
            {
                if (finished) return;
                finished = true;
                Next();
            });
        }
    }

    /// <summary>
    /// Wraps a pump item so an exception in its tick cannot escape into <see cref="MainThreadPump"/> (which would
    /// abort every other item): the exception is reported, <paramref name="onFault"/> runs (to post a fallback
    /// answer) and the item is dropped.
    /// </summary>
    public sealed class GuardedTickable : IMainThreadTickable
    {
        private readonly IMainThreadTickable _inner;
        private readonly Action<Exception> _onFault;
        private readonly Action<Exception> _log;
        private bool _faulted;

        public GuardedTickable(IMainThreadTickable inner, Action<Exception> onFault, Action<Exception> log = null)
        {
            _inner = inner;
            _onFault = onFault;
            _log = log ?? UnityEngine.Debug.LogException;
        }

        public bool Done => _faulted || _inner.Done;

        public void Tick(float unscaledNow)
        {
            if (_faulted) return;
            try { _inner.Tick(unscaledNow); }
            catch (Exception e)
            {
                _faulted = true;
                _log(e);
                _onFault?.Invoke(e);
            }
        }
    }
}
