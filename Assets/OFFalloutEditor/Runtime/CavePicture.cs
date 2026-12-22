using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>What can be seen of a cave, pixel by pixel: floor, or something in front of it, or else rock top.</summary>
    public sealed class CavePicture
    {
        public const int W = 8040, H = 3760;
        private const int Up = 1240; // The map starts at -1188 on the screen.
        /// <summary>Patches smaller than this many pixels are faults. A floor tile shows about 1,500.</summary>
        public const int Small = 900;
        public readonly bool[] Floor = new bool[W * H], Hidden = new bool[W * H];

        /// <summary>A patch of pixels that hang together.</summary>
        public sealed class Patch { public readonly List<int> Pixels = new List<int>(); public bool Whole; }

        public void AddFloor(int square) { Diamond(square, p => Floor[p] = true); }

        public void AddObject(MapObject o, int tile, GameArt art) { Solid(o, tile, art, p => Hidden[p] = true); }

        /// <summary>The solid pixels of an object that stands on a hex.</summary>
        public static void Solid(MapObject o, int tile, GameArt art, Action<int> at)
        {
            FrmFrame f = art.GetObjectFrame(o.Fid, o.Rotation, o.Frame);
            if (f == null || f.Pixels == null) return;
            MapScenePainter.HexCenter(tile, out float cx, out float cy);
            int left = (int)(cx + f.ArtOffsetX + f.OffsetX + o.X - f.Width * 0.5f), top = (int)(cy + Up + f.ArtOffsetY + f.OffsetY + o.Y - f.Height + 1f);
            for (int y = Math.Max(0, -top); y < f.Height && top + y < H; y++)
                for (int x = Math.Max(0, -left); x < f.Width && left + x < W; x++)
                    if (f.Pixels[y * f.Width + x] != 0) at((top + y) * W + left + x);
        }

        /// <summary>The pixels of a floor square, a slanted 80 x 36 shape.</summary>
        public static void Diamond(int square, Action<int> at)
        {
            float cx = 0, cy = 0;
            foreach (int h in CaveBrush.HexesOfSquare(square)) { MapScenePainter.HexCenter(h, out float x, out float y); cx += x / 4; cy += (y + Up) / 4; }
            int mx = (int)cx, my = (int)cy;
            // One square further along a row is (48, -12) on the screen, along a column (32, 24).
            for (int y = -18; y <= 18; y++)
                for (int x = -40; x <= 40; x++)
                {
                    float a = (24f * x - 32f * y) / 1536f, b = (12f * x + 48f * y) / 1536f;
                    if (Math.Abs(a) <= 0.5f && Math.Abs(b) <= 0.5f && mx + x >= 0 && my + y >= 0 && mx + x < W && my + y < H) at((my + y) * W + mx + x);
                }
        }

        /// <summary>True when a patch touches floor that can be seen.</summary>
        public bool BesideFloor(Patch patch)
        {
            return patch.Pixels.Any(p => new[] { p - 1, p + 1, p - W, p + W }.Any(n => n >= 0 && n < W * H && Floor[n] && !Hidden[n]));
        }

        /// <summary>Small patches of rock top (or of floor) that can be seen on some squares, and are not part of a bigger area.</summary>
        public List<Patch> SmallPatches(bool ofFloor, IEnumerable<int> squares, int least, int most = Small)
        {
            bool Is(int p) { return !Hidden[p] && Floor[p] == ofFloor; }
            var found = new List<Patch>();
            var seen = new HashSet<int>();
            var starts = new List<int>();
            foreach (int s in squares) Diamond(s, starts.Add);
            var big = new bool[W * H];
            foreach (int p in starts)
            {
                if (!Is(p) || big[p] || !seen.Add(p)) continue;
                var patch = new Patch { Whole = true };
                patch.Pixels.Add(p);
                for (int i = 0; i < patch.Pixels.Count && patch.Whole; i++)
                {
                    int q = patch.Pixels[i];
                    foreach (int n in new[] { q - 1, q + 1, q - W, q + W })
                    {
                        if (n < 0 || n >= W * H || !Is(n)) continue;
                        if (big[n]) { patch.Whole = false; break; }
                        if (seen.Add(n)) patch.Pixels.Add(n);
                    }
                    if (patch.Pixels.Count > most) patch.Whole = false;
                }
                if (!patch.Whole) { foreach (int q in patch.Pixels) big[q] = true; continue; }
                if (patch.Pixels.Count >= least) found.Add(patch);
            }
            return found;
        }
    }
}
