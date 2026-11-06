using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using BlockLeague.Core;
using BlockLeague.Data;
using BlockLeague.Services;
using BlockLeague.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BlockLeague.Game.Tests
{
    /// <summary>Pooled effect sounds and the music loop honour the Sound/Music settings (Plan 5B Task 3).</summary>
    public class AudioPlayModeTests
    {
        private string _saveDir;
        private AppRoot _app;
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            _saveDir = Path.Combine(Path.GetTempPath(), "bl-audio-" + Guid.NewGuid().ToString("N"));
            PlayerProfile.SaveDirectoryOverride = _saveDir;
            AppRoot.ServicesOverride = new AppServices
            {
                Ads = new FakeAdsService(), Iap = new FakeIapService(), Consent = new FakeConsentService(),
                Analytics = new FakeAnalyticsService(), Haptics = new FakeHapticsService(), Clock = new TestClock(),
            };
            AppRoot.SkipSplash = true;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _spawned)
                if (go != null) UnityEngine.Object.Destroy(go);
            _spawned.Clear();
            AppRoot.ServicesOverride = null;
            AppRoot.SkipSplash = false;
            PlayerProfile.SaveDirectoryOverride = null;
            if (Directory.Exists(_saveDir)) Directory.Delete(_saveDir, true);
        }

        private IEnumerator Launch(Action<PlayerProfile> seed = null)
        {
            var profile = new PlayerProfile(new TestClock());
            profile.State.Consent.Completed = true;
            seed?.Invoke(profile);
            profile.Save();
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = UnityEngine.Object.FindFirstObjectByType<AppRoot>();
            Assert.IsNotNull(_app.Audio);
        }

        private AudioController NewController(SoundLibrary library, Func<bool> sound, Func<bool> music)
        {
            var go = new GameObject("Audio test");
            _spawned.Add(go);
            var audio = go.AddComponent<AudioController>();
            audio.Init(library, sound, music, new FeelConfig());
            return audio;
        }

        [UnityTest]
        public IEnumerator MainScene_HasExactlyOneAudioListener()
        {
            yield return Launch();
            yield return null;
            var listeners = UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.AreEqual(1, listeners.Length);
            Assert.IsTrue(listeners[0].enabled && listeners[0].gameObject.activeInHierarchy);
            Assert.IsFalse(AudioListener.pause);
            Assert.AreEqual(1f, AudioListener.volume);
        }

        [UnityTest]
        public IEnumerator Play_SoundOff_NoVoiceStarts()
        {
            yield return Launch();
            var audio = NewController(_app.sounds, () => false, () => true);
            audio.Play(SoundId.Place);
            Assert.AreEqual(0, audio.ActiveVoices);
        }

        [UnityTest]
        public IEnumerator Play_SameIdTwiceInOneFrame_OneVoice()
        {
            yield return Launch();
            var audio = NewController(_app.sounds, () => true, () => true);
            audio.Play(SoundId.Place);
            audio.Play(SoundId.Place);
            Assert.AreEqual(1, audio.ActiveVoices);
        }

        [UnityTest]
        public IEnumerator Play_MoreThanMaxVoices_ReusesOldest()
        {
            yield return Launch();
            var audio = NewController(_app.sounds, () => true, () => true);
            foreach (SoundId id in Enum.GetValues(typeof(SoundId)))
                if (id != SoundId.Music) audio.Play(id);
            Assert.LessOrEqual(audio.ActiveVoices, new FeelConfig().MaxVoices);
            Assert.Greater(audio.ActiveVoices, 0);
        }

        [UnityTest]
        public IEnumerator Music_OffInSettings_DoesNotPlay()
        {
            yield return Launch(p => p.State.Settings.Music = false);
            Assert.IsFalse(_app.Audio.MusicPlaying);
        }

        [UnityTest]
        public IEnumerator Music_OnInSettings_PlaysAfterLaunch()
        {
            yield return Launch();
            Assert.IsTrue(_app.Audio.MusicPlaying);
        }

        [UnityTest]
        public IEnumerator Music_ToggledInSettings_StopsAndStartsImmediately()
        {
            yield return Launch();
            _app.OpenSettings();
            Assert.IsTrue(_app.Audio.MusicPlaying);
            _app.Settings.MusicButton.onClick.Invoke();
            Assert.IsFalse(_app.Audio.MusicPlaying);
            _app.Settings.MusicButton.onClick.Invoke();
            Assert.IsTrue(_app.Audio.MusicPlaying);
        }

        [UnityTest]
        public IEnumerator PopupOpen_DucksMusicTo40Percent()
        {
            yield return Launch();
            _app.Router.CloseAllPopups();
            float full = _app.Audio.MusicVolume;
            Assert.Greater(full, 0f);
            _app.OpenPause();
            Assert.AreEqual(full * 0.4f, _app.Audio.MusicVolume, 0.001f);
            _app.Router.ClosePopup();
            Assert.AreEqual(full, _app.Audio.MusicVolume, 0.001f);
        }

        [UnityTest]
        public IEnumerator AppPause_SilencesAndResumeRespectsSettings()
        {
            yield return Launch();
            var audio = _app.Audio;
            audio.SetAppPaused(true);
            Assert.IsFalse(audio.MusicPlaying);
            audio.Play(SoundId.Place);
            Assert.AreEqual(0, audio.ActiveVoices, "effects requested while paused are dropped");
            audio.SetAppPaused(false);
            Assert.IsTrue(audio.MusicPlaying);
            Assert.AreEqual(0, audio.ActiveVoices, "no effect queued while paused plays after resume");

            _app.Profile.State.Settings.Music = false;
            audio.SetAppPaused(true);
            audio.SetAppPaused(false);
            Assert.IsFalse(audio.MusicPlaying, "resume respects Music off");
        }

        [UnityTest]
        public IEnumerator MissingClip_SkipsWithOneWarning()
        {
            yield return Launch();
            var empty = ScriptableObject.CreateInstance<SoundLibrary>();
            var audio = NewController(empty, () => true, () => true);
            int warnings = 0;
            void Count(string text, string stack, LogType type) { if (type == LogType.Warning) warnings++; }
            Application.logMessageReceived += Count;
            try
            {
                LogAssert.Expect(LogType.Warning, new Regex("Place"));
                audio.Play(SoundId.Place);
                yield return null;
                audio.Play(SoundId.Place);
            }
            finally { Application.logMessageReceived -= Count; }
            Assert.AreEqual(1, warnings);
            Assert.AreEqual(0, audio.ActiveVoices);
            UnityEngine.Object.Destroy(empty);
        }

        [UnityTest]
        public IEnumerator MissingVoiceClip_SkippedSilently()
        {
            yield return Launch();
            var empty = ScriptableObject.CreateInstance<SoundLibrary>();
            var audio = NewController(empty, () => true, () => true);
            int warnings = 0;
            void Count(string text, string stack, LogType type) { if (type == LogType.Warning) warnings++; }
            Application.logMessageReceived += Count;
            try
            {
                audio.Play(SoundId.VoiceGoal);
                yield return null;
                audio.Play(SoundId.VoiceNewBest);
            }
            finally { Application.logMessageReceived -= Count; }
            Assert.AreEqual(0, warnings);
            Assert.AreEqual(0, audio.ActiveVoices);
            Assert.AreEqual(1, audio.AcceptedCount(SoundId.VoiceGoal));
            UnityEngine.Object.Destroy(empty);
        }

        // ---- two music tracks ----

        private AudioClip MenuClip => _app.sounds.Pick(SoundId.Music);
        private AudioClip GameClip => _app.sounds.Pick(SoundId.MusicGame);

        [UnityTest]
        public IEnumerator Launch_PlaysTheMenuTrack_StartGame_CrossfadesToTheGameTrack_GoHome_Back()
        {
            yield return Launch();
            Assert.IsNotNull(MenuClip);
            Assert.IsNotNull(GameClip);
            Assert.AreNotSame(MenuClip, GameClip);
            _app.GoHome();
            yield return new WaitForSecondsRealtime(0.9f);
            Assert.AreSame(MenuClip, _app.Audio.MusicClip, "Home plays the menu track");

            _app.RestartGame();
            Assert.AreEqual(SoundId.MusicGame, _app.Audio.MusicTrack);
            Assert.AreSame(GameClip, _app.Audio.MusicClip, "the game board plays the game track");
            Assert.IsTrue(_app.Audio.Crossfading, "it fades rather than cuts");
            yield return new WaitForSecondsRealtime(0.9f);
            Assert.IsFalse(_app.Audio.Crossfading, "the menu track stopped after the fade");
            Assert.IsTrue(_app.Audio.MusicPlaying);
            Assert.AreEqual(1f, _app.Audio.MusicVolume, 1e-3f);

            _app.GoHome();
            Assert.AreSame(MenuClip, _app.Audio.MusicClip);
            yield return new WaitForSecondsRealtime(0.9f);
            Assert.IsFalse(_app.Audio.Crossfading);
            _app.Router.CloseAllPopups(); // Home may open the daily reward, which ducks the music
            Assert.AreEqual(1f, _app.Audio.MusicVolume, 1e-3f);
        }

        [UnityTest]
        public IEnumerator PopupsOnTheBoard_KeepTheGameTrack_AndDuckIt()
        {
            yield return Launch();
            _app.RestartGame();
            yield return new WaitForSecondsRealtime(0.9f);
            int starts = _app.Audio.MusicStarts;

            _app.OpenPause();
            Assert.AreEqual(SoundId.MusicGame, _app.Audio.MusicTrack, "pause is on top of the game");
            Assert.AreEqual(new FeelConfig().MusicDuck, _app.Audio.MusicVolume, 1e-3f);
            _app.Router.CloseAllPopups();
            Assert.AreEqual(1f, _app.Audio.MusicVolume, 1e-3f);
            Assert.AreEqual(starts, _app.Audio.MusicStarts, "nothing restarted");
        }

        [UnityTest]
        public IEnumerator RequestingTheSameTrackAgain_DoesNotRestartIt()
        {
            yield return Launch();
            _app.GoHome();
            yield return new WaitForSecondsRealtime(0.9f);
            int starts = _app.Audio.MusicStarts;
            _app.GoHome();
            _app.GoHome();
            _app.Audio.SetGameplayMusic(false);
            _app.Audio.SetMusic(true);
            Assert.AreEqual(starts, _app.Audio.MusicStarts);
            _app.RestartGame();
            _app.RestartGame();
            Assert.AreEqual(starts + 1, _app.Audio.MusicStarts, "one start for the switch to the game track");
        }

        [UnityTest]
        public IEnumerator MusicOff_IsSilentOnBothTracks()
        {
            yield return Launch(p => p.State.Settings.Music = false);
            Assert.IsFalse(_app.Audio.MusicPlaying);
            _app.RestartGame();
            Assert.IsFalse(_app.Audio.MusicPlaying, "game track is silent too");
            _app.GoHome();
            Assert.IsFalse(_app.Audio.MusicPlaying);

            _app.Profile.State.Settings.Music = true;
            _app.Audio.ApplySettings();
            Assert.IsTrue(_app.Audio.MusicPlaying);
            _app.RestartGame();
            Assert.AreSame(GameClip, _app.Audio.MusicClip);
            _app.Profile.State.Settings.Music = false;
            _app.Audio.ApplySettings();
            Assert.IsFalse(_app.Audio.MusicPlaying);
        }

        [UnityTest]
        public IEnumerator AppPause_SilencesBothTracks_AndResumeKeepsTheGameTrack()
        {
            yield return Launch();
            _app.RestartGame();
            yield return new WaitForSecondsRealtime(0.9f);
            _app.Audio.SetAppPaused(true);
            Assert.IsFalse(_app.Audio.MusicPlaying);
            _app.Audio.SetAppPaused(false);
            Assert.IsTrue(_app.Audio.MusicPlaying);
            Assert.AreSame(GameClip, _app.Audio.MusicClip);
        }

        [UnityTest]
        public IEnumerator Voice_DucksTheMusicForTheClipLength()
        {
            yield return Launch();
            var music = AudioClip.Create("music", 44100, 1, 44100, false);
            var word = AudioClip.Create("word", 13230, 1, 44100, false); // 0.3 s
            var library = ScriptableObject.CreateInstance<SoundLibrary>();
            library.SetEntries(new[]
            {
                new SoundLibrary.Entry { id = SoundId.Music, clips = new[] { music }, volume = 1f },
                new SoundLibrary.Entry { id = SoundId.VoiceGoal, clips = new[] { word }, volume = 1f },
            });
            var audio = NewController(library, () => true, () => true);
            audio.SetMusic(true);
            Assert.AreEqual(1f, audio.MusicVolume, 1e-4f);

            audio.Play(SoundId.VoiceGoal);
            Assert.AreEqual(new FeelConfig().MusicDuck, audio.MusicVolume, 1e-4f, "ducked while the word plays");

            yield return new WaitForSecondsRealtime(0.45f);
            Assert.AreEqual(1f, audio.MusicVolume, 1e-4f, "back to full after the clip");

            audio.SetDucked(true);
            audio.Play(SoundId.VoiceGoal);
            yield return new WaitForSecondsRealtime(0.45f);
            Assert.AreEqual(new FeelConfig().MusicDuck, audio.MusicVolume, 1e-4f, "a popup keeps its own duck");
            UnityEngine.Object.Destroy(library);
        }

        // ---- ads suspend the audio (iOS does not raise OnApplicationPause for full-screen ads) ----

        [UnityTest]
        public IEnumerator RewardedAd_SuspendsMusicAndEffects_UntilItsCallback()
        {
            var ads = new FakeAdsService { Withhold = true };
            AppRoot.ServicesOverride.Ads = ads;
            yield return Launch();
            Assert.IsTrue(_app.Audio.MusicPlaying);
            AdResult? got = null;
            int coins = 0;

            _app.Ads.ShowRewarded(AdPlacements.Revive, r =>
            {
                got = r;
                _app.Audio.Play(SoundId.Coins); // the sound right after a reward must play
                coins = _app.Audio.AcceptedCount(SoundId.Coins);
            });
            Assert.IsFalse(_app.Audio.MusicPlaying, "no music under the ad");
            int placed = _app.Audio.AcceptedCount(SoundId.Place);
            _app.Audio.Play(SoundId.Place);
            Assert.AreEqual(placed, _app.Audio.AcceptedCount(SoundId.Place), "effects are rejected under the ad");
            Assert.AreEqual(0, _app.Audio.ActiveVoices);
            Assert.IsFalse(got.HasValue);

            ads.ReleaseRewarded(AdResult.Completed);
            Assert.AreEqual(AdResult.Completed, got);
            Assert.AreEqual(1, coins, "the callback already ran with the audio back on");
            Assert.IsTrue(_app.Audio.MusicPlaying, "the music resumes");
        }

        [UnityTest]
        public IEnumerator InterstitialAd_SuspendsAndResumes_AndAMusicOffSettingStaysOff()
        {
            var ads = new FakeAdsService { Withhold = true };
            AppRoot.ServicesOverride.Ads = ads;
            yield return Launch(p => p.State.Settings.Music = false);
            bool done = false;
            _app.Ads.ShowInterstitial(AdPlacements.ResultsExit, () => done = true);
            ads.ReleaseInterstitial();
            Assert.IsTrue(done);
            Assert.IsFalse(_app.Audio.MusicPlaying, "resuming after an ad does not turn music on when the setting is off");
            int placed = _app.Audio.AcceptedCount(SoundId.Place);
            _app.Audio.Play(SoundId.Place);
            Assert.AreEqual(placed + 1, _app.Audio.AcceptedCount(SoundId.Place), "effects work again");
        }

        [UnityTest]
        public IEnumerator AdThatAnswersAtOnce_NeverSuspends_AndDoesNotRestartTheMusic()
        {
            var ads = new FakeAdsService { Ready = false }; // no fill: the callback fires inside the call
            AppRoot.ServicesOverride.Ads = ads;
            yield return Launch();
            Assert.IsTrue(_app.Audio.MusicPlaying);
            int starts = _app.Audio.MusicStarts;
            int suspends = _app.Audio.SuspendCalls;
            _app.Audio.Play(SoundId.Place);
            Assert.AreEqual(1, _app.Audio.ActiveVoices);
            AdResult? got = null;
            bool closed = false;

            _app.Ads.ShowRewarded(AdPlacements.Revive, r => got = r);
            _app.Ads.ShowInterstitial(AdPlacements.ResultsExit, () => closed = true);

            Assert.AreEqual(AdResult.Failed, got);
            Assert.IsTrue(closed);
            Assert.AreEqual(suspends, _app.Audio.SuspendCalls, "SuspendAudio was never called");
            Assert.IsFalse(_app.Audio.IsSuspended);
            Assert.IsTrue(_app.Audio.MusicPlaying);
            Assert.AreEqual(starts, _app.Audio.MusicStarts, "the loop was not restarted from the beginning");
            Assert.AreEqual(1, _app.Audio.ActiveVoices, "effect voices were not cut");
        }

        [UnityTest]
        public IEnumerator OverlappingAds_KeepTheAudioSuspendedUntilTheLastCallback()
        {
            var ads = new FakeAdsService { Withhold = true };
            AppRoot.ServicesOverride.Ads = ads;
            yield return Launch();
            bool rewarded = false, interstitial = false;
            _app.Ads.ShowRewarded(AdPlacements.Revive, r => rewarded = true);
            _app.Ads.ShowInterstitial(AdPlacements.ResultsExit, () => interstitial = true);
            Assert.IsFalse(_app.Audio.MusicPlaying);

            ads.ReleaseRewarded(AdResult.Completed);
            Assert.IsTrue(rewarded);
            Assert.IsFalse(_app.Audio.MusicPlaying, "the other ad is still up");
            Assert.IsTrue(_app.Audio.IsSuspended);

            ads.ReleaseInterstitial();
            Assert.IsTrue(interstitial);
            Assert.IsFalse(_app.Audio.IsSuspended);
            Assert.IsTrue(_app.Audio.MusicPlaying, "the last callback brings the music back");
        }

        // ---- voices, crossfades ----

        [UnityTest]
        public IEnumerator ShortVoiceAfterALongOne_DoesNotCutTheDuckShort()
        {
            yield return Launch();
            var music = AudioClip.Create("music", 44100, 1, 44100, false);
            var longWord = AudioClip.Create("long", 44100, 1, 44100, false);   // 1.0 s
            var shortWord = AudioClip.Create("short", 4410, 1, 44100, false);  // 0.1 s
            var library = ScriptableObject.CreateInstance<SoundLibrary>();
            library.SetEntries(new[]
            {
                new SoundLibrary.Entry { id = SoundId.Music, clips = new[] { music }, volume = 1f },
                new SoundLibrary.Entry { id = SoundId.VoiceGoal, clips = new[] { longWord }, volume = 1f },
                new SoundLibrary.Entry { id = SoundId.VoiceSwish, clips = new[] { shortWord }, volume = 1f },
            });
            var audio = NewController(library, () => true, () => true);
            audio.SetMusic(true);
            audio.Play(SoundId.VoiceGoal);
            audio.Play(SoundId.VoiceSwish);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual(new FeelConfig().MusicDuck, audio.MusicVolume, 1e-4f, "the long word still ducks the music");
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.AreEqual(1f, audio.MusicVolume, 1e-4f);
            UnityEngine.Object.Destroy(library);
        }

        [UnityTest]
        public IEnumerator RouterChangeMidCrossfade_EndsWithOneSourcePlayingTheRightClip()
        {
            yield return Launch();
            _app.GoHome();
            yield return new WaitForSecondsRealtime(0.9f);

            _app.RestartGame();                              // menu -> game starts fading
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.IsTrue(_app.Audio.Crossfading);
            _app.GoHome();                                   // and back before it finished
            yield return new WaitForSecondsRealtime(1.1f);

            Assert.IsFalse(_app.Audio.Crossfading, "one source is left");
            Assert.IsTrue(_app.Audio.MusicPlaying);
            Assert.AreSame(MenuClip, _app.Audio.MusicClip);
            _app.Router.CloseAllPopups();
            Assert.AreEqual(1f, _app.Audio.MusicVolume, 1e-3f);

            _app.RestartGame();
            yield return new WaitForSecondsRealtime(0.25f);
            _app.GoHome();
            yield return new WaitForSecondsRealtime(0.2f);
            _app.RestartGame();                              // a third change while still fading
            yield return new WaitForSecondsRealtime(1.1f);
            Assert.IsFalse(_app.Audio.Crossfading);
            Assert.AreSame(GameClip, _app.Audio.MusicClip);
        }

        [UnityTest]
        public IEnumerator MusicOffThenOnMidCrossfade_RestartsOnlyTheWantedTrack()
        {
            yield return Launch();
            _app.GoHome();
            yield return new WaitForSecondsRealtime(0.9f);
            _app.RestartGame();
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.IsTrue(_app.Audio.Crossfading);

            _app.Profile.State.Settings.Music = false;
            _app.Audio.ApplySettings();
            Assert.IsFalse(_app.Audio.MusicPlaying, "off silences both tracks");
            Assert.IsFalse(_app.Audio.Crossfading);

            _app.Profile.State.Settings.Music = true;
            _app.Audio.ApplySettings();
            Assert.IsTrue(_app.Audio.MusicPlaying);
            Assert.IsFalse(_app.Audio.Crossfading, "only the wanted track starts");
            Assert.AreSame(GameClip, _app.Audio.MusicClip);
            Assert.AreEqual(1f, _app.Audio.MusicVolume, 1e-3f, "and at full level, not faded in from a stale mix");
        }
    }
}
