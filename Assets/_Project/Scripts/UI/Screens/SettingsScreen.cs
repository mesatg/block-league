using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlockLeague.UI
{
    public static class UiLinks
    {
        /// <summary>Placeholder until the privacy policy page is published (Plan 6).</summary>
        public const string PrivacyPolicy = "https://dreamninja.games/privacy";
    }

    /// <summary>Settings popup (spec §5): sound/music/haptics, privacy, restore purchases, version.</summary>
    public sealed class SettingsScreen : UiScreen
    {
        public override bool IsPopup => true;
        public Button SoundButton { get; private set; }
        public Button MusicButton { get; private set; }
        public Button HapticsButton { get; private set; }
        public Button PrivacyButton { get; private set; }
        public Button ManagePrivacyButton { get; private set; }
        public Button RestoreButton { get; private set; }
        public Button CloseButton { get; private set; }

        protected override void Build()
        {
            var panel = UiFactory.Window(Content, "Panel").rectTransform;
            UiFactory.At(panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(920, 1500));
            var center = new Vector2(0.5f, 1f);

            UiFactory.At(UiFactory.Text(panel, "Title", "SETTINGS", UiTheme.TitleSize, title: true), center, new Vector2(0, -110), new Vector2(800, 140));

            var s = App.Profile.State.Settings;
            SoundButton = Toggle(panel, "Sound", "sound", -300, () => s.Sound, v => s.Sound = v);
            MusicButton = Toggle(panel, "Music", "music", -480, () => s.Music, v => s.Music = v);
            HapticsButton = Toggle(panel, "Haptics", "vibrate", -660, () => s.Haptics, v => s.Haptics = v);

            PrivacyButton = Row(panel, "Privacy Policy", -860, () => Application.OpenURL(UiLinks.PrivacyPolicy));
            ManagePrivacyButton = Row(panel, "Manage privacy choices", -1010, () => App.RequestConsent());
            RestoreButton = Row(panel, "Restore Purchases", -1160, () => App.RestorePurchases());

            UiFactory.At(UiFactory.Text(panel, "Version", $"v{Application.version}", UiTheme.SmallSize), center, new Vector2(0, -1290), new Vector2(800, 60))
                .color = UiTheme.Muted;
            CloseButton = UiFactory.At(UiFactory.Button(panel, "Close", "CLOSE", () => App.Router.Close(this)),
                new Vector2(0.5f, 0f), new Vector2(0, 110), new Vector2(520, 130));
        }

        private Button Toggle(RectTransform panel, string name, string icon, float y, Func<bool> get, Action<bool> set)
        {
            Button button = null;
            button = Row(panel, Label(name, get()), y, () =>
            {
                set(!get());
                button.GetComponentInChildren<TMP_Text>().text = Label(name, get());
                UiFactory.Recolor(button, get() ? ButtonColor.Blue : ButtonColor.Gray);
                App.Profile.Save();
                App.Audio?.ApplySettings();
            });
            button.name = name;
            UiFactory.ButtonIcon(button, icon, 68f);
            if (!get()) UiFactory.Recolor(button, ButtonColor.Gray);
            return button;
        }

        private static string Label(string name, bool on) => $"{name}: {(on ? "ON" : "OFF")}";

        private static Button Row(RectTransform panel, string label, float y, Action onClick) =>
            UiFactory.At(UiFactory.Button(panel, label, label, onClick, ButtonColor.Blue),
                new Vector2(0.5f, 1f), new Vector2(0, y), new Vector2(780, 130));
    }
}
