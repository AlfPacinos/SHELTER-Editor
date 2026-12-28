using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>Turns the .tga and .bmp pictures of 3D models into .png. Those that are PNG or JPG stay as they are.</summary>
    public static class PlainPicture
    {
        /// <summary>Larger ones are made smaller: a head is 200 pixels high in the game.</summary>
        private const int Largest = 1024;

        /// <summary>Null when it is no picture the editor knows.</summary>
        public static byte[] ToPng(byte[] d)
        {
            if (d == null || d.Length < 30) return null;
            if (d[0] == 0x89 && d[1] == 'P' || d[0] == 0xFF && d[1] == 0xD8) return d;
            byte[] px = d[0] == 'B' && d[1] == 'M' ? Bmp(d, out int w, out int h) : Tga(d, out w, out h);
            if (px == null) return null;
            while (Math.Max(w, h) > Largest && w > 1 && h > 1) px = Half(px, ref w, ref h);
            return Png(px, w, h);
        }

        private static bool Size(int w, int h) { return w > 0 && h > 0 && w <= 16384 && h <= 16384 && (long)w * h <= 70000000; }

        /// <summary>Rows from the top, four bytes a pixel: red, green, blue, alpha.</summary>
        private static byte[] Tga(byte[] d, out int w, out int h)
        {
            w = d[12] | d[13] << 8;
            h = d[14] | d[15] << 8;
            int kind = d[2], bits = d[16], step = bits / 8, at = 18 + d[0] + (d[1] == 1 ? (d[5] | d[6] << 8) * ((d[7] + 7) / 8) : 0);
            bool packed = kind == 10 || kind == 11, grey = kind == 3 || kind == 11;
            if (kind != 2 && kind != 3 && !packed || !Size(w, h) || (grey ? bits != 8 : bits != 24 && bits != 32)) return null;
            var o = new byte[w * h * 4];
            bool top = (d[17] & 0x20) != 0, right = (d[17] & 0x10) != 0;
            int run = 0;
            bool same = false;
            for (int i = 0; i < w * h; i++)
            {
                if (packed && run == 0)
                {
                    if (at >= d.Length) break;
                    same = d[at] >= 128;
                    run = (d[at++] & 127) + 1;
                }
                if (at + step > d.Length) break;
                int x = i % w, y = i / w, to = ((top ? y : h - 1 - y) * w + (right ? w - 1 - x : x)) * 4;
                o[to] = d[at + (grey ? 0 : 2)];
                o[to + 1] = d[at + (grey ? 0 : 1)];
                o[to + 2] = d[at];
                o[to + 3] = step == 4 ? d[at + 3] : (byte)255;
                if (packed) run--;
                if (!packed || !same || run == 0) at += step;
            }
            return o;
        }

        private static byte[] Bmp(byte[] d, out int w, out int h)
        {
            int at = BitConverter.ToInt32(d, 10), bits = BitConverter.ToInt16(d, 28), step = bits / 8;
            w = BitConverter.ToInt32(d, 18);
            h = BitConverter.ToInt32(d, 22);
            bool top = h < 0;
            h = Math.Abs(h);
            int row = (w * step + 3) & ~3;
            if (!Size(w, h) || bits != 24 && bits != 32 || at < 0 || at + (long)row * h > d.Length) return null;
            var o = new byte[w * h * 4];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int f = at + (top ? y : h - 1 - y) * row + x * step, to = (y * w + x) * 4;
                    o[to] = d[f + 2];
                    o[to + 1] = d[f + 1];
                    o[to + 2] = d[f];
                    o[to + 3] = 255;
                }
            return o;
        }

        private static byte[] Half(byte[] p, ref int w, ref int h)
        {
            int nw = w / 2, nh = h / 2;
            var o = new byte[nw * nh * 4];
            for (int y = 0; y < nh; y++)
                for (int x = 0; x < nw; x++)
                    for (int k = 0; k < 4; k++)
                    {
                        int at = (y * 2 * w + x * 2) * 4 + k;
                        o[(y * nw + x) * 4 + k] = (byte)((p[at] + p[at + 4] + p[at + w * 4] + p[at + w * 4 + 4] + 2) / 4);
                    }
            w = nw;
            h = nh;
            return o;
        }

        /// <summary>A PNG file from red, green, blue and alpha, rows from the top.</summary>
        public static byte[] Png(byte[] rgba, int w, int h)
        {
            var raw = new byte[h * (w * 4 + 1)];
            for (int y = 0; y < h; y++) Buffer.BlockCopy(rgba, y * w * 4, raw, y * (w * 4 + 1) + 1, w * 4);
            var packed = new MemoryStream();
            packed.Write(new byte[] { 0x78, 0x01 }, 0, 2);
            using (var s = new DeflateStream(packed, CompressionLevel.Fastest, true)) s.Write(raw, 0, raw.Length);
            uint a = 1, b = 0;
            foreach (byte v in raw) { a = (a + v) % 65521; b = (b + a) % 65521; }
            packed.Write(Big(b << 16 | a), 0, 4);
            var o = new MemoryStream();
            o.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);
            var head = new byte[13];
            Big((uint)w).CopyTo(head, 0);
            Big((uint)h).CopyTo(head, 4);
            head[8] = 8;
            head[9] = 6;
            Chunk(o, "IHDR", head);
            Chunk(o, "IDAT", packed.ToArray());
            Chunk(o, "IEND", new byte[0]);
            return o.ToArray();
        }

        private static byte[] Big(uint v) { return new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v }; }

        private static void Chunk(Stream o, string name, byte[] data)
        {
            var all = new byte[data.Length + 4];
            Encoding.ASCII.GetBytes(name).CopyTo(all, 0);
            data.CopyTo(all, 4);
            o.Write(Big((uint)data.Length), 0, 4);
            o.Write(all, 0, all.Length);
            uint crc = 0xFFFFFFFF;
            foreach (byte v in all)
            {
                crc ^= v;
                for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? 0xEDB88320 ^ (crc >> 1) : crc >> 1;
            }
            o.Write(Big(~crc), 0, 4);
        }
    }
}
