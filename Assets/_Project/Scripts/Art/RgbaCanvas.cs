using System;
using System.Collections.Generic;

namespace BlockLeague.Art
{
    /// <summary>
    /// A software RGBA canvas. Pixel coordinates, origin bottom-left, y up. Every shape is
    /// anti-aliased with 4x4 supersampled coverage and alpha-composited "over" the existing
    /// pixels; anything outside the canvas is clipped.
    /// </summary>
    public sealed class RgbaCanvas
    {
        const int Ss = 4;                       // supersamples per axis
        const int CurveSegments = 48;

        readonly byte[] _px;                    // bottom-up rows, RGBA

        public int Width { get; }
        public int Height { get; }

        public RgbaCanvas(int width, int height)
        {
            if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            Width = width;
            Height = height;
            _px = new byte[width * height * 4];
        }

        /// <summary>A canvas holding <paramref name="rgba"/> (width x height x 4 bytes, first row = top of the image).</summary>
        public static RgbaCanvas FromRgbaTopDown(byte[] rgba, int width, int height)
        {
            if (rgba == null || rgba.Length != width * height * 4) throw new ArgumentException("Pixel data does not match the size.", nameof(rgba));
            var c = new RgbaCanvas(width, height);
            int stride = width * 4;
            for (int y = 0; y < height; y++)
                Buffer.BlockCopy(rgba, y * stride, c._px, (height - 1 - y) * stride, stride);
            return c;
        }

        /// <summary>Makes every pixel of the rectangle (bottom-left x,y; clipped to the canvas) fully transparent.</summary>
        public void ClearRect(int x, int y, int w, int h)
        {
            for (int py = Math.Max(0, y); py < Math.Min(Height, y + h); py++)
                for (int px = Math.Max(0, x); px < Math.Min(Width, x + w); px++)
                    Array.Clear(_px, (py * Width + px) * 4, 4);
        }

        /// <summary>Makes everything outside the circle transparent, with a one pixel soft edge (the pixels inside are untouched).</summary>
        public void ClipToCircle(float cx, float cy, float radius)
        {
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float keep = Math.Max(0f, Math.Min(1f, radius - (float)Math.Sqrt(dx * dx + dy * dy) + 0.5f));
                    if (keep >= 1f) continue;
                    int i = (y * Width + x) * 4 + 3;
                    _px[i] = (byte)(_px[i] * keep + 0.5f);
                }
        }

        public ArtColor Get(int x, int y)
        {
            int i = Index(x, y);
            return new ArtColor(_px[i], _px[i + 1], _px[i + 2], _px[i + 3]);
        }

        /// <summary>Blends every pixel's colour toward <paramref name="toward"/> by t (alpha stays).</summary>
        public void BlendToward(ArtColor toward, float t)
        {
            for (int i = 0; i < _px.Length; i += 4)
            {
                _px[i] = (byte)(_px[i] + (toward.R - _px[i]) * t + 0.5f);
                _px[i + 1] = (byte)(_px[i + 1] + (toward.G - _px[i + 1]) * t + 0.5f);
                _px[i + 2] = (byte)(_px[i + 2] + (toward.B - _px[i + 2]) * t + 0.5f);
            }
        }

        public void Clear(ArtColor c)
        {
            for (int i = 0; i < _px.Length; i += 4)
            {
                _px[i] = c.R;
                _px[i + 1] = c.G;
                _px[i + 2] = c.B;
                _px[i + 3] = c.A;
            }
        }

        public void FillRect(float x, float y, float w, float h, ArtColor c)
        {
            Paint(x, y, x + w, y + h, (px, py) => px >= x && px < x + w && py >= y && py < y + h, (px, py) => c,
                (ix, iy) => ix >= x && ix + 1 <= x + w && iy >= y && iy + 1 <= y + h);
        }

        public void FillVerticalGradient(float x, float y, float w, float h, ArtColor bottom, ArtColor top)
        {
            Paint(x, y, x + w, y + h,
                (px, py) => px >= x && px < x + w && py >= y && py < y + h,
                (px, py) => ArtColor.Lerp(bottom, top, h > 0f ? (py - y) / h : 0f));
        }

        public void FillRoundedRect(float x, float y, float w, float h, float radius, ArtColor c)
        {
            Paint(x, y, x + w, y + h, (px, py) => InRoundedRect(px, py, x, y, w, h, radius), (px, py) => c);
        }

        /// <summary>Outline drawn inside the rectangle bounds: the ring between the rect and the rect inset by <paramref name="thickness"/>.</summary>
        public void StrokeRoundedRect(float x, float y, float w, float h, float radius, float thickness, ArtColor c)
        {
            float t = thickness;
            float ir = Math.Max(0f, radius - t);
            Paint(x, y, x + w, y + h,
                (px, py) => InRoundedRect(px, py, x, y, w, h, radius)
                            && !InRoundedRect(px, py, x + t, y + t, w - 2 * t, h - 2 * t, ir),
                (px, py) => c);
        }

