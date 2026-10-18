using System.Collections.Generic;
using System.Linq;

namespace BlockLeague.Core
{
    /// <summary>Weighted random pieces with uniform sports, plus the fairness rules from spec §3.4.</summary>
    public sealed class PieceGenerator : ITraySource
    {
        public const int TraySize = 3;

        // Playability (AllFit) does not depend on scoring values; defaults are enough.
        private static readonly ScoringConfig PlayabilityScoring = new ScoringConfig();

        private readonly IReadOnlyList<PieceShape> _shapes;
        private readonly PieceShape[] _bySizeDescending;
        private readonly PieceShape _single;
        private readonly int _sportCount;
        private readonly IRandom _rng;
        private readonly int _fairnessRetries;
        private readonly int _totalWeight;

        public uint RngState
        {
            get => _rng.State;
            set => _rng.State = value;
        }

        public PieceGenerator(IReadOnlyList<PieceShape> shapes, int sportCount, IRandom rng, int fairnessRetries = 20)
        {
            _shapes = shapes;
            _sportCount = sportCount;
            _rng = rng;
            _fairnessRetries = fairnessRetries;
            _totalWeight = shapes.Sum(s => s.Weight);
            _bySizeDescending = shapes.OrderByDescending(s => s.CellCount).ToArray();
            _single = shapes.OrderBy(s => s.CellCount).First();
        }

        public Piece NextPiece() => new Piece(NextShape(), _rng.Next(_sportCount));

        public Piece[] NextTray(Board board, bool guaranteedFit) =>
            guaranteedFit ? NextFittingTray(board) : NextFairTray(board);

        private Piece[] NextFairTray(Board board)
        {
            Piece[] tray = null;
            for (int attempt = 0; attempt <= _fairnessRetries; attempt++)
            {
                tray = DrawTray();
                if (tray.Any(p => board.CanPlaceAnywhere(p.Shape))) return tray;
            }

            var rescue = _bySizeDescending.FirstOrDefault(board.CanPlaceAnywhere);
            if (rescue != null) tray[0] = new Piece(rescue, _rng.Next(_sportCount));
            return tray;
        }

        /// <summary>A tray the player can play completely (all three pieces, in some order); falls back to singles.</summary>
        private Piece[] NextFittingTray(Board board)
        {
            for (int attempt = 0; attempt <= _fairnessRetries; attempt++)
            {
                var tray = new Piece[TraySize];
                for (int slot = 0; slot < TraySize; slot++) tray[slot] = NextIndividuallyFittingPiece(board);
                if (AssistEvaluator.Evaluate(board, tray, PlayabilityScoring).AllFit) return tray;
            }

            var singles = new Piece[TraySize];
            for (int slot = 0; slot < TraySize; slot++) singles[slot] = new Piece(_single, _rng.Next(_sportCount));
            return singles;
        }

        private Piece NextIndividuallyFittingPiece(Board board)
        {
            for (int attempt = 0; attempt <= _fairnessRetries; attempt++)
            {
                var piece = NextPiece();
                if (board.CanPlaceAnywhere(piece.Shape)) return piece;
            }
            return new Piece(_single, _rng.Next(_sportCount));
        }

        private Piece[] DrawTray()
        {
            var tray = new Piece[TraySize];
            for (int i = 0; i < TraySize; i++) tray[i] = NextPiece();
            return tray;
        }

        private PieceShape NextShape()
        {
            int roll = _rng.Next(_totalWeight);
            foreach (var shape in _shapes)
            {
                roll -= shape.Weight;
                if (roll < 0) return shape;
            }
            return _shapes[_shapes.Count - 1];
        }
    }
}
