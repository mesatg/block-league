using System;
using System.Collections.Generic;

namespace BlockLeague.Art
{
    /// <summary>Which Sprite Atlas packs a generated file; None means not packed (fields, app icons).</summary>
    public enum ArtAtlas { Game, Ui, None }

    /// <summary>One generated PNG: where it goes, how it is sliced and how to draw it.</summary>
    public sealed class ArtEntry
    {
        public string Key;
        /// <summary>Relative to Assets/_Project, e.g. "Art/Generated/Game/block_blocks_neon_3.png".</summary>
        public string Path;
        public ArtAtlas Atlas;
        public int BorderLeft, BorderBottom, BorderRight, BorderTop;
        public Func<RgbaCanvas> Paint;
    }

    /// <summary>The complete list of generated art. Engine-free so the tests can run it under dotnet.</summary>
    public static class ArtManifest
    {
        public const string GameFolder = "Art/Generated/Game/";
        public const string UiFolder = "Art/Generated/Ui/";
        public const string FieldFolder = "Art/Generated/Fields/";
        public const string AppIconFolder = "AppIcon/";

        public static IReadOnlyList<ArtEntry> Build(IReadOnlyList<ArtColor> sportColors)
        {
            if (sportColors == null || sportColors.Count != 5)
                throw new ArgumentException("Five sport colours are required.", nameof(sportColors));

            var list = new List<ArtEntry>();

            foreach (var skin in Palette.SkinIds)
                for (int s = 0; s < 5; s++)
                {
                    string skinId = skin;
                    int sport = s;
                    var body = sportColors[s];
                    list.Add(Entry(ArtKeys.Block(skin, s), $"{GameFolder}block_{skin}_{s}.png", ArtAtlas.Game,
                        () => BlockPainter.Paint(skinId, sport, body)));
                }

            foreach (var field in Palette.FieldIds)
            {
                string fieldId = field;
                list.Add(Entry(ArtKeys.Field(field), $"{FieldFolder}{field}.png", ArtAtlas.None,
                    () => FieldPainter.Paint(fieldId)));
            }

            const int fb = UiPainter.FrameBorder;
            list.Add(Entry(ArtKeys.CellEmpty, GameFolder + "board_cell.png", ArtAtlas.Game, UiPainter.CellEmpty));
            list.Add(Entry(ArtKeys.BoardFrame, GameFolder + "board_frame.png", ArtAtlas.Game, UiPainter.BoardFrame, fb, fb, fb, fb));
            list.Add(Entry(ArtKeys.LineGlow, GameFolder + "board_glow.png", ArtAtlas.Game, UiPainter.LineGlow));

            AddButton(list, "green", Palette.Green, Palette.GreenShade);
            AddButton(list, "blue", Palette.Blue, Palette.BlueShade);
            AddButton(list, "red", Palette.Red, Palette.RedShade);
            AddButton(list, "gold", Palette.Gold, Palette.GoldShade);
            AddButton(list, "gray", ArtColor.FromHex("#7C86B8"), ArtColor.FromHex("#555E8C"));

            const int pb = UiPainter.PanelBorder;
            list.Add(Entry(ArtKeys.Panel, UiFolder + "ui_panel.png", ArtAtlas.Ui, UiPainter.Panel, pb, pb, pb, pb));
            list.Add(Entry(ArtKeys.Card, UiFolder + "ui_card.png", ArtAtlas.Ui, UiPainter.Card, pb, pb, pb, pb));
            list.Add(Entry(ArtKeys.Pill, UiFolder + "ui_pill.png", ArtAtlas.Ui, UiPainter.Pill, UiPainter.PillBorder, 0, UiPainter.PillBorder, 0));
            list.Add(Entry(ArtKeys.Circle, UiFolder + "ui_circle.png", ArtAtlas.Ui, UiPainter.Circle));

            foreach (var icon in IconPainter.Names)
            {
                string name = icon;
                list.Add(Entry(ArtKeys.Icon(icon), $"{UiFolder}icon_{icon}.png", ArtAtlas.Ui, () => IconPainter.Paint(name)));
            }

            foreach (var fx in EffectPainter.Names)
            {
                string name = fx;
                list.Add(Entry(ArtKeys.Fx(fx), $"{GameFolder}fx_{fx}.png", ArtAtlas.Game, () => EffectPainter.Paint(name)));
            }

            for (int s = 0; s < 5; s++)
            {
                int sport = s;
                list.Add(Entry(ArtKeys.Ball(s), $"{GameFolder}ball_{s}.png", ArtAtlas.Game, () => PaintBall(sport)));
            }

            list.Add(Entry(ArtKeys.LogoMark, UiFolder + "logo_mark.png", ArtAtlas.Ui, () => LogoMarkPainter.Paint(256)));
            list.Add(Entry(ArtKeys.SplashSmoke, UiFolder + "splash_smoke.png", ArtAtlas.Ui, () => SplashPainter.Smoke()));
            list.Add(Entry(ArtKeys.SplashCrescent, UiFolder + "splash_crescent.png", ArtAtlas.Ui, () => SplashPainter.Crescent()));

            list.Add(Entry("appicon/ios", AppIconFolder + "ios.png", ArtAtlas.None, AppIconPainter.Ios));
            list.Add(Entry("appicon/android_foreground", AppIconFolder + "android_foreground.png", ArtAtlas.None, AppIconPainter.AndroidForeground));
            list.Add(Entry("appicon/android_background", AppIconFolder + "android_background.png", ArtAtlas.None, AppIconPainter.AndroidBackground));

            return list;
        }

        const int BallSize = 192;

        /// <summary>A natural-style ball filling the sprite, with the ring BallPainter draws around it, clipped to a clean circle.</summary>
        static RgbaCanvas PaintBall(int sport)
        {
            var c = new RgbaCanvas(BallSize, BallSize);
            float mid = BallSize / 2f;
            float r = mid - 2f;
            BallPainter.Paint(c, sport, mid, mid, r, BallStyle.Natural, ArtColor.White);
            c.ClipToCircle(mid, mid, r); // the football's edge patches reach past the ring
            return c;
        }

        static void AddButton(List<ArtEntry> list, string color, ArtColor face, ArtColor shade)
        {
            const int b = UiPainter.ButtonBorder;
            list.Add(Entry(ArtKeys.Button(color), $"{UiFolder}ui_button_{color}.png", ArtAtlas.Ui,
                () => UiPainter.Button(face, shade), b, b, b, b));
        }

        static ArtEntry Entry(string key, string path, ArtAtlas atlas, Func<RgbaCanvas> paint,
            int left = 0, int bottom = 0, int right = 0, int top = 0) =>
            new ArtEntry
            {
                Key = key, Path = path, Atlas = atlas, Paint = paint,
                BorderLeft = left, BorderBottom = bottom, BorderRight = right, BorderTop = top,
            };
    }
}
