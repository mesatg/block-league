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

            Assert.AreEqual(30, _app.Profile.State.Coins - 20);
            Assert.IsFalse(_app.Overlay.IsLocked);
            Assert.IsTrue(_app.Home.PlayButton.GetComponent<Pulse>().IsPlaying);
        }
    }
}
