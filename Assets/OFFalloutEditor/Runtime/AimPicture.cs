using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// The picture of the window for aimed shots: the critter as a green model on a dark screen, with lines to the names of its parts. The game
    /// copies 170 x 225 pixels without asking for the size, so the picture must have exactly that.
    /// </summary>
    public static class AimPicture
    {
        public const int Width = 170, Height = 225;
        private const byte Screen = 100;
        // Where the lines leave the screen, measured on the pictures of the game, and the part they point at (across, down).
        private static readonly int[] LeftAt = { 14, 80, 143, 207 }, RightAt = { 14, 80, 143, 207 };
        private static readonly float[] LeftX = { 0.45f, 0.45f, 0.2f, 0.35f }, LeftY = { 0.04f, 0.1f, 0.4f, 0.8f };
        private static readonly float[] RightX = { 0.55f, 0.52f, 0.8f, 0.65f }, RightY = { 0.3f, 0.52f, 0.42f, 0.8f };

        public static bool Fits(FrmAnimation a) { return a != null && a.Dirs[0] != null && a.Dirs[0].Length > 0 && a.Dirs[0][0].Width == Width
            && a.Dirs[0][0].Height == Height; }

        /// <summary>Drawn from a standing picture, or null when there is nothing on it.</summary>
        public static byte[] Make(FrmFrame stand, uint[] palette)
        {
            PictureShape body = NoShadow(PictureShape.Of(stand, palette)).Trimmed(out _, out _);
            if (body == null) return null;
            float k = Math.Min(118f / body.Width, 200f / body.Height);
            int w = Math.Max(1, (int)(body.Width * k)), h = Math.Max(1, (int)(body.Height * k)), x0 = (Width - w) / 2, y0 = (Height - h) / 2;
            body = body.Sized(w, h);
            var green = new int[Width * Height];
            bool On(int x, int y) { return x >= 0 && y >= 0 && x < w && y < h && body.Pixels[y * w + x] >> 24 >= 128; }
            float Light(int x, int y)
            {
                if (!On(x, y)) return -1f;
                uint c = body.Pixels[y * w + x];
                return ((c >> 16 & 255) * 0.3f + (c >> 8 & 255) * 0.6f + (c & 255) * 0.1f) / 255f;
            }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float l = Light(x, y);
                    if (l < 0f) continue;
                    // The net bends with light and shadow, which makes the flat picture look round.
                    bool net = Net(x + l * 14f, 6f) || Net(y + l * 14f, 6f), edge = !On(x - 1, y) || !On(x + 1, y) || !On(x, y - 1) || !On(x, y + 1);
                    float inner = Math.Abs(l - Light(Math.Min(w - 1, x + 1), y)) + Math.Abs(l - Light(x, Math.Min(h - 1, y + 1)));
                    green[(y0 + y) * Width + x0 + x] = edge ? 235 : (int)Math.Min(230f, 30f + l * 90f + (net ? 75f : 0f) + Math.Min(90f, inner * 260f));
                }
            for (int i = 0; i < 4; i++)
            {
                Line(green, 0, LeftAt[i], 14 + i * 5, x0 + (int)(LeftX[i] * w), y0 + (int)(LeftY[i] * h));
                Line(green, Width - 1, RightAt[i], Width - 15 - i * 5, x0 + (int)(RightX[i] * w), y0 + (int)(RightY[i] * h));
            }
            byte[] shade = Enumerable.Range(0, 256).Select(g => g == 0 ? Screen
                : FrmPicture.Nearest((uint)(g / 5) << 16 | (uint)g << 8 | (uint)(g / 6), palette)).ToArray();
            return FrmPicture.Pack(green.Select(g => shade[g]).ToArray(), Width, Height, 0, 0, 0, 0);
        }

        /// <summary>The shadow on the ground is black and lies at the outside, so black is taken off from there.</summary>
        private static PictureShape NoShadow(PictureShape p)
        {
            uint[] px = (uint[])p.Pixels.Clone();
            bool Empty(int x, int y) { return x < 0 || y < 0 || x >= p.Width || y >= p.Height || px[y * p.Width + x] >> 24 < 128; }
            bool Black(uint c) { return (c >> 16 & 255) < 13 && (c >> 8 & 255) < 13 && (c & 255) < 13; }
            for (bool more = true; more;)
            {
                more = false;
                for (int y = 0; y < p.Height; y++)
                    for (int x = 0; x < p.Width; x++)
                    {
                        if (Empty(x, y) || !Black(px[y * p.Width + x])) continue;
                        if (!Empty(x - 1, y) && !Empty(x + 1, y) && !Empty(x, y - 1) && !Empty(x, y + 1)) continue;
                        px[y * p.Width + x] = 0;
                        more = true;
                    }
            }
            KeepLargest(px, p.Width, p.Height);
            return new PictureShape(px, p.Width, p.Height);
        }

        /// <summary>Crumbs that lost their dark connection to the body go too.</summary>
        private static void KeepLargest(uint[] px, int w, int h)
        {
            var part = new int[px.Length];
            var sizes = new List<int> { 0 };
            var open = new Stack<int>();
            for (int i = 0; i < px.Length; i++)
            {
                if (part[i] != 0 || px[i] >> 24 < 128) continue;
                sizes.Add(0);
                part[i] = sizes.Count - 1;
                open.Push(i);
                while (open.Count > 0)
                {
                    int at = open.Pop();
                    sizes[part[at]]++;
                    for (int y = Math.Max(0, at / w - 1); y <= Math.Min(h - 1, at / w + 1); y++)
                        for (int x = Math.Max(0, at % w - 1); x <= Math.Min(w - 1, at % w + 1); x++)
                        {
                            int n = y * w + x;
                            if (part[n] != 0 || px[n] >> 24 < 128) continue;
                            part[n] = part[at];
                            open.Push(n);
                        }
                }
            }
            int largest = sizes.IndexOf(sizes.Max());
            for (int i = 0; i < px.Length; i++) if (part[i] != largest) px[i] = 0;
        }

        private static bool Net(float at, float step) { return at % step < 1f; }

        /// <summary>From the edge in, up or down, and on to the part.</summary>
        private static void Line(int[] green, int edge, int y, int turn, int toX, int toY)
        {
            void Dot(int x, int at) { if (x >= 0 && x < Width && at >= 0 && at < Height) green[at * Width + x] = Math.Max(green[at * Width + x], 200); }
            for (int x = Math.Min(edge, turn); x <= Math.Max(edge, turn); x++) Dot(x, y);
            for (int v = Math.Min(y, toY); v <= Math.Max(y, toY); v++) Dot(turn, v);
            for (int x = Math.Min(turn, toX); x <= Math.Max(turn, toX); x++) Dot(x, toY);
        }
    }
}
