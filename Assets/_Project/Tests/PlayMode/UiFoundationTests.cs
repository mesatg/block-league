using BlockLeague.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace BlockLeague.Game.Tests
{
    public class UiFoundationTests
    {
        private GameObject _canvas;

        [SetUp]
        public void SetUp() => _canvas = new GameObject("Canvas", typeof(Canvas), typeof(RectTransform));

        [TearDown]
        public void TearDown() => Object.Destroy(_canvas);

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
    }
}
