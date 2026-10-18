using System;
using System.Collections;
using System.IO;
using BlockLeague.Core;
using BlockLeague.Services;
using BlockLeague.UI;
using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BlockLeague.Game.Tests
{
    /// <summary>Clock the tests can move.</summary>
    public sealed class TestClock : IClock
    {
        public DateTime UtcNow { get; set; } = new DateTime(2026, 10, 18, 9, 0, 0, DateTimeKind.Utc);
        public DateTime LocalNow => UtcNow.AddHours(3);
        public void Advance(TimeSpan t) => UtcNow += t;
    }

    public class FlowPlayModeTests
    {
        private string _saveDir;
        private FakeAdsService _ads;
        private FakeIapService _iap;
        private FakeConsentService _consent;
        private TestClock _clock;
        private AppRoot _app;

        [SetUp]
        public void SetUp()
        {
            _saveDir = Path.Combine(Path.GetTempPath(), "bl-flow-" + Guid.NewGuid().ToString("N"));
            PlayerProfile.SaveDirectoryOverride = _saveDir;
            _ads = new FakeAdsService();
            _iap = new FakeIapService();
            _consent = new FakeConsentService();
            _clock = new TestClock();
            AppRoot.ServicesOverride = new AppServices { Ads = _ads, Iap = _iap, Consent = _consent, Clock = _clock };
            AppRoot.SkipSplash = true;
        }

        [TearDown]
        public void TearDown()
        {
            AppRoot.ServicesOverride = null;
            AppRoot.SkipSplash = false;
            PlayerProfile.SaveDirectoryOverride = null;
            Time.timeScale = 1f;
            if (Directory.Exists(_saveDir)) Directory.Delete(_saveDir, true);
        }

        private IEnumerator Launch()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = UnityEngine.Object.FindFirstObjectByType<AppRoot>();
            Assert.IsNotNull(_app, "Main scene must contain an AppRoot");
        }

        /// <summary>Writes a save as if the player had already played before this launch.</summary>
        private void SeedReturningPlayer(int gamesPlayed = 2, bool claimedToday = true)
        {
            var profile = new PlayerProfile(_clock);
            profile.State.Consent.Completed = true;
            profile.State.GamesPlayed = gamesPlayed;
            if (claimedToday) profile.Daily.Claim();
            profile.State.Coins = 0; // start every test from an empty wallet
            profile.Save();
        }

        private static string Label(UnityEngine.UI.Button b) => b.GetComponentInChildren<TMP_Text>().text;

        // ---- Task 4: launch, home, settings, back ----

        [UnityTest]
        public IEnumerator Launch_FirstEver_ConsentThenFirstGame()
        {
            yield return Launch();
            Assert.IsTrue(_app.Profile.State.Consent.Completed);
            Assert.IsNotNull(_app.Game.Session);
            Assert.IsTrue(_app.Game.Handle.IsTutorial);
            Assert.IsTrue(_app.Game.IsVisible);
        }

        [UnityTest]
        public IEnumerator Launch_Returning_ShowsHome()
        {
            SeedReturningPlayer();
            yield return Launch();
            Assert.AreSame(_app.Home, _app.Router.Current);
            Assert.IsFalse(_app.Game.IsVisible);
            Assert.AreEqual("PLAY", Label(_app.Home.PlayButton));
        }

        [UnityTest]
        public IEnumerator Home_WithActiveGame_PlayResumes()
        {
            yield return Launch();
            Assert.IsTrue(_app.Game.TryPlaceFromTray(0, new CellPos(6, 0)));
            var board = _app.Game.Session.Board.ToArray();
            int score = _app.Game.Session.Score;

            yield return Launch();
            Assert.AreSame(_app.Home, _app.Router.Current);
            Assert.AreEqual("CONTINUE", Label(_app.Home.PlayButton));

            _app.Home.PlayButton.onClick.Invoke();
            yield return null;
            CollectionAssert.AreEqual(board, _app.Game.Session.Board.ToArray());
            Assert.AreEqual(score, _app.Game.Session.Score);
            Assert.IsTrue(_app.Game.IsVisible);
        }

        [UnityTest]
        public IEnumerator Settings_ToggleSaved()
        {
            SeedReturningPlayer();
            yield return Launch();
            _app.Home.SettingsButton.onClick.Invoke();
            Assert.AreSame(_app.Settings, _app.Router.TopPopup);

            _app.Settings.MusicButton.onClick.Invoke();
            Assert.AreEqual("Music: OFF", Label(_app.Settings.MusicButton));
            Assert.IsFalse(new PlayerProfile(_clock).State.Settings.Music);
        }

        [UnityTest]
        public IEnumerator Back_ClosesTopmostThenHome()
        {
            SeedReturningPlayer();
            yield return Launch();
            _app.Home.SettingsButton.onClick.Invoke();

            Assert.IsTrue(_app.Router.Back());
            Assert.IsNull(_app.Router.TopPopup);
            Assert.AreSame(_app.Home, _app.Router.Current);
        }

        [UnityTest]
        public IEnumerator Back_OnHome_DoesNothing()
        {
            SeedReturningPlayer();
            yield return Launch();
            Assert.IsFalse(_app.Router.Back());
            Assert.AreSame(_app.Home, _app.Router.Current);
        }

        // ---- Task 5: daily reward and the locked PLAY guide ----

        /// <summary>The top-most UI element under the centre of a RectTransform, as a real tap would hit it.</summary>
        private static GameObject TopHitAt(RectTransform target)
        {
            Canvas.ForceUpdateCanvases();
            var point = RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(target.rect.center));
            var results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, results);
            return results.Count > 0 ? results[0].gameObject : null;
        }

        [UnityTest]
        public IEnumerator Daily_AutoOpensWhenClaimable()
        {
            SeedReturningPlayer(claimedToday: false);
            yield return Launch();
            Assert.AreSame(_app.Daily, _app.Router.TopPopup);
        }

        [UnityTest]
        public IEnumerator Daily_Claim_AddsCoinsAndCloses()
        {
            SeedReturningPlayer(claimedToday: false);
            yield return Launch();
            _app.Daily.ClaimButton.onClick.Invoke();

            Assert.AreEqual(20, _app.Profile.State.Coins);
            Assert.IsNull(_app.Router.TopPopup);
            Assert.IsFalse(_app.Home.DailyDot.activeSelf);
        }

        [UnityTest]
        public IEnumerator LockedGuide_AfterFirstClaim()
        {
            SeedReturningPlayer(claimedToday: false);
            yield return Launch();
            _app.Daily.ClaimButton.onClick.Invoke();
            Assert.IsTrue(_app.Overlay.IsLocked);
        }

        [UnityTest]
        public IEnumerator LockedGuide_BlocksEverythingButPlay()
        {
            SeedReturningPlayer(claimedToday: false);
            yield return Launch();
            _app.Daily.ClaimButton.onClick.Invoke();
            yield return null;

            Assert.AreNotEqual(_app.Home.ShopButton.gameObject, TopHitAt((RectTransform)_app.Home.ShopButton.transform));
            Assert.AreNotEqual(_app.Home.SettingsButton.gameObject, TopHitAt((RectTransform)_app.Home.SettingsButton.transform));
            Assert.AreNotEqual(_app.Home.CoinsButton.gameObject, TopHitAt((RectTransform)_app.Home.CoinsButton.transform));
            Assert.AreEqual(_app.Home.PlayButton.gameObject, TopHitAt((RectTransform)_app.Home.PlayButton.transform));

            Assert.IsTrue(_app.Router.Back(), "back is swallowed");
            Assert.IsTrue(_app.Overlay.IsLocked);
            Assert.AreSame(_app.Home, _app.Router.Current);
        }

        [UnityTest]
        public IEnumerator LockedGuide_PlayUnlocksAndStartsGame()
        {
            SeedReturningPlayer(claimedToday: false);
            yield return Launch();
            _app.Daily.ClaimButton.onClick.Invoke();

            _app.Home.PlayButton.onClick.Invoke();
            yield return null;

            Assert.IsFalse(_app.Overlay.IsLocked);
            Assert.IsTrue(_app.Game.IsVisible);
        }

        [UnityTest]
        public IEnumerator SecondDay_PulseInsteadOfLock()
        {
            SeedReturningPlayer(claimedToday: true); // first claim happened yesterday
            _clock.Advance(TimeSpan.FromDays(1));
            yield return Launch();
            Assert.AreSame(_app.Daily, _app.Router.TopPopup);

            _app.Daily.ClaimButton.onClick.Invoke();

            Assert.AreEqual(30, _app.Profile.State.Coins, "day 2 pays 30");
            Assert.IsFalse(_app.Overlay.IsLocked);
            Assert.IsTrue(_app.Home.PlayButton.GetComponent<Pulse>().IsPlaying);
        }

        // ---- Task 6: shop ----

        private IEnumerator OpenShopAsReturningPlayer(ShopTab tab, int coins = 0)
        {
            SeedReturningPlayer();
            yield return Launch();
            if (coins > 0) _app.Profile.Wallet.Add(coins);
            _app.OpenShop(tab);
        }

        [UnityTest]
        public IEnumerator Home_CoinsChip_OpensShopCoinsTab()
        {
            SeedReturningPlayer();
            yield return Launch();
            _app.Home.CoinsButton.onClick.Invoke();
            Assert.AreSame(_app.Shop, _app.Router.Current);
            Assert.AreEqual(ShopTab.Coins, _app.Shop.Tab);
        }

        [UnityTest]
        public IEnumerator Shop_NotOwned_ShowsBuyPrice()
        {
            yield return OpenShopAsReturningPlayer(ShopTab.Blocks);
            Assert.AreEqual("BUY 1,500", Label(_app.Shop.ItemButton("blocks_neon")));
            Assert.AreEqual("EQUIPPED", Label(_app.Shop.ItemButton("blocks_classic")));
            Assert.IsFalse(_app.Shop.ItemButton("blocks_classic").interactable);
        }

        [UnityTest]
        public IEnumerator Shop_Affordable_ConfirmThenEquipped()
        {
            yield return OpenShopAsReturningPlayer(ShopTab.Blocks, coins: 2000);
            _app.Shop.ItemButton("blocks_neon").onClick.Invoke();

            Assert.AreSame(_app.Confirm, _app.Router.TopPopup);
            StringAssert.Contains("Buy Neon for 1,500 coins?", _app.Confirm.Question.text);
            _app.Confirm.YesButton.onClick.Invoke();

            Assert.AreEqual(500, _app.Profile.State.Coins);
            Assert.AreEqual("blocks_neon", _app.Profile.State.EquippedBlocks);
            Assert.AreEqual("EQUIPPED", Label(_app.Shop.ItemButton("blocks_neon")));
            Assert.AreEqual("EQUIP", Label(_app.Shop.ItemButton("blocks_classic")));
        }

        [UnityTest]
        public IEnumerator Shop_ConfirmNo_NothingChanges()
        {
            yield return OpenShopAsReturningPlayer(ShopTab.Blocks, coins: 2000);
            _app.Shop.ItemButton("blocks_neon").onClick.Invoke();
            _app.Confirm.NoButton.onClick.Invoke();

            Assert.AreEqual(2000, _app.Profile.State.Coins);
            Assert.IsFalse(_app.Profile.Inventory.Owns("blocks_neon"));
            Assert.IsNull(_app.Router.TopPopup);
        }

        [UnityTest]
        public IEnumerator Shop_Short_SwitchesToCoinsWithShortfall()
        {
            yield return OpenShopAsReturningPlayer(ShopTab.Blocks, coins: 800);
            _app.Shop.ItemButton("blocks_neon").onClick.Invoke();

            Assert.AreEqual(ShopTab.Coins, _app.Shop.Tab);
            StringAssert.Contains("700", _app.Shop.ShortfallText.text);
            Assert.AreEqual("coins_1500", _app.Shop.HighlightedPackId);
            Assert.IsNull(_app.Router.TopPopup, "no confirmation when the player cannot afford it");
        }

        [UnityTest]
        public IEnumerator Shop_OwnedItem_EquipButton()
        {
            yield return OpenShopAsReturningPlayer(ShopTab.Fields);
            _app.Profile.Inventory.Grant("field_clay");
            _app.Shop.Open(ShopTab.Fields);

            Assert.AreEqual("EQUIP", Label(_app.Shop.ItemButton("field_clay")));
            _app.Shop.ItemButton("field_clay").onClick.Invoke();
            Assert.AreEqual("field_clay", _app.Profile.State.EquippedField);
            Assert.AreEqual("field_clay", new PlayerProfile(_clock).State.EquippedField, "equip is saved");
        }

        [UnityTest]
        public IEnumerator IapPurchase_Success_GrantsCoins()
        {
            yield return OpenShopAsReturningPlayer(ShopTab.Coins);
            Assert.AreEqual("$0.99", Label(_app.Shop.ProductButton("coins_500")));
            _app.Shop.ProductButton("coins_500").onClick.Invoke();
            Assert.AreEqual(500, _app.Profile.State.Coins);
        }

        [UnityTest]
        public IEnumerator IapPurchase_Cancelled_GrantsNothing()
        {
            yield return OpenShopAsReturningPlayer(ShopTab.Coins);
            _iap.NextOutcome = PurchaseOutcome.Cancelled;
            _app.Shop.ProductButton("coins_5000").onClick.Invoke();
            Assert.AreEqual(0, _app.Profile.State.Coins);
            Assert.AreSame(_app.Shop, _app.Router.Current);
            Assert.IsTrue(_app.Shop.ProductButton("coins_5000").interactable);
        }

        [UnityTest]
        public IEnumerator StarterCard_HiddenAfterPurchase()
        {
            yield return OpenShopAsReturningPlayer(ShopTab.Coins);
            Assert.IsTrue(_app.Shop.HasCard("starter_pack"));
            _app.Shop.ProductButton("starter_pack").onClick.Invoke();

            Assert.IsFalse(_app.Shop.HasCard("starter_pack"));
            Assert.IsTrue(_app.Profile.State.RemoveAds);
            Assert.AreEqual("OWNED", Label(_app.Shop.ProductButton("remove_ads")));
        }

        [UnityTest]
        public IEnumerator WatchAdForCoins_AddsAndCountsDown()
        {
            yield return OpenShopAsReturningPlayer(ShopTab.Coins);
            _app.Shop.WatchAdButton.onClick.Invoke();
            Assert.AreEqual(25, _app.Profile.State.Coins);
            StringAssert.Contains("4 left today", _app.Shop.WatchAdInfo.text);
        }

        [UnityTest]
        public IEnumerator Restore_GrantsOwnedEntitlements()
        {
            yield return OpenShopAsReturningPlayer(ShopTab.Coins);
            _iap.Owned.Add("remove_ads");
            _app.Shop.RestoreButton.onClick.Invoke();
            Assert.IsTrue(_app.Profile.State.RemoveAds);
            Assert.AreEqual(0, _app.Profile.State.Coins);
        }
    }
}
