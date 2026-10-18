using System;
using System.Globalization;

namespace BlockLeague.Core
{
    /// <summary>
    /// Seven-day login streak on the player's local calendar (spec §4.1). Missing a day restarts at day 1;
    /// a clock moved backwards never pays twice.
    /// </summary>
    public sealed class DailyRewardService
    {
        public static readonly int[] Rewards = { 20, 30, 40, 50, 60, 80, 150 };
        private const string DateFormat = "yyyy-MM-dd";

        private readonly PlayerState _state;
        private readonly Wallet _wallet;
        private readonly IClock _clock;

        public DailyRewardService(PlayerState state, Wallet wallet, IClock clock)
        {
            _state = state;
            _wallet = wallet;
            _clock = clock;
        }

        public bool IsFirstClaimEver => _state.Daily.TotalClaims == 0;

        public bool CanClaim => !TryGetLastClaim(out var last) || Today > last;

        /// <summary>Index (0–6) of today's reward: the claimable one, or the one already claimed today.</summary>
        public int TodayIndex
        {
            get
            {
                if (!TryGetLastClaim(out var last)) return 0;
                int days = (Today - last).Days;
                if (days <= 0) return Math.Max(0, _state.Daily.Streak - 1) % Rewards.Length;
                if (days == 1) return _state.Daily.Streak % Rewards.Length;
                return 0;
            }
        }

        public int TodayReward => Rewards[TodayIndex];

        public int Claim()
        {
            if (!CanClaim) throw new InvalidOperationException("Today's reward was already claimed.");

            int index = TodayIndex;
            int coins = Rewards[index];
            _state.Daily.LastClaimDate = Today.ToString(DateFormat, CultureInfo.InvariantCulture);
            _state.Daily.Streak = index + 1;
            _state.Daily.TotalClaims++;
            _wallet.Add(coins);
            return coins;
        }

        private DateTime Today => _clock.LocalNow.Date;

        private bool TryGetLastClaim(out DateTime last) =>
            DateTime.TryParseExact(_state.Daily.LastClaimDate, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out last);
    }
}
