namespace BlockLeague.Art
{
    /// <summary>Stable content hash of a canvas, used to prove generation is deterministic.</summary>
    public static class ArtHash
    {
        /// <summary>FNV-1a 64 over the top-down RGBA bytes, as 16 lowercase hex digits.</summary>
        public static string Of(RgbaCanvas canvas)
        {
            ulong hash = 14695981039346656037UL;
            foreach (byte b in canvas.ToRgbaTopDown())
            {
                hash ^= b;
                hash *= 1099511628211UL;
            }
            return hash.ToString("x16");
        }
    }
}
