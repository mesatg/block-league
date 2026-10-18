using System;
using NUnit.Framework;

namespace BlockLeague.Core.Tests
{
    public class OfferTests
    {
        private FakeClock _clock;
        private PlayerState _state;
        private OfferService _offers;

        [SetUp]
        public void SetUp()
        {
            _clock = new FakeClock();
            _state = PlayerState.CreateNew(_clock.UtcNow);
            _offers = new OfferService(_state, _clock);
        }

        [Test]
        public void Starter_AvailableInsideWindow()
        {
            _clock.Advance(TimeSpan.FromHours(47.9));
            Assert.IsTrue(_offers.StarterPackAvailable);
        }

        [Test]
        public void Starter_ExpiresAfter48h()
        {
            _clock.Advance(TimeSpan.FromHours(48));
            Assert.IsFalse(_offers.StarterPackAvailable);
            Assert.AreEqual(TimeSpan.Zero, _offers.StarterTimeLeft);
        }

        [Test]
        public void Starter_GoneAfterPurchase()
        {
            _state.Offers.StarterPackBought = true;
            Assert.IsFalse(_offers.StarterPackAvailable);
        }

        [Test]
        public void Popup_OnlyAfterFirstGame_AndOnce()
        {
            Assert.IsFalse(_offers.ShouldShowStarterPopup, "no game played yet");
            _state.GamesPlayed = 1;
            Assert.IsTrue(_offers.ShouldShowStarterPopup);
            _offers.MarkStarterPopupShown();
            Assert.IsFalse(_offers.ShouldShowStarterPopup);
        }

        [Test]
        public void Popup_NotShownWhenExpired()
        {
            _state.GamesPlayed = 1;
            _clock.Advance(TimeSpan.FromDays(3));
            Assert.IsFalse(_offers.ShouldShowStarterPopup);
        }

        [Test]
        public void TimeLeft_CountsDown()
        {
            _clock.Advance(TimeSpan.FromHours(10));
            Assert.AreEqual(TimeSpan.FromHours(38), _offers.StarterTimeLeft);
        }
    }
}
