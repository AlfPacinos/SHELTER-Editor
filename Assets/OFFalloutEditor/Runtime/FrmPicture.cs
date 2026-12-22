using System;

namespace OFFalloutEditor
{
    /// <summary>Makes FRM art from a picture: one frame, the game's colours, and the drawing offset of a sprite it stands in for.</summary>
    public static class FrmPicture
    {
        public const int TileWidth = 80, TileHeight = 36;
        /// <summary>Colours from 229 on change while the game runs (fire, water, screens), so no picture gets them.</summary>
        private const int LastSteady = 228;

        /// <summary>
        /// Rows run from the top, colours are 0xAARRGGBB. Half see-through pixels and weaker are left out. A floor tile takes the
        /// outline of "like"; any other sprite takes its drawing offset, so it stands on the same spot.
        /// </summary>
        public static byte[] Make(uint[] pixels, int width, int height, uint[] palette, FrmFrame like, bool tile)
        {
            var data = new byte[width * height];
            var known = new System.Collections.Generic.Dictionary<uint, byte>();
            for (int i = 0; i < data.Length; i++)
            {
                uint c = pixels[i];
                bool outside = tile ? like.Pixels[i] == 0 : c >> 24 < 128;
                if (outside) continue;
                c = c >> 24 < 128 ? 0u : c & 0xFFFFFF;
                if (!known.TryGetValue(c, out byte index)) known[c] = index = Nearest(c, palette);
                data[i] = index;
            }
            return Pack(data, width, height, tile || like == null ? 0 : like.ArtOffsetX, tile || like == null ? 0 : like.ArtOffsetY, tile || like == null ? 0 : like.OffsetX, tile || like == null ? 0 : like.OffsetY);
        }

        internal static byte Nearest(uint c, uint[] palette)
        {
            int r = (int)(c >> 16) & 255, g = (int)(c >> 8) & 255, b = (int)c & 255, best = int.MaxValue, at = 1;
            for (int i = 1; i <= LastSteady; i++)
            {
                int dr = r - ((int)(palette[i] >> 16) & 255), dg = g - ((int)(palette[i] >> 8) & 255), db = b - ((int)palette[i] & 255);
                int far = 3 * dr * dr + 6 * dg * dg + db * db;
                if (far < best) { best = far; at = i; }
            }
            return (byte)at;
        }

        /// <summary>An FRM with one frame used for all six directions.</summary>
        public static byte[] Pack(byte[] data, int width, int height, int artX, int artY, int frameX, int frameY)
        {
            var f = new byte[0x3E + 12 + data.Length];
            Be(f, 0x00, 4, 4);
            Be(f, 0x04, 10, 2);
            Be(f, 0x08, 1, 2);
            for (int d = 0; d < 6; d++) { Be(f, 0x0A + d * 2, artX, 2); Be(f, 0x16 + d * 2, artY, 2); }
            Be(f, 0x3A, 12 + data.Length, 4);
            Be(f, 0x3E, width, 2);
            Be(f, 0x40, height, 2);
            Be(f, 0x42, data.Length, 4);
            Be(f, 0x46, frameX, 2);
            Be(f, 0x48, frameY, 2);
            Array.Copy(data, 0, f, 0x4A, data.Length);
            return f;
        }

        /// <summary>Writes a number the way the game does, highest byte first.</summary>
        public static void Be(byte[] into, int at, int value, int bytes)
        {
            for (int i = 0; i < bytes; i++) into[at + i] = (byte)(value >> (8 * (bytes - 1 - i)));
        }

        /// <summary>What is wrong with an FRM file; null when the first frame can be read whole.</summary>
        public static string Problem(byte[] frm, bool tile, out int width, out int height)
        {
            width = height = 0;
            if (frm == null || frm.Length < 0x4A || (frm[0] | frm[1] | frm[2]) != 0 || frm[3] < 2 || frm[3] > 5) return "It is not an FRM picture.";
            width = frm[0x3E] << 8 | frm[0x3F];
            height = frm[0x40] << 8 | frm[0x41];
            if (width == 0 || height == 0 || width > 2000 || height > 2000 || 0x4A + (long)width * height > frm.Length) return "The FRM file is cut off or damaged.";
            return tile && (width > TileWidth || height > TileHeight) ? SizeProblem(width, height) : null;
        }

        public static string SizeProblem(int width, int height) { return "A floor or roof tile must be " + TileWidth + " x " + TileHeight + " pixels. This picture is " + width + " x " + height + "."; }
    }
}