        public void FillCircle(float cx, float cy, float r, ArtColor c)
        {
            float r2 = r * r;
            Paint(cx - r, cy - r, cx + r, cy + r,
                (px, py) => (px - cx) * (px - cx) + (py - cy) * (py - cy) <= r2, (px, py) => c);
        }

        /// <summary>Ring centred on the radius <paramref name="r"/>, <paramref name="thickness"/> wide.</summary>
        public void StrokeCircle(float cx, float cy, float r, float thickness, ArtColor c)
        {
            float lo = Math.Max(0f, r - thickness / 2f), hi = r + thickness / 2f;
            float lo2 = lo * lo, hi2 = hi * hi;
            Paint(cx - hi, cy - hi, cx + hi, cy + hi, (px, py) =>
            {
                float d2 = (px - cx) * (px - cx) + (py - cy) * (py - cy);
                return d2 >= lo2 && d2 <= hi2;
            }, (px, py) => c);
        }

        /// <summary>Fills a polygon (even-odd rule).</summary>
        public void FillPolygon(IReadOnlyList<(float X, float Y)> points, ArtColor c)
        {
            int n = points.Count;
            if (n < 3) return;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                minX = Math.Min(minX, points[i].X);
                maxX = Math.Max(maxX, points[i].X);
                minY = Math.Min(minY, points[i].Y);
                maxY = Math.Max(maxY, points[i].Y);
            }
            Paint(minX, minY, maxX, maxY, (px, py) =>
            {
                bool inside = false;
                for (int i = 0, j = n - 1; i < n; j = i++)
                {
                    var a = points[i];
                    var b = points[j];
                    if ((a.Y > py) != (b.Y > py) && px < (b.X - a.X) * (py - a.Y) / (b.Y - a.Y) + a.X)
                        inside = !inside;
                }
                return inside;
            }, (px, py) => c);
        }

        /// <summary>Round-capped line. With <paramref name="dash"/> &gt; 0 it alternates dash-long drawn and gap segments.</summary>
        public void Line(float x0, float y0, float x1, float y1, float thickness, ArtColor c, float dash = 0f)
        {
            Stroke(new[] { (x0, y0), (x1, y1) }, thickness, c, dash);
        }

        /// <summary>Quadratic bezier stroke (control point cx,cy); dashing as in <see cref="Line"/>.</summary>
        public void Curve(float x0, float y0, float cx, float cy, float x1, float y1, float thickness, ArtColor c, float dash = 0f)
        {
            var pts = new (float, float)[CurveSegments + 1];
            for (int i = 0; i <= CurveSegments; i++)
            {
                float t = (float)i / CurveSegments, u = 1f - t;
                pts[i] = (u * u * x0 + 2 * u * t * cx + t * t * x1, u * u * y0 + 2 * u * t * cy + t * t * y1);
            }
            Stroke(pts, thickness, c, dash);
        }

        /// <summary>Composites <paramref name="source"/> over this canvas with its bottom-left at (x, y).</summary>
        public void Draw(RgbaCanvas source, int x, int y)
        {
            for (int sy = 0; sy < source.Height; sy++)
            {
                int dy = y + sy;
                if (dy < 0 || dy >= Height) continue;
                for (int sx = 0; sx < source.Width; sx++)
                {
                    int dx = x + sx;
                    if (dx < 0 || dx >= Width) continue;
                    Blend(dx, dy, source.Get(sx, sy), 1f);
                }
            }
        }

        public RgbaCanvas ScaleNearest(int factor)
        {
            if (factor < 1) throw new ArgumentOutOfRangeException(nameof(factor));
            var r = new RgbaCanvas(Width * factor, Height * factor);
            for (int y = 0; y < r.Height; y++)
                for (int x = 0; x < r.Width; x++)
                    Buffer.BlockCopy(_px, Index(x / factor, y / factor), r._px, r.Index(x, y), 4);
            return r;
        }

        /// <summary>Pixels as RGBA bytes, first row = top of the image.</summary>
        public byte[] ToRgbaTopDown()
        {
            var o = new byte[_px.Length];
            int stride = Width * 4;
            for (int y = 0; y < Height; y++)
                Buffer.BlockCopy(_px, (Height - 1 - y) * stride, o, y * stride, stride);
            return o;
        }

        int Index(int x, int y)
        {
            if (x < 0 || x >= Width || y < 0 || y >= Height) throw new ArgumentOutOfRangeException();
            return (y * Width + x) * 4;
        }

        static bool InRoundedRect(float px, float py, float x, float y, float w, float h, float radius)
        {
            if (w <= 0f || h <= 0f) return false;
            if (px < x || px >= x + w || py < y || py >= y + h) return false;
            float r = Math.Min(radius, Math.Min(w, h) / 2f);
            if (r <= 0f) return true;
            float dx = Math.Max(Math.Max(x + r - px, px - (x + w - r)), 0f);
            float dy = Math.Max(Math.Max(y + r - py, py - (y + h - r)), 0f);
            return dx * dx + dy * dy <= r * r;
        }

        void Stroke(IReadOnlyList<(float X, float Y)> pts, float thickness, ArtColor c, float dash)
        {
            float half = thickness / 2f;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            var cum = new float[pts.Count];
            for (int i = 0; i < pts.Count; i++)
            {
                minX = Math.Min(minX, pts[i].X);
                maxX = Math.Max(maxX, pts[i].X);
                minY = Math.Min(minY, pts[i].Y);
                maxY = Math.Max(maxY, pts[i].Y);
                if (i > 0)
                {
                    float sx = pts[i].X - pts[i - 1].X, sy = pts[i].Y - pts[i - 1].Y;
                    cum[i] = cum[i - 1] + (float)Math.Sqrt(sx * sx + sy * sy);
                }
            }
            var segMinX = new float[pts.Count];
            var segMaxX = new float[pts.Count];
            var segMinY = new float[pts.Count];
            var segMaxY = new float[pts.Count];
            for (int i = 1; i < pts.Count; i++)
            {
                segMinX[i] = Math.Min(pts[i - 1].X, pts[i].X) - half;
                segMaxX[i] = Math.Max(pts[i - 1].X, pts[i].X) + half;
                segMinY[i] = Math.Min(pts[i - 1].Y, pts[i].Y) - half;
                segMaxY[i] = Math.Max(pts[i - 1].Y, pts[i].Y) + half;
            }
            Paint(minX - half, minY - half, maxX + half, maxY + half, (px, py) =>
            {
                float best = float.MaxValue, bestLen = 0f;
                for (int i = 1; i < pts.Count; i++)
                {
                    // A segment whose padded bounding box misses the sample cannot be within reach (or nearest).
                    if (px < segMinX[i] || px > segMaxX[i] || py < segMinY[i] || py > segMaxY[i]) continue;
                    float ax = pts[i - 1].X, ay = pts[i - 1].Y;
                    float vx = pts[i].X - ax, vy = pts[i].Y - ay;
                    float len2 = vx * vx + vy * vy;
                    float t = len2 > 0f ? ((px - ax) * vx + (py - ay) * vy) / len2 : 0f;
                    t = t < 0f ? 0f : (t > 1f ? 1f : t);
                    float qx = ax + vx * t - px, qy = ay + vy * t - py;
                    float d2 = qx * qx + qy * qy;
                    if (d2 < best)
                    {
                        best = d2;
                        bestLen = cum[i - 1] + (float)Math.Sqrt(len2) * t;
                    }
                }
                if (best > half * half) return false;
                if (dash <= 0f) return true;
                return bestLen % (dash * 2f) < dash;
            }, (px, py) => c);
        }

        /// <summary>
        /// Visits every pixel in the bounding box, estimates coverage from a 4x4 grid of sample
        /// points, and composites the colour (taken at the pixel centre) with that coverage.
        /// </summary>
        void Paint(float minX, float minY, float maxX, float maxY, Func<float, float, bool> inside, Func<float, float, ArtColor> color,
            Func<int, int, bool> fullyCovered = null)
        {
            int x0 = Math.Max(0, (int)Math.Floor(minX)), x1 = Math.Min(Width - 1, (int)Math.Ceiling(maxX));
            int y0 = Math.Max(0, (int)Math.Floor(minY)), y1 = Math.Min(Height - 1, (int)Math.Ceiling(maxY));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    // Pixels the shape covers completely need no sampling (same result as 16 of 16 hits).
                    if (fullyCovered != null && fullyCovered(x, y))
                    {
                        Blend(x, y, color(x + 0.5f, y + 0.5f), 1f);
                        continue;
                    }
                    int hits = 0;
                    for (int sy = 0; sy < Ss; sy++)
                        for (int sx = 0; sx < Ss; sx++)
                            if (inside(x + (sx + 0.5f) / Ss, y + (sy + 0.5f) / Ss)) hits++;
                    if (hits == 0) continue;
                    Blend(x, y, color(x + 0.5f, y + 0.5f), hits / (float)(Ss * Ss));
                }
            }
        }

        /// <summary>Straight-alpha "over": the source alpha is scaled by <paramref name="coverage"/>.</summary>
        void Blend(int x, int y, ArtColor s, float coverage)
        {
            float sa = s.A / 255f * coverage;
            if (sa <= 0f) return;
            int i = Index(x, y);
            float da = _px[i + 3] / 255f;
            float oa = sa + da * (1f - sa);
            for (int k = 0; k < 3; k++)
            {
                float sc = k == 0 ? s.R : (k == 1 ? s.G : s.B);
                float v = (sc * sa + _px[i + k] * da * (1f - sa)) / oa;
                _px[i + k] = (byte)(v + 0.5f);
            }
            _px[i + 3] = (byte)(oa * 255f + 0.5f);
        }
    }
}
