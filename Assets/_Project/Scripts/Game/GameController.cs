using System;
using System.Collections.Generic;
using System.Linq;
using BlockLeague.Core;
using BlockLeague.Data;
using UnityEngine;

namespace BlockLeague.Game
{
    /// <summary>
    /// Runs one All-Star game at a time for the app: starts or resumes it, saves after every move and pays coins
    /// at the end. Screens (AppRoot) decide when to play and react to <see cref="ReviveOffered"/> / <see cref="GameFinished"/>.
    /// </summary>
    public sealed class GameController : MonoBehaviour
    {
        public ModeDefinition mode;
        public GameConfigAsset config;
        public Camera worldCamera;
        public BoardView boardView;
        public TrayView trayView;
        public DragController dragController;
        [Tooltip("Generated sprites; null draws placeholder squares.")]
        public ArtLibrary art;
        [Tooltip("Board width as a share of the screen width.")]
        public float boardScreenShare = 0.9f;

        // World layout: HUD band above the board, board from y = 0 to its height, tray band below.
        private const float HudBand = 2.5f;
        private const float TrayBand = 3.5f;

        private GameFactory _factory;
        private Color[] _colors;

        public PlayerProfile Profile { get; private set; }
        public GameHandle Handle { get; private set; }
        public GameSession Session => Handle?.Session;
        public BoardView BoardView => boardView;
        public DragController DragController => dragController;
        public IReadOnlyList<Color> SportColors => _colors;
        /// <summary>The equipped block skin and field; built in <see cref="Init"/>.</summary>
        public CosmeticLook Look { get; private set; }
        public bool IsVisible { get; private set; }

        private bool _inputAllowed = true;
        private float _startedAt;
        private Board _before;                 // board before the latest move; refreshed after each one
        private SessionState _lastState;

        /// <summary>True when the game bound last was continued from the save rather than started fresh.</summary>
        public bool IsResumed { get; private set; }

        /// <summary>Whole unscaled seconds since this game was started or resumed (a resumed game counts only this session).</summary>
        public int SecondsPlayed => Mathf.Max(0, (int)(Time.unscaledTime - _startedAt));

        /// <summary>The seconds played, frozen at the moment the last game ended.</summary>
        public int LastGameSeconds { get; private set; }

        /// <summary>Raised when the board is stuck and a revive could be offered. Without listeners it is declined.</summary>
        public event Action ReviveOffered;

        /// <summary>Raised once per game after coins were paid and the save updated.</summary>
        public event Action<GameResult> GameFinished;

        /// <summary>Raised when a new or resumed game is bound to the board.</summary>
        public event Action GameStarted;

        /// <summary>Raised after every placement (score and combo are already updated).</summary>
        public event Action<PlaceOutcome> MovePlayed;

        /// <summary>Raised with the text to celebrate ("GOAL!", "PERFECT SWISH!").</summary>
        public event Action<string> Celebrated;

        /// <summary>Raised after <see cref="MovePlayed"/> for the feel layer; the context's board is only valid during the event.</summary>
        public event Action<MoveContext> MoveFeedback;

        /// <summary>Raised after a revive emptied lines: the board as it was (only valid during the event) and the lines.</summary>
        public event Action<Board, IReadOnlyList<Line>> Revived;

        /// <summary>Raised when no tray piece fits any more: the session awaits a revive, or ended without offering one.</summary>
        public event Action NoSpace;

        public void Init(PlayerProfile profile)
        {
            Profile = profile;
            _colors = mode.sports.Select(s => s.color).ToArray();
            if (Look != null)
            {
                Look.Changed -= OnLookChanged;
                Look.Dispose();
            }
            Look = new CosmeticLook(profile.Inventory, art, _colors);
            Look.Changed += OnLookChanged;
            worldCamera.backgroundColor = Look.Background;
            _factory = new GameFactory(config.ToScoring(), config.ToAssist(), mode.width, mode.height, _colors.Length);
            FitCamera();
            SetVisible(false);
        }

        private void OnDestroy()
        {
            if (Look == null) return;
            Look.Changed -= OnLookChanged;
            Look.Dispose();
            Look = null;
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) Profile?.Save();
        }

        public bool TryPlaceFromTray(int trayIndex, CellPos origin) => Session.TryPlace(trayIndex, origin, out _);

        public void StartNew()
        {
            Bind(_factory.Start(Profile.State.GamesPlayed, NewSeed()), resumed: false);
            SetVisible(true);
        }

