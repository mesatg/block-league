using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BlockLeague.Core;
using BlockLeague.Data;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BlockLeague.Game
{
    /// <summary>
    /// Prototype composition root for one All-Star game: builds the session, wires views and a minimal HUD.
    /// Revive UI, persistence and screens arrive in Plans 2–4.
    /// </summary>
    public sealed class GameController : MonoBehaviour
    {
        public ModeDefinition mode;
        public GameConfigAsset config;
        public Camera worldCamera;
        public BoardView boardView;
        public TrayView trayView;
        public DragController dragController;
        public Text scoreText;
        public Text comboText;
        public Text celebrationText;
        public Text gameOverText;
        [Tooltip("Board width as a share of the screen width.")]
        public float boardScreenShare = 0.9f;
        public float celebrationSeconds = 1f;

        private ScoringConfig _scoring;
        private AssistConfig _assist;
        private Color[] _colors;
        private Coroutine _celebration;

        /// <summary>Games started before the current one; persisted from Plan 2 on.</summary>
        public static int GamesPlayed { get; private set; }

        public GameSession Session { get; private set; }
        public BoardView BoardView => boardView;
        public DragController DragController => dragController;
        public IReadOnlyList<Color> SportColors => _colors;

        public static void ResetGamesPlayed() => GamesPlayed = 0;

        private void Awake()
        {
            _scoring = config.ToScoring();
            _assist = config.ToAssist();
            _colors = mode.sports.Select(s => s.color).ToArray();
            FitCamera();
            NewGame();
        }

        private void Update()
        {
            if (Session.State != SessionState.Ended) return;
            bool tapped = (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                          || (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame);
            if (tapped) Restart();
        }

        public bool TryPlaceFromTray(int trayIndex, CellPos origin) => Session.TryPlace(trayIndex, origin, out _);

        public void Restart()
        {
            GamesPlayed++;
            NewGame();
        }

        private void NewGame()
        {
            if (Session != null)
            {
                Session.Placed -= OnPlaced;
                Session.StateChanged -= OnStateChanged;
            }

            bool firstGame = GamesPlayed == 0;
            var rng = new XorShiftRandom((uint)Environment.TickCount);
            var generator = new PieceGenerator(PieceShapeLibrary.Standard, _colors.Length, rng);
            ITraySource source = new AssistedTraySource(generator, _assist, _scoring, rng, _assist.LevelForGame(GamesPlayed));

            Board board;
            if (firstGame)
            {
                var tutorial = TutorialScenario.Default();
                board = Board.FromArray(mode.width, mode.height, tutorial.InitialBoard);
                source = new TutorialTraySource(tutorial, source);
            }
            else
            {
                board = new Board(mode.width, mode.height);
            }

            Session = new GameSession(board, source, _scoring);
            Session.Placed += OnPlaced;
            Session.StateChanged += OnStateChanged;

            boardView.Bind(Session.Board, _colors);
            trayView.Show(Session.Tray, _colors);
            celebrationText.text = string.Empty;
            gameOverText.text = string.Empty;
            UpdateHud();
            OnStateChanged(Session.State);
        }

        private void OnPlaced(PlaceOutcome outcome)
        {
            boardView.Refresh();
            trayView.Show(Session.Tray, _colors);
            UpdateHud();

            if (outcome.Score.Bonuses.Count > 0)
            {
                var bonus = outcome.Score.Bonuses[0];
                string text = mode.sports[bonus.Sport].celebration;
                Celebrate(bonus.Perfect ? $"PERFECT {text}" : text);
            }
        }

        private void OnStateChanged(SessionState state)
        {
            if (state == SessionState.AwaitingRevive) Session.DeclineRevive(); // revive UI is Plan 3/4
            else if (state == SessionState.Ended) gameOverText.text = "GAME OVER\ntap to restart";
        }

        private void UpdateHud()
        {
            scoreText.text = Session.Score.ToString("N0");
            comboText.text = Session.Combo >= 2 ? $"COMBO x{Session.Combo}" : string.Empty;
        }

        private void Celebrate(string text)
        {
            if (_celebration != null) StopCoroutine(_celebration);
            _celebration = StartCoroutine(ShowCelebration(text));
        }

        private IEnumerator ShowCelebration(string text)
        {
            celebrationText.text = text;
            yield return new WaitForSeconds(celebrationSeconds);
            celebrationText.text = string.Empty;
        }

        /// <summary>Sizes the orthographic camera so the board fills the configured share of the screen width.</summary>
        private void FitCamera()
        {
            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            float visibleWidth = mode.width / boardScreenShare;
            worldCamera.orthographicSize = visibleWidth / aspect / 2f;
        }
    }
}
