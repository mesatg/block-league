using System;

namespace BlockLeague.Art
{
    /// <summary>Draws a block sprite: skin body plus the sport ball icon, centred.</summary>
    public static class BlockPainter
    {
        /// <param name="skinId">blocks_classic, blocks_neon, blocks_retro or blocks_gold; anything else draws Classic.</param>
        /// <param name="body">The sport's body colour.</param>
        public static RgbaCanvas Paint(string skinId, int sport, ArtColor body, int size = 128)
        {
            // The body is shrunk so a dark outline ring and a soft drop shadow fit inside the sprite: the block
            // separates from any field. Body, ring and ball all share the sprite centre.
            int bs = (int)Math.Round(size * 0.875f);
            int off = (size - bs) / 2;
            int ring = Math.Max(1, (int)Math.Round(size * 0.016f));
            int drop = Math.Max(1, (int)Math.Round(size * 0.03f));
            var c = new RgbaCanvas(size, size);
            // The retro body is square, so its ring and shadow follow it (a rounded ring would leave the corners bare).
            float r = skinId == "blocks_retro" ? 1f : bs * 0.16f;
            var shadow = ArtColor.FromHex("#05081C");
            c.FillRoundedRect(off - ring + 1, off - ring - drop, bs + 2 * ring - 2, bs + 2 * ring, r + ring, shadow.WithAlpha(60));
            c.FillRoundedRect(off - ring, off - ring - drop + 1, bs + 2 * ring, bs + 2 * ring - 1, r + ring, shadow.WithAlpha(90));
            c.FillRoundedRect(off - ring, off - ring, bs + 2 * ring, bs + 2 * ring, r + ring, shadow.WithAlpha(235));
            c.Draw(PaintBody(skinId, sport, body, bs), off, off);
            return c;
        }

        static RgbaCanvas PaintBody(string skinId, int sport, ArtColor body, int size)
        {
            var c = new RgbaCanvas(size, size);
            float s = size;
            float mid = s / 2f;
            float ballR = s * 0.225f;                 // ball diameter is ~45% of the block
            switch (skinId)
            {
                case "blocks_neon":
                    Neon(c, s, body);
                    BallPainter.Paint(c, sport, mid, mid, s * 0.26f, BallStyle.LineArt, body.Lighten(0.3f));
                    break;
                case "blocks_retro":
                    Retro(c, s, body);
                    BallPainter.Paint(c, sport, mid, mid, s * 0.25f, BallStyle.Pixel, ArtColor.White);
                    break;
                case "blocks_gold":
                    Bevel(c, s, Palette.Gold);
                    BallPainter.Paint(c, sport, mid, mid, s * 0.26f, BallStyle.Solid, body);
                    break;
                default:
                    Bevel(c, s, body);
                    BallPainter.Paint(c, sport, mid, mid, ballR, BallStyle.Natural, ArtColor.White);
                    break;
            }
            return c;
        }

        /// <summary>Rounded body with a light top edge and a dark bottom edge.</summary>
        static void Bevel(RgbaCanvas c, float s, ArtColor body)
        {
            float r = s * 0.16f, edge = s * 0.06f;
            c.FillRoundedRect(0, 0, s, s, r, body.Darken(0.25f));
            c.FillRoundedRect(0, edge, s, s - edge, r, body.Lighten(0.35f));
            c.FillRoundedRect(edge * 0.8f, edge, s - edge * 1.6f, s - edge * 1.8f, r * 0.8f, body);
        }

        /// <summary>Dark body, thick bright border, soft halo just inside it.</summary>
        static void Neon(RgbaCanvas c, float s, ArtColor border)
        {
            float r = s * 0.16f, t = s * 0.06f;
            c.FillRoundedRect(0, 0, s, s, r, Palette.NeonBody);
            for (int i = 0; i < 6; i++)
            {
                float inset = t + i * s * 0.014f;
                c.StrokeRoundedRect(inset, inset, s - 2 * inset, s - 2 * inset, Math.Max(0f, r - inset), s * 0.014f, border.WithAlpha((byte)(90 - i * 14)));
            }
            c.StrokeRoundedRect(0, 0, s, s, r, t, border);
        }

        /// <summary>Square corners, light top/left and dark bottom/right pixel bevel (one bevel pixel = 1/16 of the block).</summary>
        static void Retro(RgbaCanvas c, float s, ArtColor body)
        {
            float p = s / 16f;
            c.FillRect(0, 0, s, s, body.Darken(0.3f));
            c.FillRect(0, p, s - p, s - p, body.Lighten(0.35f));
            c.FillRect(p, p, s - 2 * p, s - 2 * p, body);
        }
    }
}