        /// <summary>Continues the saved game; starts a new one when there is none or it cannot be restored.</summary>
        public void ResumeSaved()
        {
            var resumed = Profile.State.HasActiveGame ? _factory.Resume(Profile.State.ActiveGame) : null;
            if (resumed == null)
            {
                StartNew();
                return;
            }
            Bind(resumed, resumed: true);
            SetVisible(true);
        }

        public void Restart() => StartNew();

        /// <summary>Shows or hides the board and tray and turns drag input on or off with them.</summary>
        public void SetVisible(bool visible)
        {
            IsVisible = visible;
            boardView.gameObject.SetActive(visible);
            trayView.gameObject.SetActive(visible);
            ApplyInput();
        }

        /// <summary>Popups over the board (Pause, Revive, Confirm) switch drag input off while they are open.</summary>
        public void SetInputAllowed(bool allowed)
        {
            _inputAllowed = allowed;
            ApplyInput();
        }

        private void ApplyInput()
        {
            bool on = IsVisible && _inputAllowed;
            if (!on) dragController.CancelDrag();
            dragController.enabled = on;
        }

        private void Bind(GameHandle handle, bool resumed)
        {
            if (Handle != null)
            {
                Handle.Session.Placed -= OnPlaced;
                Handle.Session.StateChanged -= OnStateChanged;
                Handle.Session.Revived -= OnRevived;
            }

            Handle = handle;
            IsResumed = resumed;
            _startedAt = Time.unscaledTime;
            Session.Placed += OnPlaced;
            Session.StateChanged += OnStateChanged;
            Session.Revived += OnRevived;
            var board = Session.Board;
            if (_before == null || _before.Width != board.Width || _before.Height != board.Height)
                _before = new Board(board.Width, board.Height);
            _before.CopyFrom(board);
            _lastState = Session.State;

            boardView.Bind(Session.Board, Look);
            trayView.Show(Session.Tray, Look);
            SaveActiveGame();
            GameStarted?.Invoke();
            OnStateChanged(Session.State);
        }

        /// <summary>A new skin or field was equipped: redraw only; the session, score and tray contents stay as they are.</summary>
        private void OnLookChanged()
        {
            worldCamera.backgroundColor = Look.Background;
            if (Session == null) return;
            boardView.Refresh();
            trayView.Show(Session.Tray, Look);
        }

        private void OnPlaced(PlaceOutcome outcome)
        {
            boardView.Refresh();
            trayView.Show(Session.Tray, Look);
            if (Session.State == SessionState.Playing) SaveActiveGame();
            MovePlayed?.Invoke(outcome);
            MoveFeedback?.Invoke(new MoveContext(outcome, _before));
            _before.CopyFrom(Session.Board);

            if (outcome.Score.Bonuses.Count > 0)
            {
                var bonus = outcome.Score.Bonuses[0];
                string text = mode.sports[bonus.Sport].celebration;
                Celebrated?.Invoke(bonus.Perfect ? $"PERFECT {text}" : text);
            }
        }

        private void OnRevived(IReadOnlyList<Line> lines)
        {
            Revived?.Invoke(_before, lines);
            _before.CopyFrom(Session.Board);
        }

        private void OnStateChanged(SessionState state)
        {
            var previous = _lastState;
            _lastState = state;
            if (state == SessionState.AwaitingRevive || (state == SessionState.Ended && previous != SessionState.AwaitingRevive))
                NoSpace?.Invoke();

            if (state == SessionState.AwaitingRevive)
            {
                if (ReviveOffered != null) ReviveOffered.Invoke();
                else Session.DeclineRevive();
            }
            else if (state == SessionState.Ended)
            {
                FinishGame();
            }
            else if (state == SessionState.Playing)
            {
                // Back from a revive: the board was opened up and the tray replaced, so redraw and save both.
                boardView.Refresh();
                trayView.Show(Session.Tray, Look);
                SaveActiveGame();
            }
        }

        private void FinishGame()
        {
            LastGameSeconds = SecondsPlayed;
            // Clear the finished game first: the coin award saves, and that save must not resume this game.
            Profile.State.HasActiveGame = false;
            Profile.State.ActiveGame = new ActiveGame();
            var result = Profile.Progress.RecordGameEnd(Session.Score);
            Profile.Save();
            GameFinished?.Invoke(result);
        }

        private void SaveActiveGame()
        {
            if (Session.State != SessionState.Playing) return;
            Profile.State.ActiveGame = Handle.Capture();
            Profile.State.HasActiveGame = true;
            Profile.Save();
        }

        private static uint NewSeed() => (uint)Environment.TickCount;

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
