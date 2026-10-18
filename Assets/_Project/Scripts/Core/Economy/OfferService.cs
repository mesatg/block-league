using System;

namespace BlockLeague.Core
{
    /// <summary>The one-time Starter Pack: 48 hours from first open, popup once after the first game (spec §4.2).</summary>
    public sealed class OfferService
    {
        public static readonly TimeSpan StarterWindow = TimeSpan.FromHours(48);

        private readonly PlayerState _state;
        private readonly IClock _clock;

        public OfferService(PlayerState state, IClock clock)
        {
            _state = state;
            _clock = clock;
        }

        public bool StarterPackAvailable => !_state.Offers.StarterPackBought && StarterTimeLeft > TimeSpan.Zero;

        public TimeSpan StarterTimeLeft
        {
            get
            {
                if (_state.Offers.StarterPackBought) return TimeSpan.Zero;
                var left = new DateTime(_state.FirstOpenUtcTicks, DateTimeKind.Utc) + StarterWindow - _clock.UtcNow;
                return left > TimeSpan.Zero ? left : TimeSpan.Zero;
            }
        }

        public bool ShouldShowStarterPopup =>
            StarterPackAvailable && !_state.Offers.StarterPopupShown && _state.GamesPlayed >= 1;

        public void MarkStarterPopupShown() => _state.Offers.StarterPopupShown = true;
    }
}
