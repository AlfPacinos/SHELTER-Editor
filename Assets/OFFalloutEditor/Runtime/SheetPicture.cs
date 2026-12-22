using System;
using System.IO;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The pixels of a sprite sheet, rows from the top, 0xAARRGGBB.</summary>
    public sealed class SheetPicture
    {
        public const int MaxSide = 4096;
        public int Width, Height;
        public uint[] Pixels;
        /// <summary>True when some of it is see-through, so no background colour has to go.</summary>
        public bool HasHoles;

        public static SheetPicture Decode(byte[] png)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                // Unity turns a file it cannot read into a small picture of its own, so look at the first bytes too.
                if (png == null || png.Length < 24 || png[0] != 0x89 || png[1] != 'P' || !tex.LoadImage(png)) throw new InvalidDataException("It is not a PNG picture.");
                if (tex.width > MaxSide || tex.height > MaxSide) throw new InvalidDataException("The picture is " + tex.width + " x " + tex.height + " pixels. The largest sheet is " + MaxSide + " x " + MaxSide + ".");
                var p = new SheetPicture { Width = tex.width, Height = tex.height, Pixels = new uint[tex.width * tex.height] };
                Color32[] px = tex.GetPixels32();
                for (int y = 0; y < p.Height; y++)
                    for (int x = 0; x < p.Width; x++)
                    {
                        Color32 c = px[(p.Height - 1 - y) * p.Width + x];
                        if (c.a < 128) p.HasHoles = true;
                        p.Pixels[y * p.Width + x] = (uint)c.a << 24 | (uint)c.r << 16 | (uint)c.g << 8 | c.b;
                    }
                return p;
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }
    }

    /// <summary>
    /// The nearest colour of the game for any colour. The game has 6 bits for each of red, green and blue, so colours are rounded
    /// to that first: a painted sheet can hold a hundred thousand colours, and each is looked up only once.
    /// </summary>
    public sealed class GameColours
    {
        private readonly uint[] palette;
        private readonly byte[] known = new byte[1 << 18];

        public GameColours(uint[] palette) { this.palette = palette; }

        public byte Of(uint c)
        {
            uint key = (c >> 18 & 63) << 12 | (c >> 10 & 63) << 6 | (c >> 2 & 63);
            byte at = known[key];
            // The lower bits are filled like those of the palette, so a colour of the game stays itself.
            if (at == 0) known[key] = at = FrmPicture.Nearest(Wide(key >> 12 & 63) << 16 | Wide(key >> 6 & 63) << 8 | Wide(key & 63), palette);
            return at;
        }

        private static uint Wide(uint six) { return six << 2 | six >> 4; }
    }
}
