using System;
using System.Collections;
using System.IO;
using BlockLeague.Core;
using BlockLeague.Services;
using BlockLeague.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;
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
    }
}
