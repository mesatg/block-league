using BlockLeague.Data;
using TMPro;
using UnityEngine;

namespace BlockLeague.UI
{
    public enum ButtonColor { Green, Blue, Red, Gold, Gray }

    /// <summary>Colours, fonts and sizes of the bright arcade UI (spec 3). Fonts and art may be null: TMP default font, plain colour images.</summary>
    public static class UiTheme
    {
        public static readonly Color Background = Hex(0x1B2350);
        public static readonly Color BackgroundDark = Hex(0x141A3C);
        public static readonly Color Panel = Hex(0x2A3470);
        public static readonly Color PanelLight = Hex(0x3A4690);
        public static readonly Color Text = Hex(0xFFFFFF);
        public static readonly Color Accent = Hex(0xF04A3E);
        public static readonly Color Muted = Hex(0xB9C0E6);
        public static readonly Color Gold = Hex(0xFFC531);
        public static readonly Color Positive = Hex(0x3BD16F);
        public static readonly Color Blue = Hex(0x2F8CFF);
        public static readonly Color Gray = Hex(0x7A82A8);
        public static readonly Color Dim = new Color(0f, 0f, 0f, 0.72f);

        /// <summary>Titles, buttons and the score. Set by <see cref="AppRoot"/>; null falls back to the TMP default font.</summary>
        public static TMP_FontAsset TitleFont;

        /// <summary>Body text. Set by <see cref="AppRoot"/>; null falls back to the TMP default font.</summary>
        public static TMP_FontAsset BodyFont;

        /// <summary>The generated sprites. Set by <see cref="AppRoot"/>; null gives plain colour images.</summary>
        public static ArtLibrary Art;

        public const float Padding = 48f;
        public const float ButtonHeight = 160f;
        public const float ButtonWidth = 640f;
        public const int TitleSize = 96;
        public const int BodySize = 56;
        public const int SmallSize = 40;

        /// <summary>Plain-colour stand-in for a button colour when no sprite is available.</summary>
        public static Color Of(ButtonColor color)
        {
            switch (color)
            {
                case ButtonColor.Blue: return Blue;
                case ButtonColor.Red: return Accent;
                case ButtonColor.Gold: return Gold;
                case ButtonColor.Gray: return Gray;
                default: return Positive;
            }
        }

        private static Color Hex(int rgb) =>
            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8 & 0xFF), (byte)(rgb & 0xFF), 255);
    }
}
