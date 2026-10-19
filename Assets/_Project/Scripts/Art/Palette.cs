using System.Collections.Generic;

namespace BlockLeague.Art
{
    /// <summary>The Plan 5A colours (spec section 3) and the cosmetic ids the art is keyed by.</summary>
    public static class Palette
    {
        public static readonly ArtColor Navy = ArtColor.FromHex("#1B2350");
        public static readonly ArtColor NavyDark = ArtColor.FromHex("#141A3C");
        public static readonly ArtColor EmptyCell = ArtColor.FromHex("#232C5E").WithAlpha(235);   // 92%
        public static readonly ArtColor Panel = ArtColor.FromHex("#2A3470");
        public static readonly ArtColor Gold = ArtColor.FromHex("#FFC531");
        public static readonly ArtColor GoldShade = ArtColor.FromHex("#C99400");
        public static readonly ArtColor Green = ArtColor.FromHex("#3BD16F");
        public static readonly ArtColor GreenShade = ArtColor.FromHex("#22994C");
        public static readonly ArtColor Blue = ArtColor.FromHex("#2F8CFF");
        public static readonly ArtColor BlueShade = ArtColor.FromHex("#1A5EC0");
        public static readonly ArtColor Red = ArtColor.FromHex("#F04A3E");
        public static readonly ArtColor RedShade = ArtColor.FromHex("#B02A21");
        public static readonly ArtColor Text = ArtColor.FromHex("#FFFFFF");
        public static readonly ArtColor TextMuted = ArtColor.FromHex("#B9C0E6");
        public static readonly ArtColor Crescent = ArtColor.FromHex("#E24B4A");

        /// <summary>Neon skin block body.</summary>
        public static readonly ArtColor NeonBody = ArtColor.FromHex("#0E1230");

        /// <summary>Sport body colours in sport order: Football, Basketball, Tennis, Volleyball, Baseball.</summary>
        public static readonly IReadOnlyList<ArtColor> Sports = new[]
        {
            ArtColor.FromHex("#3BC46A"),
            ArtColor.FromHex("#FF8A1F"),
            ArtColor.FromHex("#FFD23F"),
            ArtColor.FromHex("#2F8CFF"),
            ArtColor.FromHex("#F04A3E"),
        };

        public static readonly IReadOnlyList<string> SkinIds = new[]
        {
            "blocks_classic", "blocks_neon", "blocks_retro", "blocks_gold",
        };

        public static readonly IReadOnlyList<string> FieldIds = new[]
        {
            "field_grass", "field_hardwood", "field_clay", "field_night",
        };

        /// <summary>Screen background tone behind a field (spec 4.3); unknown id gives <see cref="Navy"/>.</summary>
        public static ArtColor FieldBackground(string fieldId)
        {
            switch (fieldId)
            {
                case "field_hardwood": return ArtColor.FromHex("#24203F");
                case "field_clay": return ArtColor.FromHex("#2A1F3A");
                case "field_night": return ArtColor.FromHex("#0E1430");
                default: return Navy;
            }
        }
    }
}
