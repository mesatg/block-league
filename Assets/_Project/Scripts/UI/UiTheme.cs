using UnityEngine;

namespace BlockLeague.UI
{
    /// <summary>Colours and sizes for the placeholder UI (brand palette; final art arrives in Plan 5).</summary>
    public static class UiTheme
    {
        public static readonly Color Background = Hex(0x2C2C2A);
        public static readonly Color Panel = Hex(0x3A3A37);
        public static readonly Color PanelLight = Hex(0x4A4A46);
        public static readonly Color Text = Hex(0xF1EFE8);
        public static readonly Color Accent = Hex(0xE24B4A);
        public static readonly Color Muted = Hex(0x9C9A92);
        public static readonly Color Gold = Hex(0xF2C14E);
        public static readonly Color Positive = Hex(0x3FAE4A);
        public static readonly Color Dim = new Color(0f, 0f, 0f, 0.72f);

        public const float Padding = 48f;
        public const float ButtonHeight = 160f;
        public const float ButtonWidth = 640f;
        public const int TitleSize = 96;
        public const int BodySize = 56;
        public const int SmallSize = 40;

        private static Color Hex(int rgb) =>
            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8 & 0xFF), (byte)(rgb & 0xFF), 255);
    }
}
