using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlockLeague.UI
{
    /// <summary>Pause popup: resume, restart (confirmed, the abandoned game is not counted), home (game stays saved), sound.</summary>
    public sealed class PauseMenu : UiScreen
    {
        public override bool IsPopup => true;
        public Button ResumeButton { get; private set; }
        public Button RestartButton { get; private set; }
        public Button HomeButton { get; private set; }
        public Button SoundButton { get; private set; }
        public Button MusicButton { get; private set; }

        protected override void Build()
        {
            var panel = UiFactory.Window(Content, "Panel").rectTransform;
            UiFactory.At(panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860, 1180));
            var top = new Vector2(0.5f, 1f);
            UiFactory.At(UiFactory.Text(panel, "Title", "PAUSED", UiTheme.TitleSize, title: true), top, new Vector2(0, -110), new Vector2(760, 140));

            ResumeButton = Row(panel, "RESUME", -290, () => App.Router.Close(this), ButtonColor.Green, "play");
            RestartButton = Row(panel, "RESTART", -470, () => App.Confirm.Ask("Restart this game?", App.RestartGame), ButtonColor.Red, "restart");
            HomeButton = Row(panel, "HOME", -650, () => App.GoHome(), ButtonColor.Blue, "home");

            var settings = App.Profile.State.Settings;
            SoundButton = Row(panel, Label("Sound", settings.Sound), -840, null, ToggleColor(settings.Sound), "sound");
            SoundButton.onClick.AddListener(() => Toggle(SoundButton, "Sound", () => settings.Sound = !settings.Sound));
            MusicButton = Row(panel, Label("Music", settings.Music), -1000, null, ToggleColor(settings.Music), "music");
            MusicButton.onClick.AddListener(() => Toggle(MusicButton, "Music", () => settings.Music = !settings.Music));
        }

        private void Toggle(Button button, string name, System.Func<bool> flip)
        {
            bool on = flip();
            button.GetComponentInChildren<TMP_Text>().text = Label(name, on);
            UiFactory.Recolor(button, ToggleColor(on));
            App.Profile.Save();
        }

        private static string Label(string name, bool on) => $"{name}: {(on ? "ON" : "OFF")}";

        private static ButtonColor ToggleColor(bool on) => on ? ButtonColor.Blue : ButtonColor.Gray;

        private static Button Row(RectTransform panel, string label, float y, System.Action onClick, ButtonColor color, string icon)
        {
            var button = UiFactory.At(UiFactory.Button(panel, label, label, onClick, color), new Vector2(0.5f, 1f), new Vector2(0, y), new Vector2(680, 140));
            UiFactory.ButtonIcon(button, icon, 68f);
            return button;
        }
    }
}
