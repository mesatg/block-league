using System.Collections;
using BlockLeague.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlockLeague.UI
{
    /// <summary>In-game HUD over the board: score (counts up), best, pause, combo and celebrations.</summary>
    public sealed class GameHud : UiScreen
    {
        private const float CountUpSeconds = 0.4f;
        private const float CelebrationSeconds = 1f;

        private TMP_Text _best;
        private TMP_Text _coins;
        private TMP_Text _combo;
        private TMP_Text _celebration;
        private float _shownScore;
        private float _scoreVelocity;
        private Coroutine _celebrating;
        private readonly System.Collections.Generic.HashSet<int> _hintsLogged = new System.Collections.Generic.HashSet<int>();

        public override bool IsPopup => false;
        protected override Color Backdrop => Color.clear;
        public TMP_Text ScoreText { get; private set; }
        public Button PauseButton { get; private set; }
        public HandHint Hint { get; private set; }

        protected override void Build()
        {
            var top = new Vector2(0.5f, 1f);
            ScoreText = UiFactory.At(UiFactory.Text(Content, "Score", "0", 120, title: true), top, new Vector2(0, -135), new Vector2(700, 140));
            _best = UiFactory.IconText(Content, "Best", "crown", "BEST 0", UiTheme.SmallSize + 4, UiTheme.Gold, 52);
            UiFactory.At(_best.transform.parent, top, new Vector2(0, -225));
            _combo = UiFactory.At(UiFactory.Text(Content, "Combo", string.Empty, 48, title: true), top, new Vector2(0, -290), new Vector2(700, 60));
            _combo.color = UiTheme.Accent;
            _celebration = UiFactory.At(UiFactory.Text(Content, "Celebration", string.Empty, 120, title: true), new Vector2(0.5f, 0.5f), new Vector2(0, 260), new Vector2(1040, 200));

            var pill = UiFactory.CoinPill(Content, "Coins", out _coins);
            UiFactory.At(pill, new Vector2(0f, 1f), new Vector2(190, -100), new Vector2(320, 90));
            pill.raycastTarget = false;
            PauseButton = UiFactory.At(UiFactory.IconButton(Content, "Pause", "pause", () => App.OpenPause()),
                new Vector2(1f, 1f), new Vector2(-100, -100));

            Hint = HandHint.Create(Root);

            var game = App.Game;
            game.GameStarted += OnGameStarted;
            game.MovePlayed += _ => { RefreshCombo(); RefreshHint(); };
            game.Celebrated += Celebrate;
            game.DragController.DragStarted += Hint.Hide;
            game.DragController.DragEnded += RefreshHint;
            App.Profile.Wallet.Changed += _ => RefreshCoins();
        }

        /// <summary>Back during a game opens Pause.</summary>
        public override bool OnBack()
        {
            App.OpenPause();
            return true;
        }

        private void Update()
        {
            var session = App.Game.Session;
            if (session == null) return;
            _shownScore = Mathf.SmoothDamp(_shownScore, session.Score, ref _scoreVelocity, CountUpSeconds / 3f);
            if (Mathf.Abs(session.Score - _shownScore) < 0.5f) _shownScore = session.Score;
            ScoreText.text = UiFormat.Number(Mathf.RoundToInt(_shownScore));
        }

        public override void OnShow() => RefreshCoins();

        private void RefreshCoins() => _coins.text = UiFormat.Number(App.Profile.Wallet.Coins);

        private void OnGameStarted()
        {
            RefreshCoins();
            var session = App.Game.Session;
            _shownScore = session.Score;
            _scoreVelocity = 0f;
            ScoreText.text = UiFormat.Number(session.Score);
            _best.text = $"BEST {UiFormat.Number(App.Profile.State.BestScore)}";
            _celebration.text = string.Empty;
            _hintsLogged.Clear();
            RefreshCombo();
            RefreshHint();
        }

        /// <summary>
        /// In the tutorial game, points at the next scripted move that is still possible; otherwise hides.
        /// The guide never forces: placing a piece elsewhere just moves on to the next hint.
        /// </summary>
        private void RefreshHint()
        {
            var game = App.Game;
            var session = game.Session;
            // Only the scripted first tray is hinted; once it is used up the tray is random.
            if (session == null || !game.Handle.IsTutorial || session.State != SessionState.Playing
                || session.MovesMade >= PieceGenerator.TraySize || game.DragController.IsDragging)
            {
                Hint.Hide();
                return;
            }

            var scenario = TutorialScenario.Default();
            for (int i = 0; i < scenario.HintOrigins.Length; i++)
            {
                int slot = scenario.HintTrayIndices[i];
                var piece = session.Tray[slot];
                if (!piece.HasValue || piece.Value.Shape.Id != scenario.FirstTray[slot].Shape.Id) continue;
                if (!session.Board.CanPlace(piece.Value.Shape, scenario.HintOrigins[i])) continue;

                var drag = game.DragController;
                if (_hintsLogged.Add(i)) App.Analytics.Log(AnalyticsEvents.TutorialStep, (AnalyticsEvents.Step, $"hint_{i + 1}"));
                Hint.Show(drag.ScreenPointForTraySlot(slot), drag.ScreenPointForOrigin(piece.Value.Shape, scenario.HintOrigins[i]));
                return;
            }
            Hint.Hide();
        }

        private void RefreshCombo()
        {
            int combo = App.Game.Session?.Combo ?? 0;
            _combo.text = combo >= 2 ? $"COMBO x{combo}" : string.Empty;
        }

        private void Celebrate(string text)
        {
            if (!isActiveAndEnabled) return;
            if (_celebrating != null) StopCoroutine(_celebrating);
            _celebrating = StartCoroutine(ShowCelebration(text));
        }

        private IEnumerator ShowCelebration(string text)
        {
            _celebration.text = text;
            yield return new WaitForSeconds(CelebrationSeconds);
            _celebration.text = string.Empty;
            _celebrating = null;
        }
    }
}
