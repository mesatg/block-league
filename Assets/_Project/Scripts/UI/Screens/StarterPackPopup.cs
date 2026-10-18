using System;
using BlockLeague.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlockLeague.UI
{
    /// <summary>One-time Starter Pack offer after the first game's results (spec §4.2).</summary>
    public sealed class StarterPackPopup : UiScreen
    {
        private Action _then;
        private bool _buying;
        private TMP_Text _timer;

        public override bool IsPopup => true;
        public Button BuyButton { get; private set; }
        public Button NoThanksButton { get; private set; }

        protected override void Build()
        {
            var panel = UiFactory.Panel(Content, "Panel", UiTheme.Panel);
            UiFactory.At(panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(920, 1140));
            var top = new Vector2(0.5f, 1f);
            UiFactory.At(UiFactory.Text(panel, "Badge", "BEST VALUE  -80%", UiTheme.SmallSize), top, new Vector2(0, -80), new Vector2(820, 70))
                .color = UiTheme.Gold;
            UiFactory.At(UiFactory.Text(panel, "Title", "STARTER PACK", UiTheme.TitleSize), top, new Vector2(0, -190), new Vector2(820, 140));
            UiFactory.At(UiFactory.Text(panel, "Contents", "Remove Ads\n+1,000 coins\nNeon blocks", UiTheme.BodySize), top, new Vector2(0, -430), new Vector2(820, 280));
            _timer = UiFactory.At(UiFactory.Text(panel, "Timer", string.Empty, UiTheme.SmallSize), top, new Vector2(0, -640), new Vector2(820, 70));
            _timer.color = UiTheme.Muted;

            BuyButton = UiFactory.At(UiFactory.Button(panel, "Buy", "$4.99", Buy, UiTheme.Positive), top, new Vector2(0, -800), new Vector2(560, 170));
            NoThanksButton = UiFactory.At(UiFactory.Button(panel, "NoThanks", "No thanks", Finish, UiTheme.PanelLight), top, new Vector2(0, -1010), new Vector2(420, 110));
        }

        /// <summary>Shows the offer once and continues with <paramref name="then"/> when it closes.</summary>
        public void Offer(Action then)
        {
            _then = then;
            _buying = false;
            App.Profile.Offers.MarkStarterPopupShown();
            App.Profile.Save();
            BuyButton.GetComponentInChildren<TMP_Text>().text = App.Iap.LocalizedPrice(IapRewards.StarterPackId);
            App.Router.ShowPopup(this);
        }

        public override bool OnBack()
        {
            Finish();
            return true;
        }

        private void Update() => _timer.text = "Ends in " + UiFormat.Countdown(App.Profile.Offers.StarterTimeLeft);

        private void Buy()
        {
            if (_buying) return;
            _buying = true;
            App.Iap.Purchase(IapRewards.StarterPackId, (outcome, transactionId) =>
            {
                _buying = false;
                if (outcome == PurchaseOutcome.Success) App.Profile.ApplyPurchase(IapRewards.StarterPackId, transactionId);
                if (outcome != PurchaseOutcome.Cancelled && gameObject.activeSelf) Finish();
            });
        }

        private void Finish()
        {
            var then = _then;
            _then = null;
            App.Router.Close(this);
            then?.Invoke();
        }
    }
}
