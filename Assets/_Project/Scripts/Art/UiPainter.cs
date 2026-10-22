using System;

namespace BlockLeague.Art
{
    /// <summary>Draws the 128 px 9-slice UI pieces and the board pieces.</summary>
    public static class UiPainter
    {
        public const int Size = 128;
        public const int ButtonBorder = 48, PanelBorder = 48, PillBorder = 30, FrameBorder = 40;

        const float ButtonRadius = 40f;
        const float ButtonBand = 12f;

        /// <summary>Chunky rounded button: face colour on top of a 12 px darker bottom band.</summary>
        public static RgbaCanvas Button(ArtColor face, ArtColor shade)
        {
            var c = new RgbaCanvas(Size, Size);
            c.FillRoundedRect(0, 0, Size, Size, ButtonRadius, shade);
            c.FillRoundedRect(0, ButtonBand, Size, Size - ButtonBand, ButtonRadius, face);
            // Soft gloss on the upper part of the face.
            c.FillRoundedRect(10, 84, 108, 32, 16, face.Lighten(0.28f).WithAlpha(150));
            return c;
        }

        public static RgbaCanvas Panel()
        {
            var c = new RgbaCanvas(Size, Size);
            c.FillRoundedRect(0, 0, Size, Size, 36, Palette.NavyDark);
            c.FillRoundedRect(0, 8, Size, Size - 8, 36, Palette.Panel);
            c.FillRoundedRect(8, 100, 112, 20, 10, Palette.Panel.Lighten(0.12f).WithAlpha(120));
            return c;
        }

        public static RgbaCanvas Card()
        {
            var c = new RgbaCanvas(Size, Size);
            var face = Palette.Panel.Lighten(0.1f);
            c.FillRoundedRect(0, 0, Size, Size, 32, Palette.NavyDark);
            c.FillRoundedRect(0, 6, Size, Size - 6, 32, face);
            c.StrokeRoundedRect(0, 6, Size, Size - 6, 32, 3, Palette.TextMuted.WithAlpha(70));
            return c;
        }

        /// <summary>Capsule for the coin counter and labels; stretch it horizontally (left/right borders only).</summary>
        public static RgbaCanvas Pill()
        {
            var c = new RgbaCanvas(Size, Size);
            c.FillRoundedRect(0, 0, Size, Size, PillBorder, Palette.NavyDark);
            c.StrokeRoundedRect(0, 0, Size, Size, PillBorder, 4, Palette.Panel.WithAlpha(180));
            return c;
        }

        /// <summary>Plain white disc; tint it with the Image colour.</summary>
        public static RgbaCanvas Circle()
        {
            var c = new RgbaCanvas(Size, Size);
            c.FillCircle(Size / 2f, Size / 2f, Size / 2f - 1f, ArtColor.White);
            return c;
        }

        /// <summary>One empty board cell: the 50% navy tile with a thin light edge line, so the grid reads over a bright field.</summary>
        public static RgbaCanvas CellEmpty()
        {
            var c = new RgbaCanvas(Size, Size);
            c.FillRoundedRect(3, 3, Size - 6, Size - 6, 22, Palette.EmptyCell);
            c.StrokeRoundedRect(3, 3, Size - 6, Size - 6, 22, 3, ArtColor.White.WithAlpha(70));
            c.FillRoundedRect(3, 3, Size - 6, 8, 4, ArtColor.White.WithAlpha(14));
            return c;
        }

        /// <summary>Ring-shaped frame around the board; the middle is transparent.</summary>
        public static RgbaCanvas BoardFrame()
        {
            var c = new RgbaCanvas(Size, Size);
            c.StrokeRoundedRect(0, 0, Size, Size, 40, FrameBorder, Palette.NavyDark);
            c.StrokeRoundedRect(0, 0, Size, Size, 40, 5, Palette.Panel.WithAlpha(200));
            c.StrokeRoundedRect(FrameBorder - 5, FrameBorder - 5, Size - 2 * (FrameBorder - 5), Size - 2 * (FrameBorder - 5), 0, 5, Palette.NavyDark.Darken(0.4f));
            return c;
        }

        /// <summary>Horizontal soft white band that fades out above and below; stretch it over a cleared line.</summary>
        public static RgbaCanvas LineGlow()
        {
            var c = new RgbaCanvas(Size, Size);
            for (int y = 0; y < Size; y++)
            {
                float d = (y + 0.5f - Size / 2f) / 22f;
                float a = (float)Math.Exp(-d * d);
                c.FillRect(0, y, Size, 1, ArtColor.White.WithAlpha((byte)(a * 255f + 0.5f)));
            }
            return c;
        }
    }
}
