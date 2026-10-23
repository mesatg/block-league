using BlockLeague.Art;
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

        /// <summary>The coin counter at the top left (coin flies land in it).</summary>
        public RectTransform CoinPill { get; private set; }

        protected override void Build()
        {
            var top = new Vector2(0.5f, 1f);
            var pill = UiFactory.CoinPill(Content, "Coins", out _coins);
            UiFactory.At(pill, new Vector2(0f, 1f), new Vector2(210, -100));
            CoinPill = pill.rectTransform;
            CoinsButton = pill.gameObject.AddComponent<Button>();
            CoinsButton.targetGraphic = pill;
            UiFactory.Feelable(CoinsButton.gameObject);
            CoinsButton.onClick.AddListener(() => App.OpenShop(ShopTab.Coins));

            SettingsButton = UiFactory.At(UiFactory.IconButton(Content, "Settings", "gear", () => App.OpenSettings()),
                new Vector2(1f, 1f), new Vector2(-100, -100));

            // Logo: the 2x2 block mark over BLOCK (gold) and LEAGUE (white), each with a dark drop shadow.
            UiFactory.At(UiFactory.Image(Content, "LogoMark", UiTheme.Art != null ? UiTheme.Art.Get(ArtKeys.LogoMark) : null, Color.white),
                top, new Vector2(0, -400), new Vector2(300, 300)).raycastTarget = false;
            Word("Block", "BLOCK", -640, UiTheme.Gold);
            Word("League", "LEAGUE", -790, UiTheme.Text);

            _best = UiFactory.IconText(Content, "Best", "crown", "BEST 0", UiTheme.BodySize, UiTheme.Gold, 72);
            UiFactory.At(_best.transform.parent, top, new Vector2(0, -930));

            PlayButton = UiFactory.At(UiFactory.Button(Content, "Play", "PLAY", () => App.Play()),
                new Vector2(0.5f, 0.5f), new Vector2(0, -150), new Vector2(720, 220));
            _playLabel = PlayButton.GetComponentInChildren<TMP_Text>();
            _playLabel.SetSize(UiTheme.TitleSize);
            PlayButton.gameObject.AddComponent<Pulse>();

            var bottom = new Vector2(0.5f, 0f);
            ShopButton = UiFactory.At(UiFactory.Button(Content, "Shop", "SHOP", () => App.OpenShop(ShopTab.Blocks), ButtonColor.Blue), bottom, new Vector2(-230, 260), new Vector2(400, 160));
            DailyButton = UiFactory.At(UiFactory.Button(Content, "Daily", "DAILY", () => App.OpenDaily(), ButtonColor.Red), bottom, new Vector2(230, 260), new Vector2(400, 160));
            ShopDot = Dot(ShopButton.transform);
            DailyDot = Dot(DailyButton.transform);

            App.Profile.Wallet.Changed += _ => { if (isActiveAndEnabled) Refresh(); };
        }

        /// <summary>One line of the logo: a shadow copy under the coloured text.</summary>
        private void Word(string name, string text, float y, Color color)
        {
            var size = new Vector2(1000, 180);
            var shadow = UiFactory.At(UiFactory.Text(Content, name + "Shadow", text, 170, title: true), new Vector2(0.5f, 1f), new Vector2(0, y - 10), size);
            shadow.color = UiTheme.BackgroundDark;
            var word = UiFactory.At(UiFactory.Text(Content, name, text, 170, title: true), new Vector2(0.5f, 1f), new Vector2(0, y), size);
            word.color = color;
        }

        public override void OnShow()
        {
            Refresh();
            App.OnHomeShown();
        }

        public void Refresh()
        {
            var state = App.Profile.State;
            _coins.text = UiFormat.Number(state.Coins);
            _best.text = $"BEST {UiFormat.Number(state.BestScore)}";
            _playLabel.text = App.Flow.HomePlayResumes ? "CONTINUE" : "PLAY";
            DailyDot.SetActive(App.Profile.Daily.CanClaim);
            ShopDot.SetActive(App.Profile.Offers.StarterPackAvailable);
        }

        private static GameObject Dot(Transform button)
        {
            var dot = UiFactory.Image(button, "Dot", UiTheme.Art != null ? UiTheme.Art.Get(ArtKeys.Circle) : null, UiTheme.Accent);
            UiFactory.At(dot, new Vector2(1f, 1f), new Vector2(-10, -10), new Vector2(48, 48));
            dot.raycastTarget = false;
            return dot.gameObject;
        }
    }
}
