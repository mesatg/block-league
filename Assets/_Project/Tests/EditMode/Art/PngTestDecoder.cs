using System;
using System.IO;
using System.IO.Compression;

namespace BlockLeague.Art.Tests
{
    /// <summary>Test-only PNG reader: colour type 6, 8-bit, filter type 0 rows. Returns top-down RGBA.</summary>
    public static class PngTestDecoder
    {
        public static byte[] Decode(byte[] png, out int width, out int height)
        {
            width = ReadInt(png, 16);
            height = ReadInt(png, 20);
            var idat = new MemoryStream();
            int pos = 8;
            while (pos < png.Length)
            {
                int len = ReadInt(png, pos);
                string type = System.Text.Encoding.ASCII.GetString(png, pos + 4, 4);
                if (type == "IDAT") idat.Write(png, pos + 8, len);
                pos += 12 + len;
            }
            var data = idat.ToArray();
            var src = new MemoryStream(data, 2, data.Length - 2); // skip the zlib header
            var inflate = new DeflateStream(src, CompressionMode.Decompress);
            var raw = new MemoryStream();
            inflate.CopyTo(raw);
            var bytes = raw.ToArray();
            int stride = width * 4;
            var rgba = new byte[stride * height];
            for (int y = 0; y < height; y++)
            {
                if (bytes[y * (stride + 1)] != 0) throw new InvalidDataException("filter != 0");
                Array.Copy(bytes, y * (stride + 1) + 1, rgba, y * stride, stride);
            }
            return rgba;
        }

        static int ReadInt(byte[] b, int o) => (b[o] << 24) | (b[o + 1] << 16) | (b[o + 2] << 8) | b[o + 3];
    }
}
