using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlockLeague.UI
{
    /// <summary>Yes/No popup ("Buy Neon for 1,500 coins?", "Restart this game?").</summary>
    public sealed class ConfirmDialog : UiScreen
    {
        private Action _onYes;

        public override bool IsPopup => true;
        public TMP_Text Question { get; private set; }
        public Button YesButton { get; private set; }
        public Button NoButton { get; private set; }

        protected override void Build()
        {
            var panel = UiFactory.Window(Content, "Panel").rectTransform;
            UiFactory.At(panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 620));
            Question = UiFactory.At(UiFactory.Text(panel, "Question", string.Empty, UiTheme.BodySize, title: true),
                new Vector2(0.5f, 1f), new Vector2(0, -190), new Vector2(800, 260));

            YesButton = UiFactory.At(UiFactory.Button(panel, "Yes", "YES", () => Answer(true)), new Vector2(0.5f, 0f), new Vector2(200, 130), new Vector2(340, 150));
            UiFactory.ButtonIcon(YesButton, "check", 56f);
            NoButton = UiFactory.At(UiFactory.Button(panel, "No", "NO", () => Answer(false), ButtonColor.Blue), new Vector2(0.5f, 0f), new Vector2(-200, 130), new Vector2(340, 150));
            UiFactory.ButtonIcon(NoButton, "close", 56f);
        }

        public void Ask(string question, Action onYes)
        {
            Question.text = question;
            _onYes = onYes;
            App.Router.ShowPopup(this);
        }

        private void Answer(bool yes)
        {
            var action = _onYes;
            _onYes = null;
            App.Router.Close(this);
            if (yes) action?.Invoke();
        }
    }
}
