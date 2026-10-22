using System;

namespace BlockLeague.Art
{
    /// <summary>Draws the 1024 px board floors (spec 4.3). All textures use a fixed seed, so output is deterministic.</summary>
    public static class FieldPainter
    {
        const float Recede = 0.15f;
        const uint Seed = 20261020u;

        static readonly ArtColor LineWhite = ArtColor.White.WithAlpha(215);

        /// <param name="fieldId">field_grass, field_hardwood, field_clay or field_night; anything else draws grass.</param>
        public static RgbaCanvas Paint(string fieldId, int size = 1024)
        {
            var c = new RgbaCanvas(size, size);
            float k = size / 1024f;
            switch (fieldId)
            {
                case "field_hardwood": Hardwood(c, k); break;
                case "field_clay": Clay(c, k); break;
                case "field_night": Night(c, k); break;
                default: Grass(c, k); break;
            }
            // The floor sits behind the blocks: pull colours (lines included, they are already drawn) a little toward dark navy; the blocks carry the contrast.
            c.BlendToward(Palette.NavyDark, Recede);
            return c;
        }

        static void Grass(RgbaCanvas c, float k)
        {
            Stripes(c, k, ArtColor.FromHex("#3E8E3A"), ArtColor.FromHex("#47A043"));
            PitchLines(c, k, LineWhite);
        }

        static void Night(RgbaCanvas c, float k)
        {
            Stripes(c, k, ArtColor.FromHex("#245C34"), ArtColor.FromHex("#2E7342"));
            PitchLines(c, k, ArtColor.White.WithAlpha(120));
            // Two light cones from the top corners toward the pitch.
            Cone(c, k, 0f, 1024f, 640f, 560f, 330f, 300f);
            Cone(c, k, 1024f, 1024f, 384f, 560f, 694f, 300f);
        }

        static void Stripes(RgbaCanvas c, float k, ArtColor a, ArtColor b)
        {
            for (int i = 0; i < 8; i++)
                c.FillRect(i * 128f * k, 0, 128f * k, 1024f * k, i % 2 == 0 ? a : b);
        }

        static void PitchLines(RgbaCanvas c, float k, ArtColor line)
        {
            float t = 8f * k;
            Outline(c, 48f * k, 48f * k, 928f * k, 928f * k, t, line);
            c.FillRect(48f * k, 512f * k - t / 2f, 928f * k, t, line);
            c.StrokeCircle(512f * k, 512f * k, 150f * k, t, line);
            c.FillCircle(512f * k, 512f * k, 14f * k, line);
        }

        /// <summary>A soft light cone: nested translucent triangles from the apex to two far points, plus a glow at the apex.</summary>
        static void Cone(RgbaCanvas c, float k, float ax, float ay, float bx, float by, float cx, float cy)
        {
            var light = ArtColor.FromHex("#FFF3B0");
            float mx = (bx + cx) / 2f, my = (by + cy) / 2f;
            for (int i = 0; i < 4; i++)
            {
                float f = 1f - i * 0.22f;
                var pts = new (float, float)[]
                {
                    (ax * k, ay * k),
                    ((mx + (bx - mx) * f) * k, (my + (by - my) * f) * k),
                    ((mx + (cx - mx) * f) * k, (my + (cy - my) * f) * k),
                };
                c.FillPolygon(pts, light.WithAlpha(34));
            }
            for (int i = 0; i < 5; i++)
                c.FillCircle(ax * k, ay * k, (80f - i * 14f) * k, light.WithAlpha(70));
        }

