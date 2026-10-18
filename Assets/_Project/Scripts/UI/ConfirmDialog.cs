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
            var panel = UiFactory.Panel(Content, "Panel", UiTheme.Panel);
            UiFactory.At(panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 620));
            Question = UiFactory.At(UiFactory.Text(panel, "Question", string.Empty, UiTheme.BodySize),
                new Vector2(0.5f, 1f), new Vector2(0, -170), new Vector2(800, 240));

            YesButton = UiFactory.At(UiFactory.Button(panel, "Yes", "YES", () => Answer(true)), new Vector2(0.5f, 0f), new Vector2(200, 130), new Vector2(340, 150));
            NoButton = UiFactory.At(UiFactory.Button(panel, "No", "NO", () => Answer(false), UiTheme.PanelLight), new Vector2(0.5f, 0f), new Vector2(-200, 130), new Vector2(340, 150));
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
