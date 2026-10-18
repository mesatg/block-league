using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class DailyRewardTests
    {
        private FakeClock _clock;
        private PlayerState _state;
        private Wallet _wallet;
        private DailyRewardService _daily;

        [SetUp]
        public void SetUp()
        {
            _clock = new FakeClock();
            _state = PlayerState.CreateNew(_clock.UtcNow);
            _wallet = new Wallet(_state);
            _daily = new DailyRewardService(_state, _wallet, _clock);
        }

        [Test]
        public void FirstClaim_Pays20_AndIsFirstClaimEver()
        {
            Assert.IsTrue(_daily.CanClaim);
            Assert.IsTrue(_daily.IsFirstClaimEver);
            Assert.AreEqual(0, _daily.TodayIndex);
            Assert.AreEqual(20, _daily.Claim());
            Assert.AreEqual(20, _wallet.Coins);
            Assert.IsFalse(_daily.IsFirstClaimEver);
        }

        [Test]
        public void SameDay_SecondClaim_NotAllowed()
        {
            _daily.Claim();
            _clock.Advance(TimeSpan.FromHours(5));
            Assert.IsFalse(_daily.CanClaim);
            Assert.Throws<InvalidOperationException>(() => _daily.Claim());
            Assert.AreEqual(20, _wallet.Coins);
        }

        [Test]
        public void ConsecutiveDays_FollowSchedule()
        {
            var paid = new List<int>();
            for (int day = 0; day < 8; day++)
            {
                paid.Add(_daily.Claim());
                _clock.Advance(TimeSpan.FromDays(1));
            }
            CollectionAssert.AreEqual(new[] { 20, 30, 40, 50, 60, 80, 150, 20 }, paid);
        }

        [Test]
        public void MissedDay_ResetsToDayOne()
        {
            _daily.Claim();
            _clock.Advance(TimeSpan.FromDays(1));
            _daily.Claim();
            _clock.Advance(TimeSpan.FromDays(2));

            Assert.AreEqual(0, _daily.TodayIndex);
            Assert.AreEqual(20, _daily.Claim());
        }

        [Test]
        public void LocalMidnight_StartsNewDay()
        {
            _clock.UtcNow = new DateTime(2026, 10, 18, 20, 30, 0, DateTimeKind.Utc); // 23:30 local
            _daily.Claim();
            _clock.Advance(TimeSpan.FromMinutes(45)); // 00:15 local, next day
            Assert.IsTrue(_daily.CanClaim);
            Assert.AreEqual(30, _daily.Claim());
        }

        [Test]
        public void Claim_ClockMovedBackwards_NotClaimableAgain()
        {
            _daily.Claim();
            _clock.Advance(TimeSpan.FromDays(-3));
            Assert.IsFalse(_daily.CanClaim);
            Assert.DoesNotThrow(() => { var _ = _daily.TodayIndex + _daily.TodayReward; });
        }

        [Test]
        public void CorruptLastClaimDate_TreatedAsNever()
        {
            _state.Daily.LastClaimDate = "not-a-date";
            _state.Daily.Streak = 4;
            Assert.IsTrue(_daily.CanClaim);
            Assert.AreEqual(0, _daily.TodayIndex);
        }

        [Test]
        public void TodayReward_MatchesIndex()
        {
            _daily.Claim();
            _clock.Advance(TimeSpan.FromDays(1));
            Assert.AreEqual(1, _daily.TodayIndex);
            Assert.AreEqual(30, _daily.TodayReward);
        }
    }
}
