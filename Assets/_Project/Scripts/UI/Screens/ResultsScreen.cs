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
        private TMP_Text _score;
        private TMP_Text _newBest;

        public override bool IsPopup => false;
        public TMP_Text CoinsText { get; private set; }
        public Button DoubleButton { get; private set; }
        public Button PlayAgainButton { get; private set; }
        public Button HomeButton { get; private set; }

        protected override void Build()
        {
            var top = new Vector2(0.5f, 1f);
            UiFactory.At(UiFactory.Text(Content, "Title", "GAME OVER", UiTheme.TitleSize), top, new Vector2(0, -260), new Vector2(1000, 150));
            _score = UiFactory.At(UiFactory.Text(Content, "Score", "0", 170), top, new Vector2(0, -480), new Vector2(1000, 220));
            _newBest = UiFactory.At(UiFactory.Text(Content, "NewBest", "NEW BEST!", UiTheme.BodySize), top, new Vector2(0, -640), new Vector2(1000, 90));
            _newBest.color = UiTheme.Gold;
            CoinsText = UiFactory.At(UiFactory.Text(Content, "Coins", "+0 coins", UiTheme.BodySize), top, new Vector2(0, -780), new Vector2(1000, 90));
            CoinsText.color = UiTheme.Gold;

            var center = new Vector2(0.5f, 0.5f);
            DoubleButton = UiFactory.At(UiFactory.Button(Content, "Double", "2X COINS", DoubleCoins, UiTheme.Positive), center, new Vector2(0, -60), new Vector2(640, 160));
            PlayAgainButton = UiFactory.At(UiFactory.Button(Content, "PlayAgain", "PLAY AGAIN", () => Leave(App.PlayAgain)), center, new Vector2(0, -280), new Vector2(640, 170));
            HomeButton = UiFactory.At(UiFactory.Button(Content, "Home", "HOME", () => Leave(App.GoHome), UiTheme.PanelLight), center, new Vector2(0, -480), new Vector2(640, 140));
        }

        public void Show(GameResult result)
        {
            _result = result;
            _score.text = UiFormat.Number(result.Score);
            _newBest.gameObject.SetActive(result.NewBest);
            CoinsText.text = $"+{UiFormat.Number(result.Coins)} coins";
            DoubleButton.interactable = result.Coins > 0;
            DoubleButton.GetComponentInChildren<TMP_Text>().text = "2X COINS";
        }

        public override bool OnBack()
        {
            Leave(App.GoHome);
            return true;
        }

        private void DoubleCoins()
        {
            if (_result == null || _result.Doubled || _result.Coins <= 0) return;
            App.Ads.ShowRewarded(AdPlacements.DoubleCoins, outcome =>
            {
                if (outcome == AdResult.Completed && App.Profile.Progress.TryDoubleCoins(_result))
                {
                    CoinsText.text = $"+{UiFormat.Number(_result.Coins * 2)} coins";
                    DoubleButton.interactable = false;
                    return;
                }
                DoubleButton.interactable = false;
                DoubleButton.GetComponentInChildren<TMP_Text>().text = "Ad not available";
            });
        }

        private void Leave(Action next)
        {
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
