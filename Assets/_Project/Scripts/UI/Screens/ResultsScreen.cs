using System;
using BlockLeague.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlockLeague.UI
{
    /// <summary>
    /// Results (spec §5): score, NEW BEST!, coins earned, 2x Coins by rewarded ad, Play Again / Home.
    /// Leaving runs the one allowed interruption: the Starter Pack popup or an interstitial.
    /// </summary>
    public sealed class ResultsScreen : UiScreen
    {
        private GameResult _result;
        private bool _leaving;
        private bool _doubling;
        private TMP_Text _score;
        private GameObject _newBest;

        public override bool IsPopup => false;
        public TMP_Text CoinsText { get; private set; }
        public Button DoubleButton { get; private set; }
        public Button PlayAgainButton { get; private set; }
        public Button HomeButton { get; private set; }

        protected override void Build()
        {
            var top = new Vector2(0.5f, 1f);
            UiFactory.At(UiFactory.Text(Content, "Title", "GAME OVER", UiTheme.TitleSize, title: true), top, new Vector2(0, -170), new Vector2(1000, 150));
            UiFactory.At(UiFactory.Card(Content, "ScoreCard"), top, new Vector2(0, -600), new Vector2(920, 640));
            _score = UiFactory.At(UiFactory.Text(Content, "Score", "0", 170, title: true), top, new Vector2(0, -500), new Vector2(860, 220));
            var best = UiFactory.IconText(Content, "NewBest", "crown", "NEW BEST!", UiTheme.BodySize, UiTheme.Gold, 72);
            _newBest = best.transform.parent.gameObject;
            UiFactory.At(best.transform.parent, top, new Vector2(0, -680));
            CoinsText = UiFactory.IconText(Content, "Coins", "coin", "+0 coins", UiTheme.BodySize, UiTheme.Gold, 72);
            UiFactory.At(CoinsText.transform.parent, top, new Vector2(0, -810));

            var center = new Vector2(0.5f, 0.5f);
            DoubleButton = UiFactory.At(UiFactory.Button(Content, "Double", "2X COINS", DoubleCoins, ButtonColor.Gold), center, new Vector2(0, -150), new Vector2(640, 160));
            UiFactory.ButtonIcon(DoubleButton, "ad", 72f);
            PlayAgainButton = UiFactory.At(UiFactory.Button(Content, "PlayAgain", "PLAY AGAIN", () => Leave(App.PlayAgain)), center, new Vector2(0, -360), new Vector2(640, 170));
            HomeButton = UiFactory.At(UiFactory.Button(Content, "Home", "HOME", () => Leave(App.GoHome), ButtonColor.Blue), center, new Vector2(0, -560), new Vector2(640, 140));
        }

        public void Show(GameResult result)
        {
            _result = result;
            _score.text = UiFormat.Number(result.Score);
            _newBest.SetActive(result.NewBest);
            CoinsText.text = $"+{UiFormat.Number(result.Coins)} coins";
            _leaving = false;
            _doubling = false;
            bool adReady = App.Ads.IsRewardedReady;
            DoubleButton.interactable = result.Coins > 0 && adReady;
            DoubleButton.GetComponentInChildren<TMP_Text>().text = result.Coins > 0 && !adReady ? "Ad not available" : "2X COINS";

            if (App.Feel == null) return;
            if (result.NewBest) App.Feel.PlayOnScreen(FeedbackPlanner.ForNewBest());
            App.Feel.PlayCoins(result.Coins, (RectTransform)CoinsText.transform.parent);
        }

        public override bool OnBack()
        {
            Leave(App.GoHome);
            return true;
        }

        private void DoubleCoins()
        {
            var result = _result; // the answer may arrive after the next game's results are showing
            if (_doubling || result == null || result.Doubled || result.Coins <= 0) return;
            _doubling = true;
            DoubleButton.interactable = false;
            App.Ads.ShowRewarded(AdPlacements.DoubleCoins, outcome =>
            {
                App.LogRewardedResult(AdPlacements.DoubleCoins, outcome);
                bool current = result == _result;
                if (current) _doubling = false;
                if (outcome == AdResult.Completed && App.Profile.Progress.TryDoubleCoins(result))
                {
                    if (current) CoinsText.text = $"+{UiFormat.Number(result.Coins * 2)} coins";
                    App.Feel?.PlayCoins(result.Coins, (RectTransform)DoubleButton.transform); // the doubled half
                    return;
                }
                if (!current) return;
                DoubleButton.interactable = false;
                DoubleButton.GetComponentInChildren<TMP_Text>().text = "Ad not available";
            });
        }

        /// <summary>Leaves once per result: a second tap (or Back) while an interstitial is on its way is ignored.</summary>
        private void Leave(Action next)
        {
            if (_leaving) return;
            _leaving = true;
            switch (App.Flow.OnResultsExit())
            {
                case AfterResults.StarterPackPopup:
                    App.StarterPopup.Offer(next);
                    break;
                case AfterResults.Interstitial:
                    bool ready = App.Ads.IsInterstitialReady;
                    App.Ads.ShowInterstitial(AdPlacements.ResultsExit, () =>
                    {
                        if (ready)
                        {
                            App.Analytics.Log(AnalyticsEvents.AdShown, (AnalyticsEvents.Placement, AdPlacements.ResultsExit));
                            App.Profile.Ads.OnInterstitialShown();
                            App.Profile.Save();
                        }
                        next();
                    });
                    break;
                default:
                    next();
                    break;
            }
        }
    }
}
