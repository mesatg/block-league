using BlockLeague.Core;

namespace BlockLeague.Game
{
    /// <summary>What the feel layer gets after a move: the outcome and the board as it was before the move.</summary>
    public readonly struct MoveContext
    {
        public readonly PlaceOutcome Outcome;

        /// <summary>The controller's reused snapshot of the board before the move; valid only during the event.</summary>
        public readonly Board Before;

        public MoveContext(PlaceOutcome outcome, Board before)
        {
            Outcome = outcome;
            Before = before;
        }
    }

    /// <summary>Board-side feel (place bounce, clear and revive waves). Implemented by the BoardAnimator.</summary>
    public interface IBoardFeel
    {
        /// <summary>Squash the pieces just placed.</summary>
        void Bounce();

        /// <summary>
        /// Animate the lines that were emptied. <paramref name="before"/> is the board before the move and is only valid
        /// during this call (copy what you need); the board itself already shows the true new state.
        /// <paramref name="burstStrength"/> above 0 asks for a particle burst on each cell as the wave reaches it.
        /// </summary>
        void Wave(Board before, System.Collections.Generic.IReadOnlyList<Line> lines, float delay, float burstStrength = 0f);

        /// <summary>Stop everything and leave the board showing the true state.</summary>
        void Clear();
    }
}
