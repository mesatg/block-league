using BlockLeague.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlockLeague.UI
{
    /// <summary>
    /// "No space left!" revive offer (spec §3.3/§5): a rewarded ad once per game, or coins up to three times
    /// at rising prices. A 5-second countdown, "No thanks" or Android back declines; a failed ad never blocks
    /// the flow. Too few coins opens the Shop's Coins tab and Back from there returns to this offer.
    /// </summary>
    public sealed class ReviveOffer : UiScreen
    {
        public const float CountdownSeconds = 5f;

        private TMP_Text _countdown;
        private float _left;
        private bool _waitingForAd;
        private float _adStartedAt;
        private int _adToken;

        /// <summary>How long to wait for the ad network before treating the ad as failed.</summary>
        public float AdTimeoutSeconds { get; set; } = 8f;

        public override bool IsPopup => true;
        public Button WatchButton { get; private set; }
        public Button CoinButton { get; private set; }
        public Button NoThanksButton { get; private set; }

        protected override void Build()
        {
            var panel = UiFactory.Window(Content, "Panel").rectTransform;
            UiFactory.At(panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 1280));
            var top = new Vector2(0.5f, 1f);
            UiFactory.At(UiFactory.Icon(panel, "Heart", "heart", 150f), top, new Vector2(0, -130));
            UiFactory.At(UiFactory.Text(panel, "Title", "No space left!", UiTheme.TitleSize - 12, title: true), top, new Vector2(0, -290), new Vector2(820, 130));
            _countdown = UiFactory.At(UiFactory.Text(panel, "Countdown", "5", 160, title: true), top, new Vector2(0, -470), new Vector2(400, 200));
            _countdown.color = UiTheme.Gold;

            WatchButton = UiFactory.At(UiFactory.Button(panel, "Watch", "WATCH AD TO CONTINUE", Watch, ButtonColor.Green),
                top, new Vector2(0, -700), new Vector2(760, 160));
            WatchButton.GetComponentInChildren<TMP_Text>().SetSize(46);
            UiFactory.ButtonIcon(WatchButton, "ad", 72f);
            CoinButton = UiFactory.At(UiFactory.Button(panel, "Coins", "CONTINUE", PayCoins, ButtonColor.Red),
                top, new Vector2(0, -900), new Vector2(760, 160));
            CoinButton.GetComponentInChildren<TMP_Text>().SetSize(46);
            UiFactory.ButtonIcon(CoinButton, "coin", 72f);
            NoThanksButton = UiFactory.At(UiFactory.Button(panel, "NoThanks", "No thanks", Decline, ButtonColor.Blue),
                top, new Vector2(0, -1110), new Vector2(460, 120));
        }

        public override void OnShow()
        {
            _left = CountdownSeconds;
            _waitingForAd = false;
            _adToken++;
            var session = App.Game.Session;

            WatchButton.gameObject.SetActive(session.CanAdRevive);
            WatchButton.interactable = App.Ads.IsRewardedReady;
            WatchButton.GetComponentInChildren<TMP_Text>().text = App.Ads.IsRewardedReady ? "WATCH AD TO CONTINUE" : "Ad not available";

            CoinButton.gameObject.SetActive(session.CanCoinRevive);
            CoinButton.interactable = true;
            CoinButton.GetComponentInChildren<TMP_Text>().text = $"CONTINUE  {UiFormat.Number(session.NextCoinReviveCost)} coins";

            _countdown.text = Mathf.CeilToInt(_left).ToString();
        }

        public override bool OnBack()
        {
            Decline();
            return true;
        }

        private void Update()
        {
            if (_waitingForAd)
            {
                // The countdown pauses while an ad is on screen, but an ad that never answers counts as failed.
                if (Time.unscaledTime - _adStartedAt < AdTimeoutSeconds) return;
                _adToken++;
                _waitingForAd = false;
                CoinButton.interactable = true;
                App.Analytics.Log(AnalyticsEvents.AdFailed, (AnalyticsEvents.Placement, AdPlacements.Revive));
                MarkUnavailable();
            }
            _left -= Time.deltaTime;
            _countdown.text = Mathf.Max(0, Mathf.CeilToInt(_left)).ToString();
            if (_left <= 0f) Decline();
        }

        private void Watch()
        {
            if (_waitingForAd) return;
            _waitingForAd = true;
            _adStartedAt = Time.unscaledTime;
            WatchButton.interactable = false;
            CoinButton.interactable = false;
            int token = ++_adToken;
            App.Ads.ShowRewarded(AdPlacements.Revive, result =>
            {
                if (token != _adToken) return; // answered after a timeout or after the offer closed
                _waitingForAd = false;
                CoinButton.interactable = true;
                App.LogRewardedResult(AdPlacements.Revive, result);
                if (result == AdResult.Completed)
                {
                    App.Analytics.Log(AnalyticsEvents.Revive, (AnalyticsEvents.Source, AnalyticsEvents.ReviveByAd));
                    Resume(ReviveSource.Ad);
                    return;
                }
                MarkUnavailable();
            });
        }

        /// <summary>Takes the coins first, then revives; too few coins sends the player to the coin packs.</summary>
        private void PayCoins()
        {
            if (_waitingForAd) return;
            var session = App.Game.Session;
            if (!session.CanCoinRevive) return;

            int cost = session.NextCoinReviveCost;
            var wallet = App.Profile.Wallet;
            if (wallet.Coins < cost)
            {
                _adToken++;
                App.OpenShopForRevive(cost - wallet.Coins);
                return;
            }
            if (!wallet.TrySpend(cost)) return;

            App.Analytics.Log(AnalyticsEvents.Revive, (AnalyticsEvents.Source, AnalyticsEvents.ReviveByCoins), (AnalyticsEvents.Cost, cost));
            Resume(ReviveSource.Coins);
        }

        private void Resume(ReviveSource source)
        {
            _adToken++;
            App.Router.Close(this);
            App.Game.Session.Revive(source);
        }

        private void MarkUnavailable()
        {
            WatchButton.interactable = false;
            WatchButton.GetComponentInChildren<TMP_Text>().text = "Ad not available";
        }

        private void Decline()
        {
            if (!gameObject.activeSelf) return;
            _adToken++;
            _waitingForAd = false;
            App.Router.Close(this);
            App.Game.Session.DeclineRevive();
        }
    }
}
