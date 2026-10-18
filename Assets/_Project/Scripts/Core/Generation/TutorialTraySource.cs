namespace BlockLeague.Core
{
    /// <summary>
    /// Returns the tutorial tray once, then delegates. A session restored from a snapshot never uses this source:
    /// the pending tutorial tray, if any, is already part of the snapshot.
    /// </summary>
    public sealed class TutorialTraySource : ITraySource
    {
        private readonly TutorialScenario _scenario;
        private readonly ITraySource _next;
        private bool _served;

        public uint RngState
        {
            get => _next.RngState;
            set => _next.RngState = value;
        }

        public TutorialTraySource(TutorialScenario scenario, ITraySource next)
        {
            _scenario = scenario;
            _next = next;
        }

        public Piece[] NextTray(Board board, bool guaranteedFit)
        {
            if (_served || guaranteedFit) return _next.NextTray(board, guaranteedFit);
            _served = true;
            return (Piece[])_scenario.FirstTray.Clone();
        }
    }
}
