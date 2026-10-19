using System;
using System.IO;
using System.IO.Compression;

namespace BlockLeague.Art
{
    /// <summary>Minimal deterministic PNG writer: RGBA, 8-bit, filter 0 on every row.</summary>
    public static class PngEncoder
    {
        static readonly uint[] CrcTable = BuildCrcTable();

        public static byte[] Encode(RgbaCanvas canvas)
        {
            if (canvas == null) throw new ArgumentNullException(nameof(canvas));
            int w = canvas.Width, h = canvas.Height;
            byte[] pixels = canvas.ToRgbaTopDown();

            // Raw scanlines: one filter byte (0 = none) in front of each row.
            var raw = new byte[(w * 4 + 1) * h];
            for (int y = 0; y < h; y++)
                Buffer.BlockCopy(pixels, y * w * 4, raw, y * (w * 4 + 1) + 1, w * 4);

            var output = new MemoryStream();
            output.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, 0, 8);

            var ihdr = new byte[13];
            WriteInt(ihdr, 0, w);
            WriteInt(ihdr, 4, h);
            ihdr[8] = 8;  // bit depth
            ihdr[9] = 6;  // colour type: RGBA
            WriteChunk(output, "IHDR", ihdr);
            WriteChunk(output, "IDAT", Zlib(raw));
            WriteChunk(output, "IEND", new byte[0]);
            return output.ToArray();
        }

        static byte[] Zlib(byte[] data)
        {
            var ms = new MemoryStream();
            ms.WriteByte(0x78);
            ms.WriteByte(0x9C);
            using (var deflate = new DeflateStream(ms, CompressionLevel.Optimal, true))
                deflate.Write(data, 0, data.Length);
            var adler = new byte[4];
            WriteInt(adler, 0, unchecked((int)Adler32(data)));
            ms.Write(adler, 0, 4);
            return ms.ToArray();
        }

        static void WriteChunk(Stream s, string type, byte[] data)
        {
            var len = new byte[4];
            WriteInt(len, 0, data.Length);
            s.Write(len, 0, 4);

            var body = new byte[4 + data.Length];
            for (int i = 0; i < 4; i++) body[i] = (byte)type[i];
            Buffer.BlockCopy(data, 0, body, 4, data.Length);
            s.Write(body, 0, body.Length);

            var crc = new byte[4];
            WriteInt(crc, 0, unchecked((int)Crc32(body)));
            s.Write(crc, 0, 4);
        }

        static void WriteInt(byte[] b, int o, int v)
        {
            b[o] = (byte)(v >> 24);
            b[o + 1] = (byte)(v >> 16);
            b[o + 2] = (byte)(v >> 8);
            b[o + 3] = (byte)v;
        }

        static uint Adler32(byte[] data)
        {
            uint a = 1, b = 0;
            foreach (byte x in data)
            {
                a = (a + x) % 65521;
                b = (b + a) % 65521;
            }
            return (b << 16) | a;
        }

        static uint Crc32(byte[] data)
        {
            uint c = 0xFFFFFFFFu;
            foreach (byte x in data) c = CrcTable[(c ^ x) & 0xFF] ^ (c >> 8);
            return c ^ 0xFFFFFFFFu;
        }

        static uint[] BuildCrcTable()
        {
            var t = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                uint c = n;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                t[n] = c;
            }
            return t;
        }
    }
}
