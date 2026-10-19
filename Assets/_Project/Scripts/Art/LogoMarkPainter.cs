using System;

namespace BlockLeague.Art
{
    /// <summary>The 2x2 Classic block emblem: Football and Basketball on top, Volleyball and Tennis below, transparent background.</summary>
    public static class LogoMarkPainter
    {
        public static RgbaCanvas Paint(int size)
        {
            if (size < 8) throw new ArgumentOutOfRangeException(nameof(size));
            var c = new RgbaCanvas(size, size);
            int gap = Math.Max(1, (int)Math.Round(size * 0.04f));
            int block = (size - gap) / 2;
            int lo = (size - (2 * block + gap)) / 2;           // centre the pair if size - gap is odd
            int hi = lo + block + gap;
            // (sport, x, y): y is bottom-up, so the top row sits at the larger y.
            Place(c, 0, lo, hi, block);   // Football
            Place(c, 1, hi, hi, block);   // Basketball
            Place(c, 3, lo, lo, block);   // Volleyball
            Place(c, 2, hi, lo, block);   // Tennis
            return c;
        }

        static void Place(RgbaCanvas c, int sport, int x, int y, int block)
        {
            c.Draw(BlockPainter.Paint("blocks_classic", sport, Palette.Sports[sport], block), x, y);
        }
    }
}
