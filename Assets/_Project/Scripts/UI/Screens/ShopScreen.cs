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
        private const float RowGap = 14f;

        private readonly Dictionary<string, Button> _itemButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, Button> _productButtons = new Dictionary<string, Button>();
        private readonly HashSet<string> _cards = new HashSet<string>();
        private readonly Dictionary<ShopTab, Button> _tabButtons = new Dictionary<ShopTab, Button>();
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
        public TMP_Text WatchAdInfo { get; private set; }
        public Button RestoreButton { get; private set; }

        public Button ItemButton(string id) => _itemButtons[id];
        public Button ProductButton(string productId) => _productButtons[productId];
        public bool HasCard(string id) => _cards.Contains(id);

        protected override void Build()
        {
            var top = new Vector2(0.5f, 1f);
            UiFactory.At(UiFactory.Button(Content, "Back", "< BACK", () => App.LeaveShop(), ButtonColor.Blue), new Vector2(0f, 1f), new Vector2(190, -100), new Vector2(300, 110));
            UiFactory.At(UiFactory.Text(Content, "Title", "SHOP", UiTheme.TitleSize), top, new Vector2(0, -100), new Vector2(400, 130));
            _coins = UiFactory.At(UiFactory.Text(Content, "Coins", "0 coins", UiTheme.SmallSize, TextAlignmentOptions.Right), new Vector2(1f, 1f), new Vector2(-200, -100), new Vector2(340, 80));
            _coins.color = UiTheme.Gold;

            float x = -340;
            foreach (ShopTab tab in new[] { ShopTab.Blocks, ShopTab.Fields, ShopTab.Coins })
            {
                var t = tab;
                _tabButtons[tab] = UiFactory.At(UiFactory.Button(Content, $"Tab{tab}", tab.ToString().ToUpperInvariant(), () => Open(t), ButtonColor.Blue),
                    top, new Vector2(x, -250), new Vector2(320, 120));
                x += 340;
            }

            ShortfallText = UiFactory.At(UiFactory.Text(Content, "Shortfall", string.Empty, UiTheme.SmallSize), top, new Vector2(0, -360), new Vector2(1000, 70));
            ShortfallText.color = UiTheme.Accent;

            _list = UiFactory.Group(Content, "List");
            UiFactory.Anchor(_list, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(40, 40), new Vector2(-40, -410));

            App.Profile.Wallet.Changed += _ => { if (isActiveAndEnabled) _coins.text = $"{UiFormat.Number(App.Profile.Wallet.Coins)} coins"; };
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
            foreach (var pair in _tabButtons)
                UiFactory.Recolor(pair.Value, pair.Key == tab ? ButtonColor.Red : ButtonColor.Blue);
            _coins.text = $"{UiFormat.Number(App.Profile.Wallet.Coins)} coins";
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
            var card = Row(item.Id, row, 1.3f);
            Swatch(card, item);
            var name = UiFactory.At(UiFactory.Text(card, "Name", item.DisplayName, 46, TextAlignmentOptions.Left),
                new Vector2(0f, 0.5f), new Vector2(480, 0), new Vector2(280, 90));
            name.enableWordWrapping = false;

            var button = UiFactory.At(UiFactory.Button(card, "Action", string.Empty, () => OnItem(item)),
                new Vector2(1f, 0.5f), new Vector2(-180, 0), new Vector2(300, 130));
            var label = button.GetComponentInChildren<TMP_Text>();
            label.SetSize(44);
            switch (App.Profile.Shop.ButtonFor(item.Id))
            {
                case ShopButton.Buy:
                    label.text = $"BUY {UiFormat.Number(item.Price)}";
                    UiFactory.Recolor(button, ButtonColor.Gold);
                    break;
                case ShopButton.Equip:
                    label.text = "EQUIP";
                    UiFactory.Recolor(button, ButtonColor.Green);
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

        /// <summary>Placeholder preview until Plan 5's art: five sport colours (blocks) or the pitch colour (fields).</summary>
        private void Swatch(RectTransform card, CosmeticItem item)
        {
            if (item.Category == CosmeticCategory.Fields)
            {
                UiFactory.At(UiFactory.Panel(card, "Swatch", FieldColor(item.Id)), new Vector2(0f, 0.5f), new Vector2(150, 0), new Vector2(220, 140))
                    .GetComponent<Image>().raycastTarget = false;
                return;
            }
            var colors = App.Game.SportColors;
            for (int i = 0; i < colors.Count; i++)
            {
                var c = SkinTint(item.Id, colors[i]);
                UiFactory.At(UiFactory.Panel(card, $"Swatch{i}", c), new Vector2(0f, 0.5f), new Vector2(60 + i * 46, 0), new Vector2(40, 40))
                    .GetComponent<Image>().raycastTarget = false;
            }
        }

        private static Color SkinTint(string id, Color c)
        {
            switch (id)
            {
                case "blocks_neon": return Color.Lerp(c, Color.white, 0.35f);
                case "blocks_retro": return Color.Lerp(c, new Color(0.45f, 0.42f, 0.38f), 0.45f);
                case "blocks_gold": return Color.Lerp(c, UiTheme.Gold, 0.6f);
                default: return c;
            }
        }

        private static Color FieldColor(string id)
        {
            switch (id)
            {
                case "field_hardwood": return new Color32(0xB9, 0x7A, 0x45, 0xFF);
                case "field_clay": return new Color32(0xC8, 0x5A, 0x32, 0xFF);
                case "field_night": return new Color32(0x1D, 0x27, 0x4A, 0xFF);
                default: return new Color32(0x2F, 0x7D, 0x3A, 0xFF);
            }
        }

        // ---- coins tab ----

        private void BuildCoinsTab(ref int row)
        {
            var profile = App.Profile;
            if (profile.Offers.StarterPackAvailable)
            {
                var card = ProductRow(IapRewards.StarterPackId, "STARTER PACK  -80%", "Remove Ads + 1,000 coins + Neon", row++, UiTheme.Accent, 1.45f);
                _starterTimer = UiFactory.At(UiFactory.Text(card, "Timer", string.Empty, 32, TextAlignmentOptions.Left),
                    new Vector2(0f, 0.5f), new Vector2(330, -62), new Vector2(600, 46));
                _starterTimer.color = UiTheme.Text;
                UiFactory.At(UiFactory.Text(card, "BestValue", "BEST VALUE", 32), new Vector2(1f, 1f), new Vector2(-190, -28), new Vector2(320, 44))
                    .color = UiTheme.Gold;
            }
            ProductRow(IapRewards.ChampionPackId, "CHAMPION PACK", "Remove Ads + 4,000 coins + 2 skins", row++, UiTheme.Panel);
            ProductRow(IapRewards.RemoveAdsId, "REMOVE ADS", "No more ads between games", row++, UiTheme.Panel);
            foreach (var pack in CoinPacks.All)
                ProductRow(pack.Id, $"{UiFormat.Number(pack.Coins)} COINS", string.Empty, row++, pack.Id == HighlightedPackId ? UiTheme.Gold : UiTheme.Panel);

            var ad = Row("watch_ad", row++, 1f);
            UiFactory.At(UiFactory.Text(ad, "Name", "Watch ad: +25 coins", UiTheme.SmallSize, TextAlignmentOptions.Left), new Vector2(0f, 0.5f), new Vector2(330, 18), new Vector2(600, 60));
            WatchAdInfo = UiFactory.At(UiFactory.Text(ad, "Left", string.Empty, 32, TextAlignmentOptions.Left), new Vector2(0f, 0.5f), new Vector2(330, -36), new Vector2(600, 50));
            WatchAdInfo.color = UiTheme.Muted;
            WatchAdButton = UiFactory.At(UiFactory.Button(ad, "Watch", "WATCH", WatchAdForCoins, ButtonColor.Green), new Vector2(1f, 0.5f), new Vector2(-190, 0), new Vector2(320, 110));
            RefreshWatchAd();

            var restore = Row("restore", row++, 0.8f);
            RestoreButton = UiFactory.Button(restore, "Restore", "Restore Purchases", () => App.RestorePurchases(), ButtonColor.Blue);
            UiFactory.Stretch((RectTransform)RestoreButton.transform);
        }

        private RectTransform ProductRow(string productId, string title, string subtitle, int row, Color color, float heightScale = 1f)
        {
            var card = Row(productId, row, heightScale, color);
            bool highlighted = color == UiTheme.Gold;
            var titleText = UiFactory.At(UiFactory.Text(card, "Title", title, UiTheme.SmallSize, TextAlignmentOptions.Left),
                new Vector2(0f, 0.5f), new Vector2(330, string.IsNullOrEmpty(subtitle) ? 0 : 26), new Vector2(600, 60));
            if (highlighted) titleText.color = UiTheme.Background;
            if (!string.IsNullOrEmpty(subtitle))
                UiFactory.At(UiFactory.Text(card, "Subtitle", subtitle, 30, TextAlignmentOptions.Left), new Vector2(0f, 0.5f), new Vector2(330, -20), new Vector2(600, 46))
                    .color = highlighted ? UiTheme.Background : UiTheme.Text;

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
            App.Ads.ShowRewarded(AdPlacements.ShopCoins, result =>
            {
                _watching = false;
                App.LogRewardedResult(AdPlacements.ShopCoins, result);
                if (result == AdResult.Completed && App.Profile.Ads.CanWatchForCoins) App.Profile.Ads.GrantRewardedCoins();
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

        private RectTransform Row(string id, int row, float heightScale, Color? color = null)
        {
            _cards.Add(id);
            float height = RowHeight * heightScale;
            var card = UiFactory.Panel(_list, id, color ?? UiTheme.Panel);
            card.GetComponent<Image>().raycastTarget = false;
            card.anchorMin = new Vector2(0f, 1f);
            card.anchorMax = new Vector2(1f, 1f);
            card.pivot = new Vector2(0.5f, 1f);
            card.sizeDelta = new Vector2(0f, height);
            card.anchoredPosition = new Vector2(0f, -RowOffset(row, heightScale));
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
