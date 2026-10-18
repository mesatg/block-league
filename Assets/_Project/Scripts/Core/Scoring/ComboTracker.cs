namespace BlockLeague.Core
{
    /// <summary>Counts consecutive clearing moves; the combo survives a short run of non-clearing moves.</summary>
    public sealed class ComboTracker
    {
        private readonly ScoringConfig _config;

        public int Combo { get; private set; }
        public int MovesSinceClear { get; private set; }

        public float Multiplier => Combo <= 1 ? 1f : 1f + _config.ComboStep * (Combo - 1);

        public ComboTracker(ScoringConfig config)
        {
            _config = config;
        }

        public void Register(bool cleared)
        {
            if (cleared)
            {
                Combo++;
                MovesSinceClear = 0;
                return;
            }

            MovesSinceClear++;
            if (MovesSinceClear >= _config.ComboResetAfterMoves) Combo = 0;
        }

        public void Restore(int combo, int movesSinceClear)
        {
            Combo = combo;
            MovesSinceClear = movesSinceClear;
        }
    }
}
