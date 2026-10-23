using System;
using System.Collections.Generic;

namespace BlockLeague.Core
{
    /// <summary>
    /// One game of the All-Star rules: place → clear → score → refill → game-over check, with revives:
    /// one paid by a rewarded ad and up to <see cref="MaxCoinRevives"/> paid with rising coin costs.
    /// </summary>
    public sealed class GameSession
    {
        /// <summary>Lines a revive empties before handing out a fresh tray (spec §3.3).</summary>
        public const int ReviveClearedLines = 3;

        /// <summary>Coin revives allowed per game, on top of the single ad revive.</summary>
        public const int MaxCoinRevives = 3;

        /// <summary>Price of the 1st, 2nd and 3rd coin revive in a game.</summary>
        public static readonly int[] CoinReviveCosts = { 100, 200, 400 };

        private readonly ITraySource _source;
        private readonly ScoringConfig _scoring;
        private readonly ComboTracker _combo;
        private readonly Piece?[] _tray = new Piece?[PieceGenerator.TraySize];

        public Board Board { get; }
        public IReadOnlyList<Piece?> Tray => _tray;
        public int Score { get; private set; }
        public int Combo => _combo.Combo;
        public SessionState State { get; private set; }
        public bool AdReviveUsed { get; private set; }
        public int CoinRevivesUsed { get; private set; }
        public int MovesMade { get; private set; }
        public bool CanAdRevive => State == SessionState.AwaitingRevive && !AdReviveUsed;
        public bool CanCoinRevive => State == SessionState.AwaitingRevive && CoinRevivesUsed < MaxCoinRevives;
        public bool CanRevive => CanAdRevive || CanCoinRevive;

        /// <summary>Coins the next coin revive costs, or 0 once all of them are spent.</summary>
        public int NextCoinReviveCost => CoinRevivesUsed < MaxCoinRevives ? CoinReviveCosts[CoinRevivesUsed] : 0;

        private bool HasRevivesLeft => !AdReviveUsed || CoinRevivesUsed < MaxCoinRevives;

        public event Action<PlaceOutcome> Placed;
        public event Action<SessionState> StateChanged;

        /// <summary>Raised by a revive with the lines it emptied, once the session is playing again (before the game-over re-check).</summary>
        public event Action<IReadOnlyList<Line>> Revived;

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

        /// <summary>Spends one revive of the given kind. The caller has already shown the ad or taken the coins.</summary>
        public void Revive(ReviveSource source)
        {
            if (source == ReviveSource.Ad)
            {
                if (!CanAdRevive) return;
                AdReviveUsed = true;
            }
            else
            {
                if (!CanCoinRevive) return;
                CoinRevivesUsed++;
            }

            var cleared = new List<Line>(ReviveClearedLines);
            Board.ClearFullestLines(ReviveClearedLines, cleared); // open up the board, no points for it
            Fill(_source.NextTray(Board, true));
            SetState(SessionState.Playing);
            Revived?.Invoke(cleared);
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
                ReviveUsed = AdReviveUsed,
                CoinRevivesUsed = CoinRevivesUsed,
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
            session.AdReviveUsed = s.ReviveUsed;
            session.CoinRevivesUsed = Math.Max(0, Math.Min(MaxCoinRevives, s.CoinRevivesUsed));
            session.MovesMade = s.MovesMade;
            session.State = s.State;
            source.RngState = s.RngState;
            return session;
        }

        private void Fill(Piece[] pieces)
        {
            for (int i = 0; i < _tray.Length; i++) _tray[i] = i < pieces.Length ? pieces[i] : (Piece?)null;
        }

        /// <summary>Moves to AwaitingRevive (or Ended once every revive is spent) when no tray piece fits.</summary>
        private bool CheckGameOver()
        {
            foreach (var piece in _tray)
                if (piece.HasValue && Board.CanPlaceAnywhere(piece.Value.Shape)) return false;

            SetState(HasRevivesLeft ? SessionState.AwaitingRevive : SessionState.Ended);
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
