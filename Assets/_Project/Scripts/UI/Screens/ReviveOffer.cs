using BlockLeague.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlockLeague.UI
{
    /// <summary>
    /// "No space left!" revive offer (spec §3.3/§5): a rewarded ad gives a fitting tray, once per game.
    /// A 5-second countdown, "No thanks" or Android back declines; a failed ad never blocks the flow.
    /// </summary>
    public sealed class ReviveOffer : UiScreen
    {
        public const float CountdownSeconds = 5f;

        private TMP_Text _countdown;
        private float _left;
        private bool _waitingForAd;

        public override bool IsPopup => true;
        public Button WatchButton { get; private set; }
        public Button NoThanksButton { get; private set; }

        protected override void Build()
        {
            var panel = UiFactory.Panel(Content, "Panel", UiTheme.Panel);
            UiFactory.At(panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 980));
            var top = new Vector2(0.5f, 1f);
            UiFactory.At(UiFactory.Text(panel, "Title", "No space left!", UiTheme.TitleSize), top, new Vector2(0, -130), new Vector2(820, 140));
            _countdown = UiFactory.At(UiFactory.Text(panel, "Countdown", "5", 160), top, new Vector2(0, -340), new Vector2(400, 200));
            _countdown.color = UiTheme.Gold;

            WatchButton = UiFactory.At(UiFactory.Button(panel, "Watch", "WATCH AD TO CONTINUE", Watch, UiTheme.Positive),
                top, new Vector2(0, -600), new Vector2(760, 160));
            WatchButton.GetComponentInChildren<TMP_Text>().fontSize = 46;
            NoThanksButton = UiFactory.At(UiFactory.Button(panel, "NoThanks", "No thanks", Decline, UiTheme.PanelLight),
                top, new Vector2(0, -810), new Vector2(460, 120));
        }

        public override void OnShow()
        {
            _left = CountdownSeconds;
            _waitingForAd = false;
            WatchButton.interactable = App.Ads.IsRewardedReady;
            WatchButton.GetComponentInChildren<TMP_Text>().text = App.Ads.IsRewardedReady ? "WATCH AD TO CONTINUE" : "Ad not available";
            _countdown.text = Mathf.CeilToInt(_left).ToString();
        }

        public override bool OnBack()
        {
            Decline();
            return true;
        }

        private void Update()
        {
            if (_waitingForAd) return; // the countdown pauses while an ad is on screen
            _left -= Time.deltaTime;
            _countdown.text = Mathf.Max(0, Mathf.CeilToInt(_left)).ToString();
            if (_left <= 0f) Decline();
        }

        private void Watch()
        {
            _waitingForAd = true;
            App.Ads.ShowRewarded(AdPlacements.Revive, result =>
            {
                _waitingForAd = false;
                if (result == AdResult.Completed)
                {
                    App.Router.Close(this);
                    App.Game.Session.Revive();
                    return;
                }
                WatchButton.interactable = false;
                WatchButton.GetComponentInChildren<TMP_Text>().text = "Ad not available";
            });
        }

        private void Decline()
        {
            if (!gameObject.activeSelf) return;
            App.Router.Close(this);
            App.Game.Session.DeclineRevive();
        }
    }
}
