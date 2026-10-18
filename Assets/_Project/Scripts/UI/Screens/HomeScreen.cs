using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlockLeague.UI
{
    /// <summary>Home (spec §5): coins, settings, title, best score, PLAY/CONTINUE, Shop and Daily with red dots.</summary>
    public sealed class HomeScreen : UiScreen
    {
        private TMP_Text _best;
        private TMP_Text _coins;
        private TMP_Text _playLabel;

        public override bool IsPopup => false;
        public Button PlayButton { get; private set; }
        public Button SettingsButton { get; private set; }
        public Button CoinsButton { get; private set; }
        public Button ShopButton { get; private set; }
        public Button DailyButton { get; private set; }
        public GameObject ShopDot { get; private set; }
        public GameObject DailyDot { get; private set; }

        protected override void Build()
        {
            var top = new Vector2(0.5f, 1f);
            CoinsButton = UiFactory.At(UiFactory.Button(Content, "Coins", "0 coins", () => App.OpenShop(ShopTab.Coins), UiTheme.PanelLight),
                new Vector2(0f, 1f), new Vector2(230, -110), new Vector2(380, 110));
            _coins = CoinsButton.GetComponentInChildren<TMP_Text>();
            _coins.fontSize = UiTheme.SmallSize;

            SettingsButton = UiFactory.At(UiFactory.Button(Content, "Settings", "Settings", () => App.OpenSettings(), UiTheme.PanelLight),
                new Vector2(1f, 1f), new Vector2(-230, -110), new Vector2(380, 110));
            SettingsButton.GetComponentInChildren<TMP_Text>().fontSize = UiTheme.SmallSize;

            UiFactory.At(UiFactory.Text(Content, "Title", "BLOCK LEAGUE", UiTheme.TitleSize), top, new Vector2(0, -480), new Vector2(1000, 160));
            UiFactory.At(UiFactory.Text(Content, "Subtitle", "SPORTS PUZZLE", UiTheme.SmallSize), top, new Vector2(0, -580), new Vector2(1000, 70))
                .color = UiTheme.Muted;
            _best = UiFactory.At(UiFactory.Text(Content, "Best", "BEST 0", UiTheme.BodySize), top, new Vector2(0, -720), new Vector2(1000, 90));
            _best.color = UiTheme.Gold;

            PlayButton = UiFactory.At(UiFactory.Button(Content, "Play", "PLAY", () => App.Play()),
                new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(720, 220));
            _playLabel = PlayButton.GetComponentInChildren<TMP_Text>();
            _playLabel.fontSize = UiTheme.TitleSize;
            PlayButton.gameObject.AddComponent<Pulse>();

            var bottom = new Vector2(0.5f, 0f);
            ShopButton = UiFactory.At(UiFactory.Button(Content, "Shop", "SHOP", () => App.OpenShop(ShopTab.Blocks), UiTheme.PanelLight), bottom, new Vector2(-230, 260), new Vector2(400, 160));
            DailyButton = UiFactory.At(UiFactory.Button(Content, "Daily", "DAILY", () => App.OpenDaily(), UiTheme.PanelLight), bottom, new Vector2(230, 260), new Vector2(400, 160));
            ShopDot = Dot(ShopButton.transform);
            DailyDot = Dot(DailyButton.transform);

            App.Profile.Wallet.Changed += _ => { if (isActiveAndEnabled) Refresh(); };
        }

        public override void OnShow()
        {
            Refresh();
            App.OnHomeShown();
        }

        public void Refresh()
        {
            var state = App.Profile.State;
            _coins.text = $"{UiFormat.Number(state.Coins)} coins";
            _best.text = $"BEST {UiFormat.Number(state.BestScore)}";
            _playLabel.text = App.Flow.HomePlayResumes ? "CONTINUE" : "PLAY";
            DailyDot.SetActive(App.Profile.Daily.CanClaim);
            ShopDot.SetActive(App.Profile.Offers.StarterPackAvailable);
        }

        private static GameObject Dot(Transform button)
        {
            var dot = UiFactory.Panel(button, "Dot", UiTheme.Accent);
            UiFactory.At(dot, new Vector2(1f, 1f), new Vector2(-14, -14), new Vector2(44, 44));
            dot.GetComponent<Image>().raycastTarget = false;
            return dot.gameObject;
        }
    }
}
