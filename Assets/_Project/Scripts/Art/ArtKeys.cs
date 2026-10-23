namespace BlockLeague.Art
{
    /// <summary>Names of the generated sprites, shared by the generator and the game's art library.</summary>
    public static class ArtKeys
    {
        public const string CellEmpty = "board/cell";
        public const string BoardFrame = "board/frame";
        public const string LineGlow = "board/glow";
        public const string Panel = "ui/panel";
        public const string Card = "ui/card";
        public const string Pill = "ui/pill";
        public const string Circle = "ui/circle";
        public const string LogoMark = "logo/mark";
        public const string SplashSmoke = "splash/smoke";
        public const string SplashCrescent = "splash/crescent";

        /// <summary>Button colours: green, blue, red, gold, gray.</summary>
        public static string Button(string color) => $"ui/button_{color}";

        public static string Block(string skinId, int sport) => $"block/{skinId}/{sport}";

        /// <summary>A sport ball on its own (no block behind it), for the celebration motions. Sport order: Football, Basketball, Tennis, Volleyball, Baseball.</summary>
        public static string Ball(int sport) => $"ball/{sport}";

        public static string Field(string fieldId) => $"field/{fieldId}";

        /// <summary>Icon names: coin, coins, crown, gear, pause, play, home, restart, heart, lock, check, close, ad, gift, sound, music, vibrate.</summary>
        public static string Icon(string name) => $"icon/{name}";

        /// <summary>Effect sprite names: spark, star, confetti_a, confetti_b, confetti_c, dust, trail, net, hoop, flash, ring.</summary>
        public static string Fx(string name) => $"fx/{name}";
    }
}
