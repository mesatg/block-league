using System;
using BlockLeague.Core;

namespace BlockLeague.Services
{
    /// <summary>
    /// Decides how one full-screen ad show ends, independent of any SDK. The SDK reports reward and close as
    /// separate, possibly reordered callbacks (any thread), so a close without a reward waits a short grace period
    /// for a late reward before reporting <see cref="AdResult.Skipped"/>. An ad that never starts fails after the
    /// start timeout; one that starts but never closes fails at the stuck net. The finish callback runs exactly once,
    /// on the thread that ticks (the main thread).
    /// </summary>
    public sealed class AdShowState : IMainThreadTickable
    {
        public const float StartTimeoutSeconds = 8f;
        public const float RewardGraceSeconds = 1.5f;
        public const float StuckTimeoutSeconds = 180f;

        private readonly object _lock = new object();
        private readonly bool _expectsReward;
        private readonly MainThreadOnce<AdResult> _result;
        private bool _displayed;
        private bool _rewarded;
        private bool _closed;
        private float? _startDeadline;
        private float? _graceDeadline;

        public AdShowState(Action<AdResult> finish, bool expectsReward)
        {
            _expectsReward = expectsReward;
            _result = new MainThreadOnce<AdResult>(finish, StuckTimeoutSeconds, AdResult.Failed);
        }

        public bool Done => _result.Done;

        /// <summary>Any thread: the ad is on screen.</summary>
        public void Displayed()
        {
            lock (_lock) _displayed = true;
        }

        /// <summary>Any thread: the player earned the reward (before or after close).</summary>
        public void Rewarded()
        {
            lock (_lock) _rewarded = true;
            _result.Post(AdResult.Completed);
        }

        /// <summary>Any thread: the ad was dismissed.</summary>
        public void Closed()
        {
            bool complete;
            lock (_lock)
            {
                _closed = true;
                complete = !_expectsReward || _rewarded;
            }
            if (complete) _result.Post(AdResult.Completed);
        }

        /// <summary>Any thread: the SDK could not show the ad.</summary>
        public void DisplayFailed() => _result.Post(AdResult.Failed);

        public void Tick(float unscaledNow)
        {
            lock (_lock)
            {
                if (!_startDeadline.HasValue) _startDeadline = unscaledNow + StartTimeoutSeconds;
                if (!_displayed && !_closed && unscaledNow >= _startDeadline.Value) _result.Post(AdResult.Failed);

                if (_closed && _expectsReward && !_rewarded)
                {
                    if (!_graceDeadline.HasValue) _graceDeadline = unscaledNow + RewardGraceSeconds;
                    else if (unscaledNow >= _graceDeadline.Value) _result.Post(AdResult.Skipped);
                }
            }
            _result.Tick(unscaledNow);
        }
    }
}