        static void Hardwood(RgbaCanvas c, float k)
        {
            var a = ArtColor.FromHex("#C98A4B");
            var b = ArtColor.FromHex("#B97A3C");
            var seam = ArtColor.FromHex("#8A5624").WithAlpha(150);
            for (int row = 0; row < 16; row++)
            {
                float y = row * 64f * k;
                var baseCol = row % 2 == 0 ? a : b;
                int offset = (row * 137) % 400;
                for (int seg = -1; seg < 3; seg++)
                {
                    float x0 = seg * 400f + offset;
                    float cl0 = Math.Max(0f, x0), cl1 = Math.Min(1024f, x0 + 400f);
                    if (cl1 <= cl0) continue;
                    // Each plank gets a stable brightness wobble so the floor does not look printed.
                    float tone = (Hash(row, seg + 1) % 100) / 100f * 0.08f - 0.04f;
                    var col = tone >= 0f ? baseCol.Lighten(tone) : baseCol.Darken(-tone);
                    c.FillRect(cl0 * k, y, (cl1 - cl0) * k, 64f * k, col);
                    if (x0 > 0f) c.FillRect(x0 * k, y, 2f * k, 64f * k, seam);
                }
                c.FillRect(0, y, 1024f * k, 2f * k, seam);
            }
            // Painted keys at both ends, centre circle and the light court lines.
            var paint = ArtColor.FromHex("#E8742A").WithAlpha(120);
            var line = ArtColor.FromHex("#FFF1D6").WithAlpha(230);
            float t = 8f * k;
            c.FillRect(352f * k, 48f * k, 320f * k, 300f * k, paint);
            c.FillRect(352f * k, 676f * k, 320f * k, 300f * k, paint);
            Outline(c, 48f * k, 48f * k, 928f * k, 928f * k, t, line);
            Outline(c, 352f * k, 48f * k, 320f * k, 300f * k, t, line);
            Outline(c, 352f * k, 676f * k, 320f * k, 300f * k, t, line);
            c.StrokeCircle(512f * k, 348f * k, 80f * k, t, line);
            c.StrokeCircle(512f * k, 676f * k, 80f * k, t, line);
            c.FillRect(48f * k, 512f * k - t / 2f, 928f * k, t, line);
            c.StrokeCircle(512f * k, 512f * k, 70f * k, t, line);
        }

        static void Clay(RgbaCanvas c, float k)
        {
            var baseCol = ArtColor.FromHex("#C8643B");
            c.Clear(baseCol);
            // Mottled soil: 8 px cells with a stable tone shift.
            const int cell = 8;
            const int n = 1024 / cell;
            for (int cy = 0; cy < n; cy++)
                for (int cx = 0; cx < n; cx++)
                {
                    int h = Hash(cx, cy) % 100;
                    if (h < 35) continue;                   // a third of the cells keep the base tone
                    float tone = ((h - 35) / 65f) * 0.12f;
                    var col = h % 2 == 0 ? baseCol.Lighten(tone) : baseCol.Darken(tone);
                    c.FillRect(cx * cell * k, cy * cell * k, cell * k, cell * k, col);
                }
            // Fine grit.
            for (int i = 0; i < 700; i++)
            {
                float x = Hash(i, 11) % 1024, y = Hash(i, 29) % 1024;
                float r = 1.5f + Hash(i, 47) % 3;
                c.FillCircle(x * k, y * k, r * k, (i % 3 == 0 ? baseCol.Lighten(0.2f) : baseCol.Darken(0.18f)).WithAlpha(150));
            }
            // Tennis lines: outer court, singles sidelines, service lines, centre service line.
            float t = 8f * k;
            var line = ArtColor.White.WithAlpha(235);
            Outline(c, 80f * k, 80f * k, 864f * k, 864f * k, t, line);
            c.FillRect(176f * k, 80f * k, t, 864f * k, line);
            c.FillRect(848f * k - t, 80f * k, t, 864f * k, line);
            c.FillRect(176f * k, 300f * k, 672f * k, t, line);
            c.FillRect(176f * k, 724f * k - t, 672f * k, t, line);
            c.FillRect(512f * k - t / 2f, 300f * k, t, 424f * k, line);
            c.FillRect(80f * k, 512f * k - t / 2f, 864f * k, t, line.WithAlpha(150));    // the net, as a faint line
        }

        /// <summary>Square-cornered outline drawn inside the rect, as four non-overlapping bars (cheap, and translucent lines do not double up).</summary>
        static void Outline(RgbaCanvas c, float x, float y, float w, float h, float t, ArtColor line)
        {
            c.FillRect(x, y, w, t, line);
            c.FillRect(x, y + h - t, w, t, line);
            c.FillRect(x, y + t, t, h - 2 * t, line);
            c.FillRect(x + w - t, y + t, t, h - 2 * t, line);
        }

        /// <summary>Stable non-negative hash of two ints and the fixed seed.</summary>
        static int Hash(int a, int b)
        {
            unchecked
            {
                uint h = Seed;
                h = (h ^ (uint)a) * 16777619u;
                h = (h ^ (uint)b) * 16777619u;
                h ^= h >> 13;
                h *= 0x5bd1e995u;
                h ^= h >> 15;
                return (int)(h & 0x7fffffff);
            }
        }
    }
}
