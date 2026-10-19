namespace BlockLeague.Art
{
    /// <summary>The 1024 px app icon layers (spec 4.5).</summary>
    public static class AppIconPainter
    {
        public const int Size = 1024;

        /// <summary>iOS icon: navy square with a soft glow, the logo mark at 72%. Fully opaque.</summary>
        public static RgbaCanvas Ios()
        {
            var c = new RgbaCanvas(Size, Size);
            c.Clear(Palette.Navy);
            for (int i = 0; i < 5; i++)
                c.FillCircle(Size / 2f, Size / 2f, 470f - i * 70f, ArtColor.White.WithAlpha(7));
            int mark = (int)(Size * 0.72f);
            c.Draw(LogoMarkPainter.Paint(mark), (Size - mark) / 2, (Size - mark) / 2);
            return c;
        }

        /// <summary>Android adaptive foreground: the mark inside the central 66% safe zone, on transparent.</summary>
        public static RgbaCanvas AndroidForeground()
        {
            var c = new RgbaCanvas(Size, Size);
            int mark = (int)(Size * 0.62f);
            c.Draw(LogoMarkPainter.Paint(mark), (Size - mark) / 2, (Size - mark) / 2);
            return c;
        }

        public static RgbaCanvas AndroidBackground()
        {
            var c = new RgbaCanvas(Size, Size);
            c.Clear(Palette.Navy);
            return c;
        }
    }
}
