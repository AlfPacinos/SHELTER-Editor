using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// The picture behind the main menu of the game. There are two: the normal one has the plates of the buttons painted into it,
    /// the one of the Hi-Res Patch has none, because the patch puts them on it.
    /// </summary>
    public static class MainMenuArt
    {
        public const string Normal = "art/intrface/mainmenu.frm", HiRes = "art/intrface/hr_mainmenu.frm", PlateFile = "art/intrface/hr_menu_bg.frm";
        public const int Width = 640, Height = 480, Rows = 6, RowStep = 41;
        /// <summary>The sizes that games with the patch use: Fallout 1 has the first, Olympus 2207 the wide one.</summary>
        public const int BigWidth = 1280, BigHeight = 960, WideHeight = 720;

        /// <summary>A picture in the colours of the game, rows from the top.</summary>
        public sealed class Indexed
        {
            public int Width, Height;
            public byte[] Pixels;
            /// <summary>Where it goes on the normal picture.</summary>
            public int X, Y;
        }

        /// <summary>How the picture of the user is cut to the screen: 0 to 1 from left to right and from top to bottom.</summary>
        public struct Cut { public float Zoom, X, Y; }

        public static Indexed Read(byte[] frm)
        {
            if (FrmPicture.Problem(frm, false, out int w, out int h) != null) return null;
            var p = new Indexed { Width = w, Height = h, Pixels = new byte[w * h] };
            Array.Copy(frm, 0x4A, p.Pixels, 0, w * h);
            return p;
        }

        public static byte[] ToFrm(Indexed p) { return FrmPicture.Pack(p.Pixels, p.Width, p.Height, 0, 0, 0, 0); }

        /// <summary>The metal plates behind the six buttons: of the Hi-Res Patch, or cut out of the menu the game came with. Null without both.</summary>
        public static Indexed Plates(GameFileSystem fs, FalloutGame game)
        {
            bool first = game == FalloutGame.Fallout1;
            int x = first ? 398 : 16, y = first ? 22 : 15, w = first ? 219 : 191, h = first ? 281 : 242;
            Indexed own = Read(fs.ReadFile(PlateFile));
            if (own != null && own.Width + x <= Width && own.Height + y <= Height) { own.X = x; own.Y = y; return own; }
            GameFileSystem.Copy oldest = fs.Under(Normal).LastOrDefault();
            Indexed menu = Read(oldest != null ? oldest.Read() : fs.ReadFile(Normal));
            if (menu == null || menu.Width != Width || menu.Height != Height) return null;
            var plates = new Indexed { Width = w, Height = h, X = x, Y = y, Pixels = new byte[w * h] };
            for (int row = 0; row < h; row++) Array.Copy(menu.Pixels, (y + row) * Width + x, plates.Pixels, row * w, w);
            return plates;
        }

        /// <summary>Cuts and scales a picture (0xAARRGGBB, rows from the top) so that it fills the size, without changing its shape.</summary>
        public static uint[] Fit(uint[] from, int w, int h, int toW, int toH, Cut cut)
        {
            float step = Math.Min(w / (float)toW, h / (float)toH) / Math.Max(1f, cut.Zoom);
            float left = (w - toW * step) * Clamp(cut.X), top = (h - toH * step) * Clamp(cut.Y);
            int many = Math.Max(1, (int)Math.Ceiling(step));
            var to = new uint[toW * toH];
            System.Threading.Tasks.Parallel.For(0, toH, y =>
            {
                for (int x = 0; x < toW; x++)
                {
                    float r = 0, g = 0, b = 0;
                    for (int s = 0; s < many * many; s++)
                    {
                        float px = left + (x + (s % many + 0.5f) / many) * step - 0.5f, py = top + (y + (s / many + 0.5f) / many) * step - 0.5f;
                        int x0 = (int)Math.Floor(px), y0 = (int)Math.Floor(py);
                        float fx = px - x0, fy = py - y0;
                        for (int k = 0; k < 4; k++)
                        {
                            int cx = Math.Min(w - 1, Math.Max(0, x0 + (k & 1))), cy = Math.Min(h - 1, Math.Max(0, y0 + (k >> 1)));
                            uint c = from[cy * w + cx];
                            // See-through parts become black.
                            float part = ((k & 1) == 1 ? fx : 1 - fx) * (k > 1 ? fy : 1 - fy) * (c >> 24) / 255f;
                            r += (c >> 16 & 255) * part; g += (c >> 8 & 255) * part; b += (c & 255) * part;
                        }
                    }
                    float n = 1f / (many * many);
                    to[y * toW + x] = 0xFF000000 | (uint)(r * n + 0.5f) << 16 | (uint)(g * n + 0.5f) << 8 | (uint)(b * n + 0.5f);
                }
            });
            return to;
        }

        /// <summary>
        /// The colours of the game that stay the same while it runs. With "mix", what one point gets wrong goes to the points beside it,
        /// so a sky has no stripes.
        /// </summary>
        public static Indexed Colours(uint[] pixels, int w, int h, uint[] palette, bool mix)
        {
            var known = new Dictionary<int, byte>();
            var p = new Indexed { Width = w, Height = h, Pixels = new byte[w * h] };
            float[] now = new float[(w + 2) * 3], next = new float[(w + 2) * 3];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    uint c = pixels[y * w + x];
                    int at = (x + 1) * 3;
                    float r = Byte((c >> 16 & 255) + now[at]), g = Byte((c >> 8 & 255) + now[at + 1]), b = Byte((c & 255) + now[at + 2]);
                    int key = (int)r >> 1 << 14 | (int)g >> 1 << 7 | (int)b >> 1;
                    if (!known.TryGetValue(key, out byte index))
                        known[key] = index = FrmPicture.Nearest((uint)r << 16 | (uint)g << 8 | (uint)b, palette);
                    p.Pixels[y * w + x] = index;
                    if (!mix) continue;
                    uint got = palette[index];
                    Spread(now, next, at, r - (got >> 16 & 255));
                    Spread(now, next, at + 1, g - (got >> 8 & 255));
                    Spread(now, next, at + 2, b - (got & 255));
                }
                float[] done = now;
                now = next;
                next = done;
                Array.Clear(next, 0, next.Length);
            }
            return p;
        }

        private static void Spread(float[] now, float[] next, int at, float wrong)
        {
            // A little is dropped, or dark parts get specks.
            wrong *= 0.85f / 16f;
            now[at + 3] += wrong * 7;
            next[at - 3] += wrong * 3;
            next[at] += wrong * 5;
            next[at + 3] += wrong;
        }

        /// <summary>Puts the plates on the normal picture.</summary>
        public static void Put(Indexed on, Indexed plates)
        {
            for (int row = 0; row < plates.Height; row++)
                Array.Copy(plates.Pixels, row * plates.Width, on.Pixels, (plates.Y + row) * on.Width + plates.X, plates.Width);
        }

        private static float Byte(float v) { return v < 0 ? 0 : v > 255 ? 255 : v; }
        private static float Clamp(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
    }
}
