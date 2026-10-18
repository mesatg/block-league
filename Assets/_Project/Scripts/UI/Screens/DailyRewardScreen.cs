using BlockLeague.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlockLeague.UI
{
    /// <summary>Daily Reward popup (spec §4.1/§5): the 7-day streak with today's box highlighted.</summary>
    public sealed class DailyRewardScreen : UiScreen
    {
        private readonly Image[] _boxes = new Image[DailyRewardService.Rewards.Length];
        private readonly TMP_Text[] _states = new TMP_Text[DailyRewardService.Rewards.Length];
        private readonly Button[] _dayButtons = new Button[DailyRewardService.Rewards.Length];

        public override bool IsPopup => true;
        public Button ClaimButton { get; private set; }
        public Button CloseButton { get; private set; }

        /// <summary>Each day's box is tappable; tapping today's box claims just like CLAIM.</summary>
        public Button DayButton(int dayIndex) => _dayButtons[dayIndex];

        protected override void Build()
        {
            var panel = UiFactory.Panel(Content, "Panel", UiTheme.Panel);
            UiFactory.At(panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(960, 1380));
            var top = new Vector2(0.5f, 1f);
            UiFactory.At(UiFactory.Text(panel, "Title", "DAILY REWARD", UiTheme.TitleSize), top, new Vector2(0, -110), new Vector2(880, 140));

            for (int i = 0; i < _boxes.Length; i++)
            {
                // Days 1-4 on the first row, 5-7 on the second, day 7 wider.
                bool firstRow = i < 4;
                float width = i == 6 ? 420 : 200;
                // Row two is 200 + 200 + 420 wide with 20 gaps (860), centred: days 5 and 6 at -330/-110, day 7 at 220.
                float x = firstRow ? -330 + i * 220 : (i == 6 ? 220 : -330 + (i - 4) * 220);
                float y = firstRow ? -380 : -660;

                var box = UiFactory.Panel(panel, $"Day{i + 1}", UiTheme.PanelLight);
                UiFactory.At(box, top, new Vector2(x, y), new Vector2(width, 240));
                _boxes[i] = box.GetComponent<Image>();
                int day = i;
                _dayButtons[i] = box.gameObject.AddComponent<Button>();
                _dayButtons[i].targetGraphic = _boxes[i];
                _dayButtons[i].onClick.AddListener(() => { if (day == App.Profile.Daily.TodayIndex) Claim(); });

                UiFactory.At(UiFactory.Text(box, "Day", $"DAY {i + 1}", UiTheme.SmallSize), top, new Vector2(0, -40), new Vector2(width, 60));
                UiFactory.At(UiFactory.Text(box, "Amount", DailyRewardService.Rewards[i].ToString(), UiTheme.BodySize), new Vector2(0.5f, 0.5f), new Vector2(0, -5), new Vector2(width, 80))
                    .color = UiTheme.Gold;
                _states[i] = UiFactory.At(UiFactory.Text(box, "State", string.Empty, 32), new Vector2(0.5f, 0f), new Vector2(0, 36), new Vector2(width, 50));
            }

            ClaimButton = UiFactory.At(UiFactory.Button(panel, "Claim", "CLAIM", Claim), new Vector2(0.5f, 0f), new Vector2(0, 300), new Vector2(560, 170));
            CloseButton = UiFactory.At(UiFactory.Button(panel, "Close", "LATER", () => App.Router.Close(this), UiTheme.PanelLight),
                new Vector2(0.5f, 0f), new Vector2(0, 110), new Vector2(400, 110));
        }

        public override void OnShow()
        {
            var daily = App.Profile.Daily;
            int today = daily.TodayIndex;
            bool claimable = daily.CanClaim;

            for (int i = 0; i < _boxes.Length; i++)
            {
                bool done = i < today || (i == today && !claimable);
                _boxes[i].color = i == today ? UiTheme.Accent : UiTheme.PanelLight;
                _states[i].text = done ? "CLAIMED" : (i == today ? "TODAY" : string.Empty);
            }

            ClaimButton.interactable = claimable;
        }

        private void Claim()
        {
            var daily = App.Profile.Daily;
            if (!daily.CanClaim) return;

            bool first = daily.IsFirstClaimEver;
            int day = daily.TodayIndex + 1;
            daily.Claim();
            App.Analytics.Log(AnalyticsEvents.DailyRewardClaim, (AnalyticsEvents.Day, day));
            App.Router.Close(this);
            App.Home.Refresh();
            App.OnDailyClaimed(App.Flow.OnDailyClaimed(first));
        }
    }
}
