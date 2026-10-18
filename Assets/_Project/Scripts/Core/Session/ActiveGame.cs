using System;

namespace BlockLeague.Core
{
    /// <summary>
    /// A saved unfinished game: the snapshot plus what is needed to rebuild its tray source exactly
    /// (the assist level drives how the shared random stream is consumed).
    /// </summary>
    [Serializable]
    public sealed class ActiveGame
    {
        public GameSnapshot Snapshot;
        public float AssistLevel;
        public bool IsTutorial;
    }
}
