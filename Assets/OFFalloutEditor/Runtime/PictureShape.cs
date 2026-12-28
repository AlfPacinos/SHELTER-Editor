using System;

namespace OFFalloutEditor
{
    /// <summary>A picture in full colours, 0xAARRGGBB with the rows from the top, and what can be done with it before it becomes art of the game.</summary>
    public sealed class PictureShape
    {
        public readonly uint[] Pixels;
        public readonly int Width, Height;
        public PictureShape(uint[] pixels, int width, int height) { Pixels = pixels; Width = width; Height = height; }

        public static PictureShape Of(FrmFrame f, uint[] palette)
        {
            var px = new uint[f.Width * f.Height];
            for (int i = 0; i < px.Length; i++) px[i] = f.Pixels[i] == 0 ? 0u : 0xFF000000u | palette[f.Pixels[i]] & 0xFFFFFFu;
            return new PictureShape(px, f.Width, f.Height);
        }

        public PictureShape Mirrored()
        {
            var px = new uint[Pixels.Length];
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++) px[y * Width + x] = Pixels[y * Width + Width - 1 - x];
            return new PictureShape(px, Width, Height);
        }

        /// <summary>Makes the background see-through: everything that has about the colour of a corner and hangs together with the edge.</summary>
        public PictureShape WithoutBackground(int near)
        {
            var px = (uint[])Pixels.Clone();
            uint back = px[0];
            var todo = new System.Collections.Generic.Stack<int>();
            var seen = new bool[px.Length];
            void Look(int x, int y)
            {
                if (x < 0 || y < 0 || x >= Width || y >= Height || seen[y * Width + x]) return;
                seen[y * Width + x] = true;
                if (px[y * Width + x] >> 24 < 128 || Far(px[y * Width + x], back) <= near) todo.Push(y * Width + x);
            }
            for (int x = 0; x < Width; x++) { Look(x, 0); Look(x, Height - 1); }
            for (int y = 0; y < Height; y++) { Look(0, y); Look(Width - 1, y); }
            while (todo.Count > 0)
            {
                int i = todo.Pop(), x = i % Width, y = i / Width;
                px[i] = 0;
                Look(x - 1, y); Look(x + 1, y); Look(x, y - 1); Look(x, y + 1);
            }
            return new PictureShape(px, Width, Height);
        }

        private static int Far(uint a, uint b)
        {
            return Math.Max(Math.Abs((int)(a >> 16 & 255) - (int)(b >> 16 & 255)), Math.Max(Math.Abs((int)(a >> 8 & 255) - (int)(b >> 8 & 255)),
                Math.Abs((int)(a & 255) - (int)(b & 255))));
        }

        /// <summary>Another size. Every new pixel is the average of the old ones it covers, so thin lines stay when it gets smaller.</summary>
        public PictureShape Sized(int width, int height)
        {
            if (width == Width && height == Height) return this;
            var px = new uint[width * height];
            double sx = Width / (double)width, sy = Height / (double)height;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++) px[y * width + x] = Average(x * sx, (x + 1) * sx, y * sy, (y + 1) * sy);
            return new PictureShape(px, width, height);
        }

        private uint Average(double x0, double x1, double y0, double y1)
        {
            double a = 0, r = 0, g = 0, b = 0, all = 0;
            for (int y = (int)y0; y < Height && y < y1; y++)
                for (int x = (int)x0; x < Width && x < x1; x++)
                {
                    double part = (Math.Min(x + 1, x1) - Math.Max(x, x0)) * (Math.Min(y + 1, y1) - Math.Max(y, y0));
                    if (part <= 0) continue;
                    uint c = Pixels[y * Width + x];
                    double solid = part * (c >> 24);
                    all += part; a += solid;
                    r += solid * (c >> 16 & 255); g += solid * (c >> 8 & 255); b += solid * (c & 255);
                }
            if (a <= 0) return 0;
            return (uint)Math.Round(a / all) << 24 | (uint)Math.Round(r / a) << 16 | (uint)Math.Round(g / a) << 8 | (uint)Math.Round(b / a);
        }

        /// <summary>Without the empty rows and columns around it; "left" and "top" say how many went. Null when nothing is left.</summary>
        public PictureShape Trimmed(out int left, out int top)
        {
            int x0 = Width, x1 = -1, y0 = Height, y1 = -1;
            for (int i = 0; i < Pixels.Length; i++)
            {
                if (Pixels[i] >> 24 < 128) continue;
                x0 = Math.Min(x0, i % Width); x1 = Math.Max(x1, i % Width); y0 = Math.Min(y0, i / Width); y1 = Math.Max(y1, i / Width);
            }
            left = x0; top = y0;
            if (x1 < 0) return null;
            int w = x1 - x0 + 1, h = y1 - y0 + 1;
            var px = new uint[w * h];
            for (int y = 0; y < h; y++) Array.Copy(Pixels, (y0 + y) * Width + x0, px, y * w, w);
            return new PictureShape(px, w, h);
        }
    }
}
