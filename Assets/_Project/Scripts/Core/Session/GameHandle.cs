namespace BlockLeague.Core
{
    /// <summary>A running game together with the settings it was created with.</summary>
    public sealed class GameHandle
    {
        public GameSession Session { get; }
        public float AssistLevel { get; }
        public bool IsTutorial { get; }

        public GameHandle(GameSession session, float assistLevel, bool isTutorial)
        {
            Session = session;
            AssistLevel = assistLevel;
            IsTutorial = isTutorial;
        }

        public ActiveGame Capture() => new ActiveGame
        {
            Snapshot = Session.ToSnapshot(),
            AssistLevel = AssistLevel,
            IsTutorial = IsTutorial,
        };
    }
}
