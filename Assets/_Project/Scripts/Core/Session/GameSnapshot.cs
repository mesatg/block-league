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
        public bool ReviveUsed;
        public int MovesMade;
        public uint RngState;
        public SessionState State;
    }
}
