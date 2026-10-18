using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BlockLeague.Core;
using BlockLeague.Data;
using BlockLeague.Services;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BlockLeague.Game
{
    /// <summary>
    /// Prototype composition root for the All-Star game: loads the player profile, resumes or starts a game,
    /// saves after every move and pays coins at the end. Revive UI and screens arrive in Plans 3–4.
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
        public Text coinsText;
        public Text celebrationText;
        public Text gameOverText;
        [Tooltip("Board width as a share of the screen width.")]
        public float boardScreenShare = 0.9f;
        public float celebrationSeconds = 1f;

        private GameFactory _factory;
        private Color[] _colors;
        private Coroutine _celebration;

        public PlayerProfile Profile { get; private set; }
        public GameHandle Handle { get; private set; }
        public GameSession Session => Handle.Session;
        public BoardView BoardView => boardView;
        public DragController DragController => dragController;
        public IReadOnlyList<Color> SportColors => _colors;

        private void Awake()
        {
            _colors = mode.sports.Select(s => s.color).ToArray();
            _factory = new GameFactory(config.ToScoring(), config.ToAssist(), mode.width, mode.height, _colors.Length);
            Profile = new PlayerProfile(new SystemClock());
            Profile.Wallet.Changed += _ => UpdateHud();
            FitCamera();

            var resumed = Profile.State.HasActiveGame ? _factory.Resume(Profile.State.ActiveGame) : null;
            Bind(resumed ?? _factory.Start(Profile.State.GamesPlayed, NewSeed()));
        }

        private void Update()
        {
            if (Session.State != SessionState.Ended) return;
            bool tapped = (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                          || (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame);
            if (tapped) Restart();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) Profile.Save();
        }

        public bool TryPlaceFromTray(int trayIndex, CellPos origin) => Session.TryPlace(trayIndex, origin, out _);

        public void Restart() => Bind(_factory.Start(Profile.State.GamesPlayed, NewSeed()));

        private void Bind(GameHandle handle)
        {
            if (Handle != null)
            {
                Handle.Session.Placed -= OnPlaced;
                Handle.Session.StateChanged -= OnStateChanged;
            }

            Handle = handle;
            Session.Placed += OnPlaced;
            Session.StateChanged += OnStateChanged;

            boardView.Bind(Session.Board, _colors);
            trayView.Show(Session.Tray, _colors);
            celebrationText.text = string.Empty;
            gameOverText.text = string.Empty;
            UpdateHud();
            SaveActiveGame();
            OnStateChanged(Session.State);
        }

        private void OnPlaced(PlaceOutcome outcome)
        {
            boardView.Refresh();
            trayView.Show(Session.Tray, _colors);
            UpdateHud();
            if (Session.State == SessionState.Playing) SaveActiveGame();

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
            else if (state == SessionState.Ended) FinishGame();
        }

        private void FinishGame()
        {
            // Clear the finished game first: the coin award saves, and that save must not resume this game.
            Profile.State.HasActiveGame = false;
            Profile.State.ActiveGame = new ActiveGame();
            var result = Profile.Progress.RecordGameEnd(Session.Score);
            Profile.Save();

            string best = result.NewBest ? "NEW BEST!\n" : string.Empty;
            gameOverText.text = $"GAME OVER\n{best}+{result.Coins} coins\ntap to restart";
            UpdateHud();
        }

        private void SaveActiveGame()
        {
            if (Session.State != SessionState.Playing) return;
            Profile.State.ActiveGame = Handle.Capture();
            Profile.State.HasActiveGame = true;
            Profile.Save();
        }

        private void UpdateHud()
        {
            if (Handle == null) return;
            scoreText.text = Session.Score.ToString("N0");
            comboText.text = Session.Combo >= 2 ? $"COMBO x{Session.Combo}" : string.Empty;
            if (coinsText != null) coinsText.text = $"{Profile.Wallet.Coins:N0} coins";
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

        private static uint NewSeed() => (uint)Environment.TickCount;

        /// <summary>Sizes the orthographic camera so the board fills the configured share of the screen width.</summary>
        // World layout: HUD band above the board, board from y = 0 to its height, tray band below.
        private const float HudBand = 2.5f;
        private const float TrayBand = 3.5f;

        /// <summary>Fits the board to the wanted width share, but always shows HUD band + board + tray band.</summary>
        private void FitCamera()
        {
            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            float minHeight = HudBand + mode.height + TrayBand;
            worldCamera.orthographicSize = CameraFit.OrthoSize(aspect, mode.width, boardScreenShare, minHeight);
            var p = worldCamera.transform.position;
            worldCamera.transform.position = new Vector3(p.x, (mode.height + HudBand - TrayBand) / 2f, p.z);
        }
    }
}
