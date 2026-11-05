using System.Collections;
using BlockLeague.Art;
using BlockLeague.Core;
using BlockLeague.Data;
using BlockLeague.Services;
using BlockLeague.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace BlockLeague.Game.Tests
{
    public class UiFoundationTests
    {
        private GameObject _canvas;

        [SetUp]
        public void SetUp() => _canvas = new GameObject("Canvas", typeof(Canvas), typeof(RectTransform));

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(_canvas);
            UiTheme.Art = null;
            UiTheme.TitleFont = null;
            UiTheme.BodyFont = null;
        }

        // The Main scene's AppRoot holds the font assets and the art library; borrow them for isolated factory tests.
        private IEnumerator LoadTheme()
        {
            AppRoot.SkipSplash = true;
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            AppRoot.SkipSplash = false;
            _canvas = new GameObject("Canvas", typeof(Canvas), typeof(RectTransform)); // the scene load removed the one from SetUp
        }

        [Test]
        public void UiFactory_ButtonInvokesAction()
        {
            bool clicked = false;
            var button = UiFactory.Button(_canvas.transform, "Play", "PLAY", () => clicked = true);
            button.onClick.Invoke();
            Assert.IsTrue(clicked);
            Assert.AreEqual("PLAY", button.GetComponentInChildren<TMP_Text>().text);
        }

        [Test]
        public void UiFactory_TextUsesTmp()
        {
            var text = UiFactory.Text(_canvas.transform, "Title", "BLOCK LEAGUE", UiTheme.TitleSize);
            Assert.IsInstanceOf<TextMeshProUGUI>(text);
            Assert.AreEqual(UiTheme.TitleSize, text.fontSizeMax);
            Assert.IsTrue(text.enableAutoSizing, "long labels shrink instead of overflowing");
            Assert.IsNotNull(text.font, "TMP essentials must provide a default font");
        }

        [Test]
        public void SafeArea_AppliesInsets()
        {
            var panel = UiFactory.Panel(_canvas.transform, "Safe", Color.clear);
            var fitter = panel.gameObject.AddComponent<SafeAreaFitter>();
            fitter.Apply(new Rect(0, 100, 1080, 2140), new Vector2(1080, 2340));

            Assert.AreEqual(new Vector2(0f, 100f / 2340f), panel.anchorMin);
            Assert.AreEqual(new Vector2(1f, 2240f / 2340f), panel.anchorMax);
            Assert.AreEqual(Vector2.zero, panel.offsetMin);
            Assert.AreEqual(Vector2.zero, panel.offsetMax);
        }

        [UnityTest]
        public IEnumerator Theme_FontsAssigned_InMainScene()
        {
            yield return LoadTheme();
            var app = Object.FindFirstObjectByType<AppRoot>();
            Assert.IsNotNull(app.titleFont, "titleFont is wired by MainSceneBuilder");
            Assert.IsNotNull(app.bodyFont, "bodyFont is wired by MainSceneBuilder");
            Assert.IsNotNull(app.art, "art is wired by MainSceneBuilder");
            Assert.AreSame(app.titleFont, UiTheme.TitleFont);
            Assert.AreSame(app.bodyFont, UiTheme.BodyFont);
            Assert.AreSame(app.art, UiTheme.Art);
        }

        [UnityTest]
        public IEnumerator Button_UsesSlicedSprite_AndTitleFont()
        {
            yield return LoadTheme();
            var button = UiFactory.Button(_canvas.transform, "Play", "PLAY", null, ButtonColor.Blue);
            var image = button.GetComponent<Image>();
            Assert.AreEqual(Image.Type.Sliced, image.type);
            Assert.AreSame(UiTheme.Art.Get(ArtKeys.Button("blue")), image.sprite);
            Assert.IsNotNull(image.sprite);
            Assert.AreSame(UiTheme.TitleFont, button.GetComponentInChildren<TMP_Text>().font);
            var body = UiFactory.Text(_canvas.transform, "Body", "hello", UiTheme.SmallSize);
            Assert.AreSame(UiTheme.BodyFont, body.font);
        }

        [UnityTest]
        public IEnumerator Buttons_KeepAutoSizing()
        {
            yield return LoadTheme();
            var button = UiFactory.Button(_canvas.transform, "Long", "CONTINUE  400", null, ButtonColor.Red);
            ((RectTransform)button.transform).sizeDelta = new Vector2(400f, UiTheme.ButtonHeight);
            var label = button.GetComponentInChildren<TMP_Text>();
            Canvas.ForceUpdateCanvases();
            label.ForceMeshUpdate();
            Assert.IsTrue(label.enableAutoSizing);
            Assert.Less(label.fontSize, label.fontSizeMax, $"a long label shrinks (font {label.fontSize}, preferred width {label.GetPreferredValues(label.text, 10000, 1000).x}, rect {label.rectTransform.rect.width})");
            Assert.IsFalse(label.isTextOverflowing);
        }

        [Test]
        public void Ui_NoArt_UsesPlainImages()
        {
            UiTheme.Art = null;
            bool clicked = false;
            var button = UiFactory.Button(_canvas.transform, "Plain", "GO", () => clicked = true, ButtonColor.Gold);
            Assert.IsNull(button.GetComponent<Image>().sprite);
            button.onClick.Invoke();
            Assert.IsTrue(clicked);
            Assert.IsNotNull(UiFactory.Card(_canvas.transform, "Card"));
            Assert.IsNotNull(UiFactory.Pill(_canvas.transform, "Pill", Color.white));
            Assert.IsNotNull(UiFactory.IconButton(_canvas.transform, "Ib", "gear", null));
            Assert.IsNotNull(UiFactory.Icon(_canvas.transform, "Ic", "coin", 64f));
        }

        // ---- Plan 5B Task 8: button feel ----

        private static void Down(Button b) => b.GetComponent<ButtonFeel>().OnPointerDown(new PointerEventData(EventSystem.current));
        private static void Up(Button b) => b.GetComponent<ButtonFeel>().OnPointerUp(new PointerEventData(EventSystem.current));

        [Test]
        public void ButtonPress_ScalesAndRestores()
        {
            Tween.KillEverything();
            var button = UiFactory.Button(_canvas.transform, "Feel", "GO", null);
            Assert.IsNotNull(button.GetComponent<ButtonFeel>());
            Down(button);
            Tween.Step(0.07f);
            Assert.AreEqual(0.94f, button.transform.localScale.x, 0.001f);
            Up(button);
            Tween.Step(0.13f);
            Assert.AreEqual(1f, button.transform.localScale.x, 0.001f);
            Assert.AreEqual(1f, button.transform.localScale.y, 0.001f);
        }

        [Test]
        public void ButtonFeel_OnIconButton()
        {
            Assert.IsNotNull(UiFactory.IconButton(_canvas.transform, "Ib", "gear", null).GetComponent<ButtonFeel>());
        }

        [Test]
        public void DisabledButton_NoFeel()
        {
            Tween.KillEverything();
            var button = UiFactory.Button(_canvas.transform, "Off", "GO", null);
            button.interactable = false;
            Down(button);
            Tween.Step(0.07f);
            Assert.AreEqual(1f, button.transform.localScale.x, 0.0001f);
            Assert.AreEqual(0, Tween.Active);
        }

        [Test]
        public void ButtonFeel_DoesNotChangeClickActions()
        {
            Tween.KillEverything();
            int clicks = 0;
            var button = UiFactory.Button(_canvas.transform, "Click", "GO", () => clicks++);
            Down(button);
            Up(button);
            button.onClick.Invoke();
            Assert.AreEqual(1, clicks);
        }

        [UnityTest]
        public IEnumerator ButtonDown_PlaysSound_AndPopupOpen_PlaysPopupSound()
        {
            var saveDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bl-feel8-" + System.Guid.NewGuid().ToString("N"));
            PlayerProfile.SaveDirectoryOverride = saveDir;
            AppRoot.SkipSplash = true;
            AppRoot.ServicesOverride = new AppServices
            {
                Ads = new FakeAdsService(), Iap = new FakeIapService(),
                Consent = new FakeConsentService(), Analytics = new FakeAnalyticsService(),
                Haptics = new FakeHapticsService(), Clock = new TestClock(),
            };
            try
            {
                var profile = new PlayerProfile(new TestClock());
                profile.State.Consent.Completed = true;
                profile.Save();
                SceneManager.LoadScene("Main");
                yield return null;
                yield return null;
                var app = Object.FindFirstObjectByType<AppRoot>();
                Assert.AreSame(app.Audio, ButtonFeel.Audio);

                int open = app.Audio.AcceptedCount(SoundId.PopupOpen);
                app.OpenSettings();
                Assert.AreEqual(open + 1, app.Audio.AcceptedCount(SoundId.PopupOpen));

                int close = app.Audio.AcceptedCount(SoundId.PopupClose);
                yield return null;
                app.Router.ClosePopup();
                Assert.AreEqual(close + 1, app.Audio.AcceptedCount(SoundId.PopupClose));

                // One tick per click: the press tick plays, the release plays nothing, and a button that opens a popup
                // lets the tick stand in for the popup sound (the tick is on the press, so it is the earlier of the two).
                int down = app.Audio.AcceptedCount(SoundId.ButtonDown);
                int up = app.Audio.AcceptedCount(SoundId.ButtonUp);
                open = app.Audio.AcceptedCount(SoundId.PopupOpen);
                yield return null;
                Down(app.Home.SettingsButton);
                Assert.AreEqual(down + 1, app.Audio.AcceptedCount(SoundId.ButtonDown));
                Up(app.Home.SettingsButton);
                app.Home.SettingsButton.onClick.Invoke();
                Assert.IsNotNull(app.Router.TopPopup, "the click opened the settings popup");
                Assert.AreEqual(up, app.Audio.AcceptedCount(SoundId.ButtonUp), "no release sound");
                Assert.AreEqual(open, app.Audio.AcceptedCount(SoundId.PopupOpen), "no popup sound on top of the tick");

                // Closing it with the popup's own button: one tick, no extra close sound.
                close = app.Audio.AcceptedCount(SoundId.PopupClose);
                down = app.Audio.AcceptedCount(SoundId.ButtonDown);
                yield return null;
                var closeButton = app.Router.TopPopup.GetComponentInChildren<Button>();
                Down(closeButton);
                Up(closeButton);
                app.Router.ClosePopup();
                Assert.AreEqual(down + 1, app.Audio.AcceptedCount(SoundId.ButtonDown));
                Assert.AreEqual(close, app.Audio.AcceptedCount(SoundId.PopupClose));

                // Without a press (the Android back key) the popup sounds still play.
                yield return null;
                open = app.Audio.AcceptedCount(SoundId.PopupOpen);
                app.OpenSettings();
                Assert.AreEqual(open + 1, app.Audio.AcceptedCount(SoundId.PopupOpen));
            }
            finally
            {
                AppRoot.SkipSplash = false;
                AppRoot.ServicesOverride = null;
                PlayerProfile.SaveDirectoryOverride = null;
                if (System.IO.Directory.Exists(saveDir)) System.IO.Directory.Delete(saveDir, true);
            }
        }
    }
}
