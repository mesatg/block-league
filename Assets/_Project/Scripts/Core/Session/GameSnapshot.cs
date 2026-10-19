using System;

namespace BlockLeague.Core
{
    /// <summary>
    /// A resumable copy of a game in progress. Public fields so JsonUtility can serialize it.
    /// An empty tray slot has a null shape id and sport -1.
    /// </summary>
    [Serializable]
    public sealed class GameSnapshot
    {
        public int Width;
        public int Height;
        public int[] Cells;
        public string[] TrayShapeIds;
        public int[] TraySports;
        public int Score;
        public int Combo;
        public int MovesSinceClear;
        /// <summary>The ad revive is spent. Kept under its old name so earlier saves load unchanged.</summary>
        public bool ReviveUsed;
        /// <summary>Coin revives spent this game; 0 in saves made before coin revives existed.</summary>
        public int CoinRevivesUsed;
        public int MovesMade;
        public uint RngState;
        public SessionState State;
    }
}
