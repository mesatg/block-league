using System;
using System.Collections.Generic;

namespace BlockLeague.Core
{
    /// <summary>
    /// One game of the All-Star rules: place → clear → score → refill → game-over check, with a single revive.
    /// </summary>
    public sealed class GameSession
    {
        /// <summary>Lines a revive empties before handing out a fresh tray (spec §3.3).</summary>
        public const int ReviveClearedLines = 3;

        private readonly ITraySource _source;
        private readonly ScoringConfig _scoring;
        private readonly ComboTracker _combo;
        private readonly Piece?[] _tray = new Piece?[PieceGenerator.TraySize];

        public Board Board { get; }
        public IReadOnlyList<Piece?> Tray => _tray;
        public int Score { get; private set; }
        public int Combo => _combo.Combo;
        public SessionState State { get; private set; }
        public bool ReviveUsed { get; private set; }
        public int MovesMade { get; private set; }
        public bool CanRevive => State == SessionState.AwaitingRevive && !ReviveUsed;

        public event Action<PlaceOutcome> Placed;
        public event Action<SessionState> StateChanged;

        public GameSession(Board board, ITraySource source, ScoringConfig scoring)
            : this(board, source, scoring, drawFirstTray: true)
        {
        }

        private GameSession(Board board, ITraySource source, ScoringConfig scoring, bool drawFirstTray)
        {
            Board = board;
            _source = source;
            _scoring = scoring;
            _combo = new ComboTracker(scoring);
            State = SessionState.Playing;

            if (!drawFirstTray) return;
            Fill(_source.NextTray(Board, false));
            CheckGameOver();
        }

        public bool TryPlace(int trayIndex, CellPos origin, out PlaceOutcome outcome)
        {
            outcome = null;
            if (State != SessionState.Playing) return false;
            if (trayIndex < 0 || trayIndex >= _tray.Length || !_tray[trayIndex].HasValue) return false;

            var piece = _tray[trayIndex].Value;
            if (!Board.CanPlace(piece.Shape, origin)) return false;

            Board.Place(piece, origin);
            _tray[trayIndex] = null;
            MovesMade++;

            var clear = Board.ClearFullLines();
            _combo.Register(clear.Lines.Count > 0);
            var score = ScoreCalculator.Score(piece.Shape.CellCount, clear, _combo.Multiplier, Board.IsEmpty, _scoring);
            Score += score.Total;

            bool refilled = false;
            if (Array.TrueForAll(_tray, p => !p.HasValue))
            {
                Fill(_source.NextTray(Board, false));
                refilled = true;
            }

            bool gameOver = CheckGameOver();
            outcome = new PlaceOutcome(piece, origin, clear, score, _combo.Combo, refilled, gameOver);
            Placed?.Invoke(outcome);
            return true;
        }

        public void Revive()
        {
            if (!CanRevive) return;
            ReviveUsed = true;
            Board.ClearFullestLines(ReviveClearedLines); // open up the board, no points for it
            Fill(_source.NextTray(Board, true));
            SetState(SessionState.Playing);
            CheckGameOver();
        }

        public void DeclineRevive()
        {
            if (State == SessionState.AwaitingRevive) SetState(SessionState.Ended);
        }

        public GameSnapshot ToSnapshot()
        {
            var ids = new string[_tray.Length];
            var sports = new int[_tray.Length];
            for (int i = 0; i < _tray.Length; i++)
            {
                ids[i] = _tray[i]?.Shape.Id;
                sports[i] = _tray[i]?.Sport ?? -1;
            }

            return new GameSnapshot
            {
                Width = Board.Width,
                Height = Board.Height,
                Cells = Board.ToArray(),
                TrayShapeIds = ids,
                TraySports = sports,
                Score = Score,
                Combo = _combo.Combo,
                MovesSinceClear = _combo.MovesSinceClear,
                ReviveUsed = ReviveUsed,
                MovesMade = MovesMade,
                RngState = _source.RngState,
                State = State,
            };
        }

        public static GameSession FromSnapshot(GameSnapshot s, ITraySource source, ScoringConfig scoring)
        {
            var session = new GameSession(Board.FromArray(s.Width, s.Height, s.Cells), source, scoring, drawFirstTray: false);
            for (int i = 0; i < session._tray.Length && i < s.TrayShapeIds.Length; i++)
            {
                string id = s.TrayShapeIds[i];
                session._tray[i] = string.IsNullOrEmpty(id) ? (Piece?)null : new Piece(PieceShapeLibrary.ById(id), s.TraySports[i]);
            }

            session.Score = s.Score;
            session._combo.Restore(s.Combo, s.MovesSinceClear);
            session.ReviveUsed = s.ReviveUsed;
            session.MovesMade = s.MovesMade;
            session.State = s.State;
            source.RngState = s.RngState;
            return session;
        }

        private void Fill(Piece[] pieces)
        {
            for (int i = 0; i < _tray.Length; i++) _tray[i] = i < pieces.Length ? pieces[i] : (Piece?)null;
        }

        /// <summary>Moves to AwaitingRevive (or Ended once the revive is spent) when no tray piece fits.</summary>
        private bool CheckGameOver()
        {
            foreach (var piece in _tray)
                if (piece.HasValue && Board.CanPlaceAnywhere(piece.Value.Shape)) return false;

            SetState(ReviveUsed ? SessionState.Ended : SessionState.AwaitingRevive);
            return true;
        }

        private void SetState(SessionState state)
        {
            if (State == state) return;
            State = state;
            StateChanged?.Invoke(state);
        }
    }
}
