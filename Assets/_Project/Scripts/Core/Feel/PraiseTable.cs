namespace BlockLeague.Core
{
    public static class PraiseTable
    {
        public const string CleanSheet = "CLEAN SHEET!";

        /// <summary>Praise for a move that cleared this many lines; empty below two.</summary>
        public static string ForLines(int lines)
        {
            if (lines < 2) return string.Empty;
            if (lines == 2) return "NICE PLAY!";
            if (lines == 3) return "GREAT SHOT!";
            return "UNSTOPPABLE!";
        }
    }
}
