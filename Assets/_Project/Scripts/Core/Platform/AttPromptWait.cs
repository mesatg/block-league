namespace BlockLeague.Core
{
    /// <summary>
    /// How long the consent flow waits for an answer to the iOS App Tracking Transparency prompt while the status is
    /// still undetermined. The prompt takes the app's focus while it is on screen, so:
    /// no focus loss within <see cref="AppearSeconds"/> means it never showed; while the focus is away the player is
    /// answering; focus back without an answer (a call, Control Center, an app switch, or iOS dismissing the prompt
    /// on background) leaves <see cref="ReturnSeconds"/> for the status to update; and the whole step never takes
    /// longer than <see cref="MaxSeconds"/>. Callers check the ATT status first and use this only while undetermined.
    /// </summary>
    public sealed class AttPromptWait
    {
        public const float AppearSeconds = 5f;
        public const float ReturnSeconds = 2f;
        public const float MaxSeconds = 60f;

        private readonly float _start;
        private float _deadline;
        private bool _away;

        public AttPromptWait(float now)
        {
            _start = now;
            _deadline = now + AppearSeconds;
        }

        public void FocusChanged(bool focused, float now)
        {
            if (!focused)
            {
                _away = true;
                return;
            }
            if (!_away) return;
            _away = false;
            _deadline = now + ReturnSeconds;
        }

        /// <summary>True while the flow should keep waiting for the player's ATT answer.</summary>
        public bool KeepWaiting(float now)
        {
            if (now - _start >= MaxSeconds) return false;
            return _away || now < _deadline;
        }
    }
}
