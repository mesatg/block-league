using System.Collections.Generic;
using BlockLeague.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlockLeague.UI
{
    public enum ShopTab
    {
        Blocks,
        Fields,
        Coins,
    }

    /// <summary>
    /// Shop (spec §4.2–4.3, §5): cosmetics for coins on two tabs, real-money products on the Coins tab.
    /// Not owned → Buy (confirm if affordable, else jump to coin packs with the shortfall); owned → Equip.
    /// </summary>
    public sealed class ShopScreen : UiScreen
    {
        private const float RowHeight = 140f;
        private const float ItemRowScale = 1.5f;
        /// <summary>Width of a product row's text column: it ends at x=640, before the Buy button (starts at 650).</summary>
        private const float TextWidth = 420f;
        private const float RowGap = 24f;

        private readonly Dictionary<string, Button> _itemButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, Button> _productButtons = new Dictionary<string, Button>();
        private readonly HashSet<string> _cards = new HashSet<string>();
        private readonly Dictionary<string, RectTransform> _previews = new Dictionary<string, RectTransform>();
        private readonly Dictionary<ShopTab, Button> _tabButtons = new Dictionary<ShopTab, Button>();
        private readonly Dictionary<ShopTab, TMP_Text> _tabLabels = new Dictionary<ShopTab, TMP_Text>();
        private readonly Dictionary<ShopTab, Image> _tabRings = new Dictionary<ShopTab, Image>();
        private RectTransform _list;
        private TMP_Text _coins;
        private TMP_Text _starterTimer;
        private bool _purchasing;
        private bool _watching;

        public override bool IsPopup => false;
        public ShopTab Tab { get; private set; }
        public string HighlightedPackId { get; private set; }
        public TMP_Text ShortfallText { get; private set; }
        public Button WatchAdButton { get; private set; }

        /// <summary>The coin counter at the top right (coin flies land in it).</summary>
        public RectTransform CoinPill { get; private set; }
        public TMP_Text WatchAdInfo { get; private set; }
        public Button RestoreButton { get; private set; }

        public Button ItemButton(string id) => _itemButtons[id];
        public Button ProductButton(string productId) => _productButtons[productId];
        public bool HasCard(string id) => _cards.Contains(id);

        /// <summary>The art preview on a cosmetic's card (five sport blocks, or the pitch).</summary>
        public RectTransform Preview(string id) => _previews[id];

        protected override void Build()
        {
            var top = new Vector2(0.5f, 1f);
            UiFactory.At(UiFactory.Button(Content, "Back", "< BACK", () => App.LeaveShop(), ButtonColor.Blue), new Vector2(0f, 1f), new Vector2(190, -100), new Vector2(300, 110));
            UiFactory.At(UiFactory.Text(Content, "Title", "SHOP", UiTheme.TitleSize, title: true), top, new Vector2(10, -100), new Vector2(360, 130));
            var pill = UiFactory.CoinPill(Content, "CoinPill", out _coins);
            UiFactory.At(pill, new Vector2(1f, 1f), new Vector2(-210, -100), new Vector2(340, 90));
            pill.raycastTarget = false;
            CoinPill = pill.rectTransform;

            float x = -340;
            foreach (ShopTab tab in new[] { ShopTab.Blocks, ShopTab.Fields, ShopTab.Coins })
            {
                var t = tab;
                var tabPill = UiFactory.Pill(Content, $"Tab{tab}", Color.white);
                UiFactory.At(tabPill, top, new Vector2(x, -250), new Vector2(320, 100));
                var button = tabPill.gameObject.AddComponent<Button>();
                button.targetGraphic = tabPill;
                UiFactory.Feelable(button.gameObject);
                button.onClick.AddListener(() => Open(t));
                var label = UiFactory.Text(tabPill.transform, "Label", tab.ToString().ToUpperInvariant(), UiTheme.BodySize - 8, title: true);
                label.enableWordWrapping = false;
                UiFactory.Stretch((RectTransform)label.transform);
                var ring = UiFactory.Ring(tabPill, ButtonColor.Gold, 6f);
                ring.gameObject.SetActive(false);
                _tabButtons[tab] = button;
                _tabLabels[tab] = label;
                _tabRings[tab] = ring;
                x += 340;
            }

            ShortfallText = UiFactory.At(UiFactory.Text(Content, "Shortfall", string.Empty, UiTheme.SmallSize), top, new Vector2(0, -360), new Vector2(1000, 70));
            ShortfallText.color = UiTheme.Accent;

            _list = UiFactory.Group(Content, "List");
            UiFactory.Anchor(_list, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(40, 40), new Vector2(-40, -410));

            App.Profile.Wallet.Changed += _ => { if (isActiveAndEnabled) _coins.text = UiFormat.Number(App.Profile.Wallet.Coins); };
        }

        public override void OnShow() => Open(Tab, keepShortfall: false);

        public void Open(ShopTab tab) => Open(tab, keepShortfall: false);

        /// <summary>Coins tab with "You need N more coins" and the smallest pack that covers it highlighted.</summary>
        public void OpenWithShortfall(int shortfall)
        {
            ShowShortfall(shortfall);
            Open(ShopTab.Coins, keepShortfall: true);
        }

        public override bool OnBack()
        {
            App.LeaveShop();
            return true;
        }

        private void ShowShortfall(int shortfall)
        {
            ShortfallText.text = $"You need {UiFormat.Number(shortfall)} more coins";
            HighlightedPackId = CoinPacks.SmallestCovering(shortfall);
        }

        private void Open(ShopTab tab, bool keepShortfall)
        {
            Tab = tab;
            if (!keepShortfall)
            {
                ShortfallText.text = string.Empty;
                HighlightedPackId = null;
            }
            foreach (var pair in _tabButtons) // the open tab gets a gold ring and gold text
            {
                bool open = pair.Key == tab;
                _tabRings[pair.Key].gameObject.SetActive(open);
                _tabLabels[pair.Key].color = open ? UiTheme.Gold : UiTheme.Text;
            }
            _coins.text = UiFormat.Number(App.Profile.Wallet.Coins);
            Rebuild();
        }

        private void Update()
        {
            if (_starterTimer != null && App.Profile.Offers.StarterPackAvailable)
                _starterTimer.text = "Ends in " + UiFormat.Countdown(App.Profile.Offers.StarterTimeLeft);
        }

        private void Rebuild()
        {
            foreach (Transform child in _list) Destroy(child.gameObject);
            _itemButtons.Clear();
            _productButtons.Clear();
            _cards.Clear();
            _previews.Clear();
            _starterTimer = null;
            WatchAdButton = null;
            WatchAdInfo = null;
            RestoreButton = null;

            int row = 0;
            if (Tab == ShopTab.Coins) BuildCoinsTab(ref row);
            else
            {
                var category = Tab == ShopTab.Blocks ? CosmeticCategory.Blocks : CosmeticCategory.Fields;
                foreach (var item in CosmeticCatalog.All)
                    if (item.Category == category) BuildItemRow(item, row++);
            }
        }

        // ---- cosmetics ----

        private void BuildItemRow(CosmeticItem item, int row)
        {
            var card = Row(item.Id, row, ItemRowScale);
            var preview = CosmeticPreview.Build(card, item, UiTheme.Art, App.Game.SportColors);
            UiFactory.At(preview, new Vector2(0f, 0.5f), new Vector2(30 + CosmeticPreview.SizeOf(item).x / 2f, 0));
            _previews[item.Id] = preview;

            float nameLeft = 60 + CosmeticPreview.SizeOf(item).x; // 30 px gap after the preview
            const float nameRight = 650f;                          // 20 px before the button
            UiFactory.At(UiFactory.Text(card, "Name", item.DisplayName, 44, TextAlignmentOptions.Left, title: true),
                new Vector2(0f, 0.5f), new Vector2((nameLeft + nameRight) / 2f, 0), new Vector2(nameRight - nameLeft, 110));

            var button = UiFactory.At(UiFactory.Button(card, "Action", string.Empty, () => OnItem(item)),
                new Vector2(1f, 0.5f), new Vector2(-190, 0), new Vector2(320, 130));
            var label = button.GetComponentInChildren<TMP_Text>();
            label.SetSize(44);
            switch (App.Profile.Shop.ButtonFor(item.Id))
            {
                case ShopButton.Buy:
                    label.text = $"BUY {UiFormat.Number(item.Price)}";
                    UiFactory.Recolor(button, ButtonColor.Gold);
                    UiFactory.ButtonIcon(button, "coin", 56f);
                    break;
                case ShopButton.Equip:
                    label.text = "EQUIP";
                    UiFactory.Recolor(button, ButtonColor.Blue);
                    break;
                default:
                    label.text = "EQUIPPED";
                    button.interactable = false;
                    UiFactory.Recolor(button, ButtonColor.Gray);
                    break;
            }
            _itemButtons[item.Id] = button;
        }

        private void OnItem(CosmeticItem item)
        {
            var profile = App.Profile;
            switch (profile.Shop.ButtonFor(item.Id))
            {
                case ShopButton.Buy:
                    var check = profile.Shop.CheckBuy(item.Id);
                    if (check.CanAfford)
                    {
                        App.Confirm.Ask($"Buy {item.DisplayName} for {UiFormat.Number(check.Price)} coins?", () =>
                        {
                            if (profile.Shop.ConfirmBuy(item.Id)) App.Analytics.Log(AnalyticsEvents.CosmeticPurchase, (AnalyticsEvents.ItemId, item.Id));
                            profile.Save();
                            Open(Tab);
                        });
                    }
                    else
                    {
                        ShowShortfall(check.Shortfall);
                        Open(ShopTab.Coins, keepShortfall: true);
                    }
                    break;
                case ShopButton.Equip:
                    profile.Inventory.Equip(item.Id);
                    profile.Save();
                    Open(Tab);
                    break;
            }
        }

        // ---- coins tab ----

        private void BuildCoinsTab(ref int row)
        {
            var profile = App.Profile;
            if (profile.Offers.StarterPackAvailable)
            {
                var card = ProductRow(IapRewards.StarterPackId, "STARTER PACK  -80%", "Remove Ads + 1,000 coins + Neon", row++, "gift", 1.45f, ButtonColor.Red);
                _starterTimer = UiFactory.At(UiFactory.Text(card, "Timer", string.Empty, 32, TextAlignmentOptions.Left),
                    new Vector2(0f, 0.5f), new Vector2(430, -62), new Vector2(TextWidth, 46));
                _starterTimer.color = UiTheme.Text;
                UiFactory.At(UiFactory.Text(card, "BestValue", "BEST VALUE", 32, title: true), new Vector2(1f, 1f), new Vector2(-190, -28), new Vector2(320, 44))
                    .color = UiTheme.Gold;
            }
            ProductRow(IapRewards.ChampionPackId, "CHAMPION PACK", "Remove Ads + 4,000 coins + 2 skins", row++, "crown");
            ProductRow(IapRewards.RemoveAdsId, "REMOVE ADS", "No more ads between games", row++, "ad");
            foreach (var pack in CoinPacks.All)
                ProductRow(pack.Id, $"{UiFormat.Number(pack.Coins)} COINS", string.Empty, row++, pack.Coins >= 2000 ? "coins" : "coin",
                    ring: pack.Id == HighlightedPackId ? ButtonColor.Gold : (ButtonColor?)null);

            var ad = Row("watch_ad", row++, 1f);
            UiFactory.At(UiFactory.Icon(ad, "Icon", "ad", 84f), new Vector2(0f, 0.5f), new Vector2(80, 0));
            UiFactory.At(UiFactory.Text(ad, "Name", "Watch ad: +25 coins", UiTheme.SmallSize, TextAlignmentOptions.Left), new Vector2(0f, 0.5f), new Vector2(430, 18), new Vector2(520, 60));
            WatchAdInfo = UiFactory.At(UiFactory.Text(ad, "Left", string.Empty, 32, TextAlignmentOptions.Left), new Vector2(0f, 0.5f), new Vector2(430, -36), new Vector2(520, 50));
            WatchAdInfo.color = UiTheme.Muted;
            WatchAdButton = UiFactory.At(UiFactory.Button(ad, "Watch", "WATCH", WatchAdForCoins, ButtonColor.Green), new Vector2(1f, 0.5f), new Vector2(-190, 0), new Vector2(320, 110));
            RefreshWatchAd();

            var restore = Row("restore", row++, 0.8f);
            RestoreButton = UiFactory.Button(restore, "Restore", "Restore Purchases", () => App.RestorePurchases(), ButtonColor.Blue);
            UiFactory.Stretch((RectTransform)RestoreButton.transform);
        }

        private RectTransform ProductRow(string productId, string title, string subtitle, int row, string icon,
            float heightScale = 1f, ButtonColor? ring = null)
        {
            var card = Row(productId, row, heightScale, ring);
            float textX = 330;
            if (icon != null)
            {
                UiFactory.At(UiFactory.Icon(card, "Icon", icon, icon == "gift" ? 110f : 90f), new Vector2(0f, 0.5f), new Vector2(80, 0));
                textX = 430;
            }
            UiFactory.At(UiFactory.Text(card, "Title", title, UiTheme.SmallSize, TextAlignmentOptions.Left, title: true),
                new Vector2(0f, 0.5f), new Vector2(textX, string.IsNullOrEmpty(subtitle) ? 0 : 26), new Vector2(TextWidth, 60));
            if (!string.IsNullOrEmpty(subtitle))
                UiFactory.At(UiFactory.Text(card, "Subtitle", subtitle, 30, TextAlignmentOptions.Left), new Vector2(0f, 0.5f), new Vector2(textX, -20), new Vector2(TextWidth, 56))
                    .color = UiTheme.Muted;

            bool owned = App.Profile.Iap.IsOwnedNonConsumable(productId);
            var button = UiFactory.At(UiFactory.Button(card, "Buy", owned ? "OWNED" : App.Iap.LocalizedPrice(productId), () => Purchase(productId), ButtonColor.Gold),
                new Vector2(1f, 0.5f), new Vector2(-190, heightScale > 1f ? -24 : 0), new Vector2(320, 110));
            button.interactable = !owned;
            if (owned) UiFactory.Recolor(button, ButtonColor.Gray);
            _productButtons[productId] = button;
            return card;
        }

        /// <summary>One store purchase at a time; the shop refreshes when the store answers.</summary>
        private void Purchase(string productId)
        {
            if (_purchasing) return;
            _purchasing = true;
            App.Purchase(productId, outcome =>
            {
                _purchasing = false;
                if (isActiveAndEnabled) Open(Tab, keepShortfall: outcome != PurchaseOutcome.Success);
            });
        }

        private void WatchAdForCoins()
        {
            if (_watching || !App.Profile.Ads.CanWatchForCoins || !App.Ads.IsRewardedReady) return;
            _watching = true;
            WatchAdButton.interactable = false;
            var from = (RectTransform)WatchAdButton.transform;
            App.Ads.ShowRewarded(AdPlacements.ShopCoins, result =>
            {
                _watching = false;
                App.LogRewardedResult(AdPlacements.ShopCoins, result);
                if (result == AdResult.Completed && App.Profile.Ads.CanWatchForCoins)
                {
                    int granted = App.Profile.Ads.GrantRewardedCoins(); // the grant never depends on the visual
                    App.Feel?.PlayCoins(granted, from);
                }
                RefreshWatchAd(failed: result != AdResult.Completed);
            });
        }

        private void RefreshWatchAd(bool failed = false)
        {
            if (WatchAdInfo == null || WatchAdButton == null) return; // another tab is showing now
            int left = App.Profile.Ads.RewardedCoinsLeftToday;
            bool available = App.Ads.IsRewardedReady && !failed;
            WatchAdInfo.text = available ? $"{left} left today" : "Ad not available";
            WatchAdButton.interactable = available && left > 0 && !_watching;
        }

        private RectTransform Row(string id, int row, float heightScale, ButtonColor? ring = null)
        {
            _cards.Add(id);
            float height = RowHeight * heightScale;
            var image = UiFactory.Card(_list, id);
            image.raycastTarget = false;
            var card = (RectTransform)image.transform;
            card.anchorMin = new Vector2(0f, 1f);
            card.anchorMax = new Vector2(1f, 1f);
            card.pivot = new Vector2(0.5f, 1f);
            card.sizeDelta = new Vector2(0f, height);
            card.anchoredPosition = new Vector2(0f, -RowOffset(row, heightScale));
            if (ring.HasValue) UiFactory.Ring(image, ring.Value);
            return card;
        }

        private float _lastBottom;

        /// <summary>Stacks rows top-down; rows can have different heights.</summary>
        private float RowOffset(int row, float heightScale)
        {
            if (row == 0) _lastBottom = 0f;
            float offset = _lastBottom + (row == 0 ? 0f : RowGap);
            _lastBottom = offset + RowHeight * heightScale;
            return offset;
        }
    }
}
