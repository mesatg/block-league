using System;
using System.Collections;
using System.IO;
using BlockLeague.Art;
using BlockLeague.Core;
using BlockLeague.Services;
using BlockLeague.UI;
using System.Collections.Generic;
using System.Linq;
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
        private FakeAnalyticsService _analytics;
        private FakeHapticsService _haptics;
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
            _analytics = new FakeAnalyticsService();
            _haptics = new FakeHapticsService();
            _clock = new TestClock();
            AppRoot.ServicesOverride = new AppServices { Ads = _ads, Iap = _iap, Consent = _consent, Analytics = _analytics, Haptics = _haptics, Clock = _clock };
            AppRoot.SkipSplash = true;
        }

        [TearDown]
        public void TearDown()
        {
            AppRoot.ServicesOverride = null;
            AppRoot.SkipSplash = false;
            AppRoot.ConsentTimeoutSeconds = 10f;
            PlayerProfile.SaveDirectoryOverride = null;
            Time.timeScale = 1f;
            if (File.Exists(_saveDir)) File.Delete(_saveDir);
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
        public IEnumerator Daily_TapTodayBox_Claims()
        {
            SeedReturningPlayer(claimedToday: false);
            yield return Launch();
            _app.Daily.DayButton(1).onClick.Invoke(); // not today: nothing happens
            Assert.AreEqual(0, _app.Profile.State.Coins);
            Assert.AreSame(_app.Daily, _app.Router.TopPopup);

            _app.Daily.DayButton(0).onClick.Invoke();
            Assert.AreEqual(20, _app.Profile.State.Coins);
            Assert.IsNull(_app.Router.TopPopup);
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
        public IEnumerator WatchAdForCoins_StillGrants_WhenNoFeelPlayer()
        {
            yield return OpenShopAsReturningPlayer(ShopTab.Coins);
            typeof(AppRoot).GetField("<Feel>k__BackingField", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(_app, null);
            Assert.IsNull(_app.Feel);
            _app.Shop.WatchAdButton.onClick.Invoke();
            Assert.AreEqual(25, _app.Profile.State.Coins, "the grant never depends on the visual");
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

        // ---- Task 7: HUD, pause, revive, results, starter popup ----

        /// <summary>Plays first-fit moves until the revive offer appears.</summary>
        private void PlayUntilReviveOffer()
        {
            var game = _app.Game;
            for (int move = 0; move < 5000 && game.Session.State == SessionState.Playing; move++)
            {
                var s = game.Session;
                int slot = Enumerable.Range(0, 3).First(i => s.Tray[i].HasValue && s.Board.CanPlaceAnywhere(s.Tray[i].Value.Shape));
                Assert.IsTrue(game.TryPlaceFromTray(slot, s.Board.ValidOrigins(s.Tray[slot].Value.Shape).First()));
            }
            Assert.AreEqual(SessionState.AwaitingRevive, game.Session.State);
            Assert.AreSame(_app.Revive, _app.Router.TopPopup);
        }

        private void PlayUntilResults()
        {
            PlayUntilReviveOffer();
            _app.Revive.NoThanksButton.onClick.Invoke();
            Assert.AreSame(_app.Results, _app.Router.Current);
        }

        [UnityTest]
        public IEnumerator Back_InGame_OpensPause()
        {
            yield return Launch();
            Assert.AreSame(_app.Hud, _app.Router.Current);
            Assert.IsTrue(_app.Router.Back());
            Assert.AreSame(_app.Pause, _app.Router.TopPopup);
        }

        [UnityTest]
        public IEnumerator Hud_ShowsScoreAfterMove()
        {
            yield return Launch();
            _app.Game.TryPlaceFromTray(0, new CellPos(6, 0));
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(UiFormat.Number(_app.Game.Session.Score), _app.Hud.ScoreText.text);
        }

        [UnityTest]
        public IEnumerator Pause_Home_KeepsGameForContinue()
        {
            yield return Launch();
            _app.Game.TryPlaceFromTray(0, new CellPos(6, 0));
            _app.Hud.PauseButton.onClick.Invoke();
            _app.Pause.HomeButton.onClick.Invoke();

            Assert.AreSame(_app.Home, _app.Router.Current);
            Assert.IsFalse(_app.Game.IsVisible);
            Assert.AreEqual("CONTINUE", Label(_app.Home.PlayButton));
        }

        [UnityTest]
        public IEnumerator Pause_Restart_ConfirmStartsNewGame()
        {
            yield return Launch();
            _app.Game.TryPlaceFromTray(0, new CellPos(6, 0));
            _app.Hud.PauseButton.onClick.Invoke();
            _app.Pause.RestartButton.onClick.Invoke();
            Assert.AreSame(_app.Confirm, _app.Router.TopPopup);
            _app.Confirm.YesButton.onClick.Invoke();

            Assert.AreEqual(0, _app.Game.Session.MovesMade);
            Assert.AreSame(_app.Hud, _app.Router.Current);
            Assert.IsNull(_app.Router.TopPopup);
        }

        [UnityTest]
        public IEnumerator Revive_Watch_Completed_Resumes()
        {
            yield return Launch();
            PlayUntilReviveOffer();
            int filledBefore = _app.Game.Session.Board.FilledCount;
            _app.Revive.WatchButton.onClick.Invoke();

            var session = _app.Game.Session;
            Assert.IsTrue(session.AdReviveUsed);
            Assert.AreEqual(SessionState.Playing, session.State, "a revive always leaves room to play");
            Assert.Less(session.Board.FilledCount, filledBefore, "the board was opened up");
            Assert.AreNotSame(_app.Revive, _app.Router.TopPopup);

            // What the player sees must be the revived game, not the stuck one.
            for (int i = 0; i < 3; i++)
            {
                var view = _app.Game.trayView.Get(i);
                Assert.AreEqual(session.Tray[i].HasValue, view.gameObject.activeSelf, $"slot {i} visibility");
                if (session.Tray[i].HasValue) Assert.AreEqual(session.Tray[i].Value.ToString(), view.Piece.ToString(), $"slot {i} piece");
            }
            int shownFilled = 0;
            for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
                if (_app.Game.BoardView.GetCellSprite(new CellPos(x, y)) != _app.Game.Look.Cell) shownFilled++;
            Assert.AreEqual(session.Board.FilledCount, shownFilled, "board view shows the cleared lines");

            // And the player can actually move.
            int slot = Enumerable.Range(0, 3).First(k => session.Tray[k].HasValue && session.Board.CanPlaceAnywhere(session.Tray[k].Value.Shape));
            var drag = _app.Game.DragController;
            var shape = session.Tray[slot].Value.Shape;
            var origin = session.Board.ValidOrigins(shape).First();
            drag.BeginDrag(1, drag.ScreenPointForTraySlot(slot));
            drag.EndDrag(1, drag.ScreenPointForOrigin(shape, origin));
            Assert.IsFalse(session.Tray[slot].HasValue, "a dragged piece lands after the revive");
        }

        [UnityTest]
        public IEnumerator Revive_AdFails_DisablesAndCountdownStillDeclines()
        {
            yield return Launch();
            PlayUntilReviveOffer();
            _ads.NextResult = AdResult.Failed;
            _app.Revive.WatchButton.onClick.Invoke();

            Assert.IsFalse(_app.Revive.WatchButton.interactable);
            Assert.AreEqual("Ad not available", Label(_app.Revive.WatchButton));
            Assert.AreSame(_app.Revive, _app.Router.TopPopup);

            Time.timeScale = 10f;
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.AreSame(_app.Results, _app.Router.Current);
        }

        [UnityTest]
        public IEnumerator Revive_OffersAdAndCoinsTogether()
        {
            yield return Launch();
            PlayUntilReviveOffer();
            Assert.IsTrue(_app.Revive.WatchButton.gameObject.activeSelf);
            Assert.IsTrue(_app.Revive.CoinButton.gameObject.activeSelf);
            Assert.AreEqual("CONTINUE  100 coins", Label(_app.Revive.CoinButton));
        }

        [UnityTest]
        public IEnumerator Revive_Coins_Affordable_SpendsAndResumes()
        {
            yield return Launch();
            _app.Profile.Wallet.Add(150 - _app.Profile.Wallet.Coins);
            PlayUntilReviveOffer();
            _app.Revive.CoinButton.onClick.Invoke();

            var session = _app.Game.Session;
            Assert.AreEqual(50, _app.Profile.Wallet.Coins);
            Assert.AreEqual(1, session.CoinRevivesUsed);
            Assert.IsFalse(session.AdReviveUsed);
            Assert.AreEqual(SessionState.Playing, session.State);
            Assert.AreNotSame(_app.Revive, _app.Router.TopPopup);
            var revive = _analytics.Events.Last(e => e.name == AnalyticsEvents.Revive);
            Assert.AreEqual(AnalyticsEvents.ReviveByCoins, revive.p[AnalyticsEvents.Source]);
            Assert.AreEqual(100, revive.p[AnalyticsEvents.Cost]);
        }

        [UnityTest]
        public IEnumerator Revive_AfterAdRevive_OnlyCoinsWithNextPrice()
        {
            yield return Launch();
            _app.Profile.Wallet.Add(1000);
            PlayUntilReviveOffer();
            _app.Revive.WatchButton.onClick.Invoke();
            PlayUntilReviveOffer();
            Assert.IsFalse(_app.Revive.WatchButton.gameObject.activeSelf, "the ad revive is once per game");
            _app.Revive.CoinButton.onClick.Invoke();
            PlayUntilReviveOffer();
            Assert.AreEqual("CONTINUE  200 coins", Label(_app.Revive.CoinButton));
        }

        [UnityTest]
        public IEnumerator Revive_CoinsShort_ShopRoundTripReturnsToOffer()
        {
            yield return Launch();
            int coins = _app.Profile.Wallet.Coins;
            if (coins > 0) Assert.IsTrue(_app.Profile.Wallet.TrySpend(coins));
            PlayUntilReviveOffer();
            _app.Revive.CoinButton.onClick.Invoke();

            Assert.AreSame(_app.Shop, _app.Router.Current);
            Assert.AreEqual(ShopTab.Coins, _app.Shop.Tab);
            StringAssert.Contains("100", _app.Shop.ShortfallText.text);
            Assert.AreEqual("coins_500", _app.Shop.HighlightedPackId);
            Assert.AreEqual(SessionState.AwaitingRevive, _app.Game.Session.State, "the game waits while the player shops");

            Assert.IsTrue(_app.Router.Back());
            Assert.AreSame(_app.Hud, _app.Router.Current);
            Assert.AreSame(_app.Revive, _app.Router.TopPopup);
            Assert.IsTrue(_app.Game.IsVisible);

            _app.Profile.Wallet.Add(100);
            _app.Revive.CoinButton.onClick.Invoke();
            Assert.AreEqual(SessionState.Playing, _app.Game.Session.State);
            Assert.AreEqual(0, _app.Profile.Wallet.Coins);
        }

        [UnityTest]
        public IEnumerator Revive_NoThanks_ShowsResults()
        {
            yield return Launch();
            PlayUntilResults();
            Assert.AreEqual(SessionState.Ended, _app.Game.Session.State);
        }

        [UnityTest]
        public IEnumerator Results_ShowsCoins_AndDoubleCoinsOnce()
        {
            yield return Launch();
            PlayUntilResults();
            int coins = _app.Profile.State.Coins;
            Assume.That(coins, Is.GreaterThan(0), "first-fit play should score at least 100");
            StringAssert.Contains($"+{UiFormat.Number(coins)} coins", _app.Results.CoinsText.text);

            _app.Results.DoubleButton.onClick.Invoke();
            Assert.AreEqual(coins * 2, _app.Profile.State.Coins);
            Assert.IsFalse(_app.Results.DoubleButton.interactable);
            _app.Results.DoubleButton.onClick.Invoke();
            Assert.AreEqual(coins * 2, _app.Profile.State.Coins);
        }

        [UnityTest]
        public IEnumerator DoubleCoins_AdFails_NoCoins()
        {
            yield return Launch();
            PlayUntilResults();
            int coins = _app.Profile.State.Coins;
            _ads.NextResult = AdResult.Failed;
            _app.Results.DoubleButton.onClick.Invoke();
            Assert.AreEqual(coins, _app.Profile.State.Coins);
            Assert.AreEqual("Ad not available", Label(_app.Results.DoubleButton));
        }

        [UnityTest]
        public IEnumerator ResultsExit_FirstGame_ShowsStarterPopupOnce()
        {
            yield return Launch();
            PlayUntilResults();
            _app.Results.HomeButton.onClick.Invoke();
            Assert.AreSame(_app.StarterPopup, _app.Router.TopPopup);
            _app.StarterPopup.NoThanksButton.onClick.Invoke();
            Assert.AreSame(_app.Home, _app.Router.Current);

            _app.Router.CloseAllPopups(); // the daily reward may auto-open on Home
            _app.Home.PlayButton.onClick.Invoke();
            PlayUntilResults();
            _app.Results.HomeButton.onClick.Invoke();
            Assert.AreNotSame(_app.StarterPopup, _app.Router.TopPopup);
        }

        [UnityTest]
        public IEnumerator ResultsExit_InterstitialCalledWhenPolicySays()
        {
            var profile = new PlayerProfile(_clock);
            profile.State.Consent.Completed = true;
            profile.State.GamesPlayed = 4;
            profile.State.Ads.GamesSinceInterstitial = 5;
            profile.State.Offers.StarterPopupShown = true;
            profile.Daily.Claim();
            profile.Save();
            yield return Launch();

            _app.Home.PlayButton.onClick.Invoke();
            PlayUntilResults();
            Assert.AreEqual(0, _ads.InterstitialCount);
            _app.Results.HomeButton.onClick.Invoke();

            Assert.AreEqual(1, _ads.InterstitialCount);
            Assert.AreEqual(0, _app.Profile.State.Ads.GamesSinceInterstitial);
            Assert.AreSame(_app.Home, _app.Router.Current);
        }

        // ---- Task 8: first-game hand hints ----

        private Vector2 HintTarget(int hint)
        {
            var scenario = TutorialScenario.Default();
            var shape = scenario.FirstTray[scenario.HintTrayIndices[hint]].Shape;
            return _app.Game.DragController.ScreenPointForOrigin(shape, scenario.HintOrigins[hint]);
        }

        [UnityTest]
        public IEnumerator TutorialGame_ShowsFirstHint()
        {
            yield return Launch();
            Assert.IsTrue(_app.Hud.Hint.IsShowing);
            Assert.AreEqual(HintTarget(0), _app.Hud.Hint.ToScreen);
            Assert.AreEqual(_app.Game.DragController.ScreenPointForTraySlot(0), _app.Hud.Hint.FromScreen);
        }

        [UnityTest]
        public IEnumerator HintMoveDone_ShowsSecondHint()
        {
            yield return Launch();
            _app.Game.TryPlaceFromTray(0, new CellPos(6, 0));
            Assert.IsTrue(_app.Hud.Hint.IsShowing);
            Assert.AreEqual(HintTarget(1), _app.Hud.Hint.ToScreen);
        }

        [UnityTest]
        public IEnumerator AfterScriptedMoves_NoHint()
        {
            yield return Launch();
            _app.Game.TryPlaceFromTray(0, new CellPos(6, 0));
            _app.Game.TryPlaceFromTray(1, new CellPos(6, 1));
            Assert.IsFalse(_app.Hud.Hint.IsShowing);
        }

        [UnityTest]
        public IEnumerator NormalGame_NoHint()
        {
            SeedReturningPlayer();
            yield return Launch();
            _app.Home.PlayButton.onClick.Invoke();
            Assert.IsFalse(_app.Game.Handle.IsTutorial);
            Assert.IsFalse(_app.Hud.Hint.IsShowing);
        }

        [UnityTest]
        public IEnumerator DragStarted_HidesHint()
        {
            yield return Launch();
            var drag = _app.Game.DragController;
            drag.BeginDrag(1, drag.ScreenPointForTraySlot(0));
            Assert.IsFalse(_app.Hud.Hint.IsShowing);

            drag.EndDrag(1, drag.ScreenPointForTraySlot(0)); // dropped back on the tray: missed
            Assert.IsTrue(_app.Hud.Hint.IsShowing, "the hint comes back after a missed drop");
        }

        // ---- Task 9: splash and the end-to-end first launch ----

        [UnityTest]
        public IEnumerator Splash_EndsAfterAbout2_5s()
        {
            AppRoot.SkipSplash = false;
            SeedReturningPlayer();
            yield return Launch();
            Assert.AreSame(_app.Splash, _app.Router.Current);

            Time.timeScale = 5f;
            yield return new WaitForSecondsRealtime(0.3f); // ~1.5 s of game time
            Assert.AreSame(_app.Splash, _app.Router.Current, "still playing before 2.5 s");
            yield return new WaitForSecondsRealtime(0.6f); // ~4.5 s in total
            Assert.AreSame(_app.Home, _app.Router.Current);
        }

        [UnityTest]
        public IEnumerator Splash_UsesCrescentFreeWordmark_CrescentHiddenBefore1_2s()
        {
            AppRoot.SkipSplash = false;
            SeedReturningPlayer();
            yield return Launch();
            Assert.IsNotNull(_app.splashWordmark, "the scene assigns the crescent-free wordmark");
            Assert.AreSame(_app.splashWordmark, _app.Splash.WordmarkSprite);
            Assert.AreNotSame(_app.wordmark, _app.Splash.WordmarkSprite);
            StringAssert.Contains("nocrescent", _app.Splash.WordmarkSprite.name);

            _app.Splash.Seek(1.0f);
            Assert.AreEqual(0f, _app.Splash.CrescentScale, 0.0001f, "no crescent before 1.2 s");
            _app.Splash.Seek(1.19f);
            Assert.AreEqual(0f, _app.Splash.CrescentScale, 0.0001f);
            _app.Splash.Seek(1.3f);
            Assert.Greater(_app.Splash.CrescentScale, 0.5f, "crescent appears from 1.2 s");
            _app.Splash.Seek(1.45f);
            Assert.AreEqual(1f, _app.Splash.CrescentScale, 0.001f);
            _app.Splash.Skip();
        }

        [UnityTest]
        public IEnumerator Splash_EndsWithin2_6Seconds()
        {
            AppRoot.SkipSplash = false;
            SeedReturningPlayer();
            yield return Launch();
            Assert.IsTrue(_app.Splash.IsPlaying);
            Assert.LessOrEqual(SplashScreen.Duration, 2.6f);
            Time.timeScale = 10f;
            yield return new WaitForSecondsRealtime(0.4f); // ~4 s of game time, well past 2.6 s
            Assert.IsFalse(_app.Splash.IsPlaying);
            Assert.AreSame(_app.Home, _app.Router.Current);
        }

        [UnityTest]
        public IEnumerator Splash_TapSkips_Immediately()
        {
            AppRoot.SkipSplash = false;
            SeedReturningPlayer();
            yield return Launch();
            _app.Splash.Seek(0.5f);
            _app.Splash.Skip();
            Assert.IsFalse(_app.Splash.IsPlaying);
            Assert.AreSame(_app.Home, _app.Router.Current);
        }

        [UnityTest]
        public IEnumerator Splash_FlashVisibleAtStart_GoneBy0_15()
        {
            AppRoot.SkipSplash = false;
            SeedReturningPlayer();
            yield return Launch();
            _app.Splash.Seek(0.02f);
            Assert.Greater(_app.Splash.FlashAlpha, 0.5f);
            _app.Splash.Seek(0.15f);
            Assert.AreEqual(0f, _app.Splash.FlashAlpha, 0.001f);
            _app.Splash.Skip();
        }

        [UnityTest]
        public IEnumerator Splash_FadeOverlayOpaqueAtEnd()
        {
            AppRoot.SkipSplash = false;
            SeedReturningPlayer();
            yield return Launch();
            _app.Splash.Seek(1.0f);
            Assert.AreEqual(0f, _app.Splash.FadeAlpha, 0.001f);
            _app.Splash.Seek(SplashScreen.Duration);
            Assert.AreEqual(1f, _app.Splash.FadeAlpha, 0.001f);
            _app.Splash.Skip();
        }

        [UnityTest]
        public IEnumerator Splash_TapSkips()
        {
            AppRoot.SkipSplash = false;
            SeedReturningPlayer();
            yield return Launch();
            _app.Splash.Skip();
            Assert.AreSame(_app.Home, _app.Router.Current);
        }

        [UnityTest]
        public IEnumerator FullFirstLaunch_Splash_Consent_TutorialGame_Results_Home_Daily_LockedGuide()
        {
            AppRoot.SkipSplash = false;
            yield return Launch();
            Assert.AreSame(_app.Splash, _app.Router.Current);
            Assert.IsFalse(_app.Profile.State.Consent.Completed, "consent waits for the splash");

            _app.Splash.Skip();
            Assert.IsTrue(_app.Profile.State.Consent.Completed);
            Assert.AreSame(_app.Hud, _app.Router.Current);
            Assert.IsTrue(_app.Game.Handle.IsTutorial);
            Assert.IsTrue(_app.Hud.Hint.IsShowing);

            PlayUntilResults();
            _app.Results.HomeButton.onClick.Invoke();
            Assert.AreSame(_app.StarterPopup, _app.Router.TopPopup);
            _app.StarterPopup.NoThanksButton.onClick.Invoke();

            Assert.AreSame(_app.Home, _app.Router.Current);
            Assert.AreSame(_app.Daily, _app.Router.TopPopup);
            _app.Daily.ClaimButton.onClick.Invoke();
            Assert.IsTrue(_app.Overlay.IsLocked);

            _app.Home.PlayButton.onClick.Invoke();
            yield return null;
            Assert.IsFalse(_app.Overlay.IsLocked);
            Assert.AreSame(_app.Hud, _app.Router.Current);
            Assert.IsFalse(_app.Game.Handle.IsTutorial, "the second game is a normal one");
        }

        // ---- Final review fixes ----

        [UnityTest]
        public IEnumerator Pause_BlocksDragging()
        {
            yield return Launch();
            var drag = _app.Game.DragController;
            _app.Hud.PauseButton.onClick.Invoke();

            drag.BeginDrag(1, drag.ScreenPointForTraySlot(0));

            Assert.IsFalse(drag.IsDragging, "pieces cannot be picked up behind the pause menu");
            _app.Pause.ResumeButton.onClick.Invoke();
            drag.BeginDrag(1, drag.ScreenPointForTraySlot(0));
            Assert.IsTrue(drag.IsDragging, "input comes back after resuming");
        }

        [UnityTest]
        public IEnumerator Pause_CancelsDragInProgress()
        {
            yield return Launch();
            var drag = _app.Game.DragController;
            drag.BeginDrag(1, drag.ScreenPointForTraySlot(0));
            Assert.IsTrue(_app.Router.Back());
            Assert.IsFalse(drag.IsDragging);
            Assert.IsTrue(_app.Game.Session.Tray[0].HasValue);
        }

        [UnityTest]
        public IEnumerator Back_OnSplash_IsSwallowed()
        {
            AppRoot.SkipSplash = false;
            yield return Launch();
            Assert.IsTrue(_app.Router.Back());
            Assert.AreSame(_app.Splash, _app.Router.Current);
            Assert.IsTrue(_app.Splash.IsPlaying);

            _app.Splash.Skip();
            Assert.IsTrue(_app.Profile.State.Consent.Completed, "the launch flow still runs");
            Assert.IsTrue(_app.Game.Handle.IsTutorial);
        }

        [UnityTest]
        public IEnumerator Back_FromShop_GoesHome()
        {
            SeedReturningPlayer();
            yield return Launch();
            _app.OpenShop(ShopTab.Coins);
            Assert.IsTrue(_app.Router.Back());
            Assert.AreSame(_app.Home, _app.Router.Current);
        }

        [UnityTest]
        public IEnumerator Back_OnRevive_DeclinesToResults_ThenHome()
        {
            yield return Launch();
            PlayUntilReviveOffer();
            Assert.IsTrue(_app.Router.Back());
            Assert.AreSame(_app.Results, _app.Router.Current);
            Assert.IsTrue(_app.Router.Back());
            bool leftResults = _app.Router.Current == _app.Home || _app.Router.TopPopup == _app.StarterPopup;
            Assert.IsTrue(leftResults, "back leaves Results (through the Starter Pack offer after the first game)");
        }

        [UnityTest]
        public IEnumerator Back_OnDaily_Closes()
        {
            SeedReturningPlayer(claimedToday: false);
            yield return Launch();
            Assert.AreSame(_app.Daily, _app.Router.TopPopup);
            Assert.IsTrue(_app.Router.Back());
            Assert.IsNull(_app.Router.TopPopup);
            Assert.AreSame(_app.Home, _app.Router.Current);
        }

        [UnityTest]
        public IEnumerator Revive_AdNeverAnswers_TimesOutAndCountdownEnds()
        {
            yield return Launch();
            PlayUntilReviveOffer();
            _ads.Withhold = true;
            _app.Revive.AdTimeoutSeconds = 0.2f;
            _app.Revive.WatchButton.onClick.Invoke();
            Assert.IsFalse(_app.Revive.WatchButton.interactable, "no second tap while the ad is pending");

            yield return new WaitForSecondsRealtime(0.5f);
            Assert.AreEqual("Ad not available", Label(_app.Revive.WatchButton));

            Time.timeScale = 10f;
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.AreSame(_app.Results, _app.Router.Current);

            _ads.ReleaseRewarded(AdResult.Completed); // a very late answer must not revive the finished game
            Assert.AreEqual(SessionState.Ended, _app.Game.Session.State);
        }

        [UnityTest]
        public IEnumerator ResultsExit_DoubleTapDuringInterstitial_ContinuesOnce()
        {
            var profile = new PlayerProfile(_clock);
            profile.State.Consent.Completed = true;
            profile.State.GamesPlayed = 4;
            profile.State.Ads.GamesSinceInterstitial = 5;
            profile.State.Offers.StarterPopupShown = true;
            profile.Daily.Claim();
            profile.Save();
            yield return Launch();
            _app.Home.PlayButton.onClick.Invoke();
            PlayUntilResults();
            int gamesBefore = _app.Profile.State.GamesPlayed;

            _ads.Withhold = true;
            _app.Results.PlayAgainButton.onClick.Invoke();
            _app.Results.HomeButton.onClick.Invoke();
            Assert.AreEqual(1, _ads.InterstitialCount);

            _ads.ReleaseInterstitial();
            Assert.AreSame(_app.Hud, _app.Router.Current, "the first choice (play again) wins");
            Assert.AreEqual(0, _app.Game.Session.MovesMade);
            Assert.AreEqual(gamesBefore, _app.Profile.State.GamesPlayed);
        }

        [UnityTest]
        public IEnumerator DoubleCoins_DoubleTapWhilePending_OneAd()
        {
            yield return Launch();
            PlayUntilResults();
            int coins = _app.Profile.State.Coins;
            _ads.Withhold = true;
            _app.Results.DoubleButton.onClick.Invoke();
            _app.Results.DoubleButton.onClick.Invoke();
            Assert.AreEqual(1, _ads.RewardedCount);

            _ads.ReleaseRewarded(AdResult.Completed);
            Assert.AreEqual(coins * 2, _app.Profile.State.Coins);
        }

        [UnityTest]
        public IEnumerator NoAdFill_ShopWatchAndDoubleCoinsSayNotAvailable()
        {
            yield return Launch();
            PlayUntilResults();
            _ads.Ready = false;
            _app.Results.Show(new GameResult(500, 5, false));
            Assert.IsFalse(_app.Results.DoubleButton.interactable);
            Assert.AreEqual("Ad not available", Label(_app.Results.DoubleButton));

            _app.OpenShop(ShopTab.Coins);
            Assert.IsFalse(_app.Shop.WatchAdButton.interactable);
            Assert.AreEqual("Ad not available", _app.Shop.WatchAdInfo.text);
        }

        [UnityTest]
        public IEnumerator ShopWatchAd_AnswerAfterTabSwitch_DoesNotThrow()
        {
            SeedReturningPlayer();
            yield return Launch();
            _app.OpenShop(ShopTab.Coins);
            _ads.Withhold = true;
            _app.Shop.WatchAdButton.onClick.Invoke();
            _app.Shop.Open(ShopTab.Blocks);

            Assert.DoesNotThrow(() => _ads.ReleaseRewarded(AdResult.Completed));
            Assert.AreEqual(25, _app.Profile.State.Coins);
        }

        // ---- Plan 4 Task 2: store, consent and analytics contracts ----

        [UnityTest]
        public IEnumerator UnsolicitedPurchase_IsGrantedAndSavedBeforeConfirm()
        {
            SeedReturningPlayer();
            yield return Launch();
            int savedCoinsAtConfirm = -1;
            _iap.OnConfirm = _ => savedCoinsAtConfirm = new PlayerProfile(_clock).State.Coins;

            string tx = _iap.DeliverLater("coins_5000");

            Assert.AreEqual(5000, _app.Profile.State.Coins);
            Assert.AreEqual(5000, new PlayerProfile(_clock).State.Coins, "the grant is saved");
            Assert.AreEqual(5000, savedCoinsAtConfirm, "saved before the store was told to confirm");
            CollectionAssert.Contains(_iap.Confirmed, tx);
        }

        [UnityTest]
        public IEnumerator RestoredNonConsumable_GrantsEntitlementsOnly_SavesAndConfirms()
        {
            SeedReturningPlayer();
            yield return Launch();

            string tx = _iap.DeliverRestoredLater(IapRewards.StarterPackId);

            Assert.AreEqual(0, _app.Profile.State.Coins, "a restore never gives coins");
            Assert.IsTrue(_app.Profile.State.RemoveAds);
            Assert.IsTrue(new PlayerProfile(_clock).State.RemoveAds, "saved");
            CollectionAssert.Contains(_iap.Confirmed, tx);
        }

        /// <summary>Makes every save fail: the save folder becomes a plain file.</summary>
        private void BreakSaving()
        {
            if (Directory.Exists(_saveDir)) Directory.Delete(_saveDir, true);
            File.WriteAllText(_saveDir, "not a folder");
        }

        private void RepairSaving() => File.Delete(_saveDir);

        [UnityTest]
        public IEnumerator Purchase_SaveFailed_IsNotConfirmed_RedeliveryConfirmsWithoutRegranting()
        {
            SeedReturningPlayer();
            yield return Launch();
            BreakSaving();
            string tx = _iap.DeliverLater("coins_500");
            Assert.AreEqual(500, _app.Profile.State.Coins);
            CollectionAssert.IsEmpty(_iap.Confirmed, "an unsaved grant is not confirmed");

            RepairSaving();
            _iap.Redeliver("coins_500", tx);
            Assert.AreEqual(500, _app.Profile.State.Coins, "the re-delivery is not granted twice");
            Assert.AreEqual(500, new PlayerProfile(_clock).State.Coins, "saved now");
            CollectionAssert.AreEqual(new[] { tx }, _iap.Confirmed);
        }

        [UnityTest]
        public IEnumerator Restore_SaveFailed_IsNotConfirmed()
        {
            SeedReturningPlayer();
            yield return Launch();
            BreakSaving();
            _iap.DeliverRestoredLater(IapRewards.RemoveAdsId);
            CollectionAssert.IsEmpty(_iap.Confirmed);
            RepairSaving();
        }

        [UnityTest]
        public IEnumerator StoreOwnedFetched_ShowsOwnedWithoutCoins()
        {
            yield return OpenShopAsReturningPlayer(ShopTab.Coins);
            Assert.IsTrue(_app.Shop.HasCard("starter_pack"));
            _iap.RaiseStoreOwnedFetched(IapRewards.StarterPackId);

            Assert.AreEqual(0, _app.Profile.State.Coins, "a store-owned pack never gives coins again");
            Assert.IsTrue(_app.Profile.State.Offers.StarterPackBought);
            Assert.IsTrue(new PlayerProfile(_clock).State.RemoveAds, "saved");
            Assert.IsFalse(_app.Shop.HasCard("starter_pack"), "the Shop refreshed");
            Assert.AreEqual("OWNED", Label(_app.Shop.ProductButton("remove_ads")));
        }

        [UnityTest]
        public IEnumerator PendingPurchase_GrantsOnlyWhenDelivered()
        {
            yield return OpenShopAsReturningPlayer(ShopTab.Coins);
            _iap.NextOutcome = PurchaseOutcome.Pending;
            _app.Shop.ProductButton("coins_500").onClick.Invoke();

            Assert.AreEqual(0, _app.Profile.State.Coins);
            CollectionAssert.IsEmpty(_iap.Confirmed);
            Assert.AreSame(_app.Shop, _app.Router.Current);
            Assert.IsTrue(_app.Shop.ProductButton("coins_500").interactable, "the shop stays usable while pending");

            _iap.DeliverLater("coins_500");
            Assert.AreEqual(500, _app.Profile.State.Coins);
        }

        [UnityTest]
        public IEnumerator SuccessfulPurchase_IsConfirmed()
        {
            yield return OpenShopAsReturningPlayer(ShopTab.Coins);
            _app.Shop.ProductButton("coins_500").onClick.Invoke();

            Assert.AreEqual(500, _app.Profile.State.Coins);
            Assert.AreEqual(1, _iap.Confirmed.Count);
        }

        [UnityTest]
        public IEnumerator UnsolicitedPurchase_WhileShopShowing_RefreshesIt()
        {
            yield return OpenShopAsReturningPlayer(ShopTab.Coins);
            _iap.DeliverLater(IapRewards.RemoveAdsId);
            Assert.AreEqual("OWNED", Label(_app.Shop.ProductButton("remove_ads")));
        }

        [UnityTest]
        public IEnumerator Restore_RefreshesShopAfterCallback()
        {
            yield return OpenShopAsReturningPlayer(ShopTab.Coins);
            _iap.Owned.Add(IapRewards.RemoveAdsId);
            _iap.DeferRestore = true;
            _app.Shop.RestoreButton.onClick.Invoke();
            Assert.AreNotEqual("OWNED", Label(_app.Shop.ProductButton("remove_ads")));

            _iap.ReleaseRestore();
            Assert.AreEqual("OWNED", Label(_app.Shop.ProductButton("remove_ads")));
        }

        [UnityTest]
        public IEnumerator Consent_NoAnswer_TimesOutNonPersonalized()
        {
            AppRoot.ConsentTimeoutSeconds = 0.2f;
            _consent.NeverAnswer = true;
            yield return Launch();
            Assert.IsFalse(_app.Profile.State.Consent.Completed, "still waiting");

            yield return new WaitForSecondsRealtime(0.5f);
            Assert.IsNotNull(_app.Game.Session, "the first game starts");
            Assert.IsFalse(_app.Profile.State.Consent.Completed, "a timeout is not an answer and saves nothing");
            Assert.IsFalse(_app.Profile.State.Consent.AdsPersonalized);
            Assert.AreEqual(false, _ads.InitializedPersonalized);
            Assert.AreEqual(false, _analytics.ConsentGranted);
        }

        [UnityTest]
        public IEnumerator Consent_AnswerBeforeTimeout_ContinuesOnce()
        {
            AppRoot.ConsentTimeoutSeconds = 0.3f;
            _consent.Withhold = true;
            yield return Launch();
            _consent.Release(ConsentAnswer.Denied);
            yield return new WaitForSecondsRealtime(0.6f);

            Assert.IsNotNull(_app.Game.Session);
            Assert.AreEqual(1, _ads.InitializeCount);
            Assert.AreEqual(false, _ads.InitializedPersonalized);
            Assert.IsFalse(new PlayerProfile(_clock).State.Consent.AdsPersonalized);
            Assert.IsTrue(new PlayerProfile(_clock).State.Consent.Completed);
        }

        [UnityTest]
        public IEnumerator Consent_AnswerAfterTimeout_ContinuesOnceAndSavesLateAnswer()
        {
            AppRoot.ConsentTimeoutSeconds = 0.2f;
            _consent.Withhold = true;
            yield return Launch();
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.IsNotNull(_app.Game.Session, "the timeout continued the launch");
            Assert.AreEqual(1, _ads.InitializeCount);
            Assert.AreEqual(false, _ads.InitializedPersonalized);

            var session = _app.Game.Session;
            _consent.Release(ConsentAnswer.Granted);
            Assert.AreSame(session, _app.Game.Session, "the launch does not run twice");
            Assert.AreEqual(1, _ads.InitializeCount);
            Assert.IsTrue(new PlayerProfile(_clock).State.Consent.AdsPersonalized, "late answer saved for the next session");
            Assert.AreEqual(true, _analytics.ConsentGranted);
        }

        [UnityTest]
        public IEnumerator Consent_FormShowing_DoesNotTimeOut()
        {
            AppRoot.ConsentTimeoutSeconds = 0.2f;
            _consent.Withhold = true;
            _consent.IsShowingForm = true; // the player is reading the UMP form / ATT prompt
            yield return Launch();
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.IsNull(_app.Game.Session, "the game waits for the player's answer");
            Assert.AreEqual(0, _ads.InitializeCount, "ads wait for the player's answer");

            _consent.IsShowingForm = false;
            _consent.Release(ConsentAnswer.Granted);
            Assert.IsNotNull(_app.Game.Session);
            Assert.AreEqual(true, _ads.InitializedPersonalized);
        }

        [UnityTest]
        public IEnumerator Consent_FormClosedButSdkSilent_TimesOutAfterwards()
        {
            AppRoot.ConsentTimeoutSeconds = 0.2f;
            _consent.NeverAnswer = true;
            _consent.IsShowingForm = true;
            yield return Launch();
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.IsNull(_app.Game.Session);

            _consent.IsShowingForm = false;
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.IsNotNull(_app.Game.Session, "the timeout resumes once no form is showing");
        }

        [UnityTest]
        public IEnumerator Consent_ReturningPlayer_IsAskedAgainEveryLaunch()
        {
            SeedReturningPlayer();
            yield return Launch();
            Assert.AreEqual(1, _consent.RequestCount, "UMP is updated on every launch");
            Assert.AreSame(_app.Home, _app.Router.Current);
        }

        [UnityTest]
        public IEnumerator Consent_TimeoutOnLaterLaunch_UsesSavedAnswer()
        {
            var profile = new PlayerProfile(_clock);
            profile.State.Consent.Remember(new ConsentAnswer(true, true));
            profile.State.GamesPlayed = 2;
            profile.Save();
            AppRoot.ConsentTimeoutSeconds = 0.2f;
            _consent.NeverAnswer = true;
            yield return Launch();
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.AreEqual(true, _ads.InitializedPersonalized, "the last real answer is kept");
            Assert.AreEqual(true, _analytics.ConsentGranted);
        }

        [UnityTest]
        public IEnumerator Consent_AnalyticsOnly_AdsNotPersonalized()
        {
            _consent.Analytics = true;
            _consent.Personalized = false;
            yield return Launch();
            Assert.AreEqual(false, _ads.InitializedPersonalized);
            Assert.AreEqual(new ConsentAnswer(true, false), _analytics.Consent);
            var saved = new PlayerProfile(_clock).State.Consent;
            Assert.IsTrue(saved.Analytics);
            Assert.IsFalse(saved.AdsPersonalized);
        }

        [UnityTest]
        public IEnumerator SettingsPrivacy_SlowAnswer_IsNotTimedOutAndIsSaved()
        {
            SeedReturningPlayer();
            _consent.Personalized = false;
            _consent.Analytics = false;
            yield return Launch();
            AppRoot.ConsentTimeoutSeconds = 0.1f;
            _consent.Withhold = true;
            _app.RequestConsent();
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.IsFalse(new PlayerProfile(_clock).State.Consent.AdsPersonalized, "nothing saved before the answer");
            Assert.AreNotEqual(true, _analytics.ConsentGranted);

            _consent.Release(ConsentAnswer.Granted);
            Assert.IsTrue(new PlayerProfile(_clock).State.Consent.AdsPersonalized);
            Assert.AreEqual(true, _analytics.ConsentGranted);
        }

        [UnityTest]
        public IEnumerator SettingsPrivacy_OptionsAvailable_ShowsFormThenSavesReReadAnswer()
        {
            SeedReturningPlayer();
            yield return Launch();
            _consent.CanShowPrivacyOptions = true;
            _consent.Personalized = false;
            _consent.Analytics = false;
            _app.RequestConsent();
            Assert.AreEqual(1, _consent.PrivacyOptionsShown);
            Assert.IsFalse(new PlayerProfile(_clock).State.Consent.AdsPersonalized);
            Assert.AreEqual(false, _analytics.ConsentGranted);
        }

        [UnityTest]
        public IEnumerator SettingsPrivacy_OptionsUnavailable_RequestsConsentDirectly()
        {
            SeedReturningPlayer();
            yield return Launch();
            _consent.CanShowPrivacyOptions = false;
            _consent.Personalized = false;
            _consent.Analytics = false;
            _app.RequestConsent();
            Assert.AreEqual(0, _consent.PrivacyOptionsShown);
            Assert.AreEqual(false, _analytics.ConsentGranted);
        }

        [UnityTest]
        public IEnumerator Ads_InitializedAfterConsent_WithItsAnswer()
        {
            _consent.Personalized = false;
            _consent.Analytics = false;
            yield return Launch();
            Assert.AreEqual(1, _ads.InitializeCount);
            Assert.AreEqual(false, _ads.InitializedPersonalized);
            Assert.AreEqual(false, _analytics.ConsentGranted);
        }

        [UnityTest]
        public IEnumerator Ads_ReturningPlayer_InitializedWithSavedAnswer()
        {
            SeedReturningPlayer();
            yield return Launch();
            Assert.AreEqual(1, _ads.InitializeCount);
        }

        // ---- Plan 4 Task 3: analytics and haptics ----

        private int Count(string name) => _analytics.Events.Count(e => e.name == name);

        private Dictionary<string, object> Single(string name)
        {
            var found = _analytics.Events.Where(e => e.name == name).ToList();
            Assert.AreEqual(1, found.Count, $"exactly one {name} event");
            return found[0].p;
        }

        [UnityTest]
        public IEnumerator Analytics_FirstLaunch_LogsFirstOpenOnce()
        {
            yield return Launch();
            Assert.AreEqual(1, Count(AnalyticsEvents.FirstOpen));
            Assert.IsTrue(_app.Profile.State.FirstOpenLogged);

            yield return Launch(); // second launch of the same install
            Assert.AreEqual(1, Count(AnalyticsEvents.FirstOpen));
        }

        [UnityTest]
        public IEnumerator Analytics_GameEnd_HasScoreMovesSecondsAssist()
        {
            yield return Launch();
            Assert.AreEqual(1, Count(AnalyticsEvents.GameStart));
            PlayUntilResults();

            var p = Single(AnalyticsEvents.GameEnd);
            var session = _app.Game.Session;
            Assert.AreEqual(session.Score, p[AnalyticsEvents.Score]);
            Assert.AreEqual(session.MovesMade, p[AnalyticsEvents.Moves]);
            Assert.IsInstanceOf<int>(p[AnalyticsEvents.DurationSeconds]);
            Assert.GreaterOrEqual((int)p[AnalyticsEvents.DurationSeconds], 0);
            Assert.AreEqual(_app.Game.Handle.AssistLevel, p[AnalyticsEvents.HelpLevel]);
        }

        [UnityTest]
        public IEnumerator Analytics_RewardedFailure_LogsAdFailedWithPlacement()
        {
            yield return Launch();
            PlayUntilReviveOffer();
            _ads.NextResult = AdResult.Failed;
            _app.Revive.WatchButton.onClick.Invoke();

            Assert.AreEqual(AdPlacements.Revive, Single(AnalyticsEvents.AdFailed)[AnalyticsEvents.Placement]);
            Assert.AreEqual(0, Count(AnalyticsEvents.AdShown));
        }

        [UnityTest]
        public IEnumerator Analytics_RewardedCompleted_LogsAdShownAndRevive()
        {
            yield return Launch();
            PlayUntilReviveOffer();
            _app.Revive.WatchButton.onClick.Invoke();

            Assert.AreEqual(AdPlacements.Revive, Single(AnalyticsEvents.AdShown)[AnalyticsEvents.Placement]);
            Assert.AreEqual(1, Count(AnalyticsEvents.Revive));
        }

        [UnityTest]
        public IEnumerator Analytics_DailyClaim_LogsDay()
        {
            SeedReturningPlayer(claimedToday: false);
            yield return Launch();
            _app.Daily.ClaimButton.onClick.Invoke();
            Assert.AreEqual(1, Single(AnalyticsEvents.DailyRewardClaim)[AnalyticsEvents.Day]);
            Assert.AreEqual(LockedPlayStep, Single(AnalyticsEvents.TutorialStep)[AnalyticsEvents.Step]);
        }

        private const string LockedPlayStep = "locked_play";

        [UnityTest]
        public IEnumerator Analytics_TutorialHints_LogOncePerHint()
        {
            yield return Launch();
            Assert.AreEqual("hint_1", Single(AnalyticsEvents.TutorialStep)[AnalyticsEvents.Step]);
            _app.Game.TryPlaceFromTray(0, new CellPos(6, 0));
            var steps = _analytics.Events.Where(e => e.name == AnalyticsEvents.TutorialStep).Select(e => e.p[AnalyticsEvents.Step]).ToList();
            CollectionAssert.AreEqual(new object[] { "hint_1", "hint_2" }, steps);
        }

        [UnityTest]
        public IEnumerator Analytics_ShopPurchases_LogCosmeticAndIap()
        {
            yield return OpenShopAsReturningPlayer(ShopTab.Coins, coins: 5000);
            _app.Shop.Open(ShopTab.Blocks);
            _app.Shop.ItemButton("blocks_neon").onClick.Invoke();
            _app.Confirm.YesButton.onClick.Invoke();
            Assert.AreEqual("blocks_neon", Single(AnalyticsEvents.CosmeticPurchase)[AnalyticsEvents.ItemId]);

            _app.Shop.Open(ShopTab.Coins);
            _app.Shop.ProductButton("remove_ads").onClick.Invoke();
            Assert.AreEqual("remove_ads", Single(AnalyticsEvents.IapPurchase)[AnalyticsEvents.ProductId]);
        }

        [UnityTest]
        public IEnumerator Analytics_StarterPopup_LogsOfferShown()
        {
            yield return Launch();
            PlayUntilResults();
            _app.Results.HomeButton.onClick.Invoke();
            Assert.AreEqual(AnalyticsEvents.StarterPackOffer, Single(AnalyticsEvents.OfferShown)[AnalyticsEvents.Offer]);
        }

        [UnityTest]
        public IEnumerator Haptics_PlacementAndClear()
        {
            yield return Launch();
            _app.Game.TryPlaceFromTray(0, new CellPos(6, 0)); // completes the mixed row: a clear, no sport bonus
            Assert.AreEqual(1, _haptics.LightCount);
            Assert.AreEqual(1, _haptics.MediumCount);
            Assert.AreEqual(0, _haptics.SuccessCount);

            _app.Game.TryPlaceFromTray(1, new CellPos(6, 1)); // completes the all-football row: a sport bonus
            Assert.AreEqual(2, _haptics.LightCount);
            Assert.AreEqual(2, _haptics.MediumCount);
            yield return new WaitForSecondsRealtime(0.4f); // the celebration's Success buzz comes a beat after the clear
            Assert.AreEqual(1, _haptics.SuccessCount);
        }

        [UnityTest]
        public IEnumerator Haptics_SettingOff_NoCalls()
        {
            yield return Launch();
            _app.Profile.State.Settings.Haptics = false;
            _app.Game.TryPlaceFromTray(0, new CellPos(6, 0));
            Assert.AreEqual(0, _haptics.LightCount + _haptics.MediumCount + _haptics.SuccessCount);
        }

        // ---- Plan 5A Task 7: screens in the arcade look ----

        private static Sprite ArtSprite(string key) => UiTheme.Art.Get(key);

        [UnityTest]
        public IEnumerator ShopCards_ShowArtPreviews()
        {
            yield return OpenShopAsReturningPlayer(ShopTab.Blocks);
            var art = UiTheme.Art;
            Assert.IsNotNull(art, "the Main scene must carry the art library");
            var images = _app.Shop.Preview("blocks_neon").GetComponentsInChildren<UnityEngine.UI.Image>();
            Assert.AreEqual(5, images.Length);
            for (int sport = 0; sport < 5; sport++)
                Assert.AreSame(art.Block("blocks_neon", sport), images[sport].sprite, $"sport {sport}");

            _app.Shop.Open(ShopTab.Fields);
            var field = _app.Shop.Preview("field_night").GetComponentsInChildren<UnityEngine.UI.Image>();
            Assert.AreEqual(1, field.Length);
            Assert.AreSame(art.Field("field_night"), field[0].sprite);
        }

        [UnityTest]
        public IEnumerator ShopButtons_ColourFollowsState()
        {
            yield return OpenShopAsReturningPlayer(ShopTab.Blocks, coins: 2000);
            Sprite Face(string id) => _app.Shop.ItemButton(id).GetComponent<UnityEngine.UI.Image>().sprite;
            Assert.AreSame(ArtSprite(ArtKeys.Button("gold")), Face("blocks_neon"), "not owned");
            Assert.AreSame(ArtSprite(ArtKeys.Button("gray")), Face("blocks_classic"), "equipped");

            Assert.IsTrue(_app.Profile.Shop.ConfirmBuy("blocks_neon"));
            _app.Shop.Open(ShopTab.Blocks);
            Assert.AreSame(ArtSprite(ArtKeys.Button("gray")), Face("blocks_neon"), "bought and equipped");
            Assert.AreSame(ArtSprite(ArtKeys.Button("blue")), Face("blocks_classic"), "owned, not equipped");
        }

        [UnityTest]
        public IEnumerator Home_ShowsLogoMarkAndCoinPill()
        {
            SeedReturningPlayer();
            yield return Launch();
            var home = _app.Home;
            Assert.IsTrue(home.GetComponentsInChildren<UnityEngine.UI.Image>(true).Any(i => i.sprite == ArtSprite(ArtKeys.LogoMark)), "logo mark");
            Assert.IsTrue(home.CoinsButton.GetComponentsInChildren<UnityEngine.UI.Image>().Any(i => i.sprite == ArtSprite(ArtKeys.Icon("coin"))), "coin icon on the pill");
            Assert.IsTrue(home.GetComponentsInChildren<TMP_Text>().Any(t => t.text == "BLOCK"));
            Assert.IsTrue(home.GetComponentsInChildren<TMP_Text>().Any(t => t.text == "LEAGUE"));
        }

        [UnityTest]
        public IEnumerator Hud_PauseIsIconButton_OpensPause()
        {
            yield return Launch();
            var pause = _app.Hud.PauseButton;
            Assert.IsTrue(pause.GetComponentsInChildren<UnityEngine.UI.Image>().Any(i => i.sprite == ArtSprite(ArtKeys.Icon("pause"))));
            Assert.AreEqual(0, pause.GetComponentsInChildren<TMP_Text>().Length, "an icon, not a text");
            pause.onClick.Invoke();
            Assert.AreSame(_app.Pause, _app.Router.TopPopup);
        }

        [UnityTest]
        public IEnumerator ShopCoins_ProductTextStaysClearOfBuyButton()
        {
            yield return OpenShopAsReturningPlayer(ShopTab.Coins);
            yield return null;
            Canvas.ForceUpdateCanvases();
            int checkedRows = 0;
            foreach (var id in new[] { IapRewards.StarterPackId, IapRewards.ChampionPackId, IapRewards.RemoveAdsId })
            {
                if (!_app.Shop.HasCard(id)) continue;
                var buy = (RectTransform)_app.Shop.ProductButton(id).transform;
                var card = buy.parent;
                var buyRect = WorldRect(buy);
                foreach (var text in card.GetComponentsInChildren<TMP_Text>())
                {
                    if (text.transform.parent != card || text.text.Length == 0 || text.name == "BestValue") continue;
                    text.ForceMeshUpdate();
                    Assert.IsFalse(text.isTextOverflowing, $"{id}/{text.name} overflows");
                    Assert.IsFalse(WorldRect((RectTransform)text.transform).Overlaps(buyRect), $"{id}/{text.name} runs under the buy button");
                    checkedRows++;
                }
            }
            Assert.GreaterOrEqual(checkedRows, 4);
        }

        private static Rect WorldRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return new Rect(c[0].x, c[0].y, c[2].x - c[0].x, c[2].y - c[0].y);
        }
    }
}
