using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace OFFalloutEditor
{
    /// <summary>
    /// The grounds a world map is painted with, cut out of the map the game has: large pieces of its own hills, plains and sea, laid
    /// beside each other where they fit best. So new land looks like the old, in every game and mod.
    /// </summary>
    public sealed class WorldGround
    {
        public readonly int Width, Height;
        /// <summary>The map of the game without its yellow lines: red, green and blue for each point.</summary>
        public byte[] Clean;
        /// <summary>For each square, from 0 for a plain to 16 for mountains.</summary>
        public byte[] High;
        /// <summary>The grounds in colour, and as the very points of the map.</summary>
        private byte[] plain, hills, open, plainPoints, hillPoints, openPoints;
        public WorldCoast Coast;
        private float low, steep;
        /// <summary>The middle colour of the open sea, and of the shallow water at the coast.</summary>
        public readonly float[] Sea = { 74, 61, 49 }, Shore = { 176, 138, 92 };
        private readonly float[] plainMiddle = { 105, 85, 62 }, hillMiddle = { 85, 70, 55 };
        public bool HasGrid;
        public readonly float[] GridAdd = new float[3], GridKeep = new float[3];

        private WorldGround(int width, int height) { Width = width; Height = height; }

        /// <summary>"kind" names the ground of a square of the map in the game's words, or null.</summary>
        public static WorldGround Learn(byte[] map, int width, int height, uint[] palette, Func<int, int, string> kind, bool[] sea = null)
        {
            var g = new WorldGround(width, height);
            byte[] rgb = Colours(map, width, height, palette);
            g.FindGrid(rgb);
            var points = (byte[])map.Clone();
            if (g.HasGrid) { WithoutGrid(rgb, width, height, 3); WithoutGrid(points, width, height, 1); }
            g.Coast = WorldCoast.Learn(rgb, width, height, sea);
            int step = EncounterBook.SquareSize;
            var all = new List<(int X, int Y, float Rough, string Kind)>();
            for (int y = 0; y + step <= height; y += step)
                for (int x = 0; x + step <= width; x += step) all.Add((x / step, y / step, Rough(rgb, width, x, y, step), (kind(x / step,
                    y / step) ?? "").ToLowerInvariant()));
            var water = all.Where(s => s.Kind == "ocean").ToList();
            var land = all.Where(s => s.Kind != "ocean" && s.Kind != "city").OrderBy(s => s.Rough).ToList();
            if (land.Count == 0) land = all.OrderBy(s => s.Rough).ToList();
            // The words of the game are for its random maps. What the eye sees is how rough a place is.
            var calm = new HashSet<(int, int)>(land.Take(Math.Max(1, land.Count * 45 / 100)).Select(s => (s.X, s.Y)));
            var wild = new HashSet<(int, int)>(land.Skip(land.Count * 60 / 100).Select(s => (s.X, s.Y)));
            g.low = land[land.Count * 40 / 100].Rough;
            g.steep = Math.Max(g.low + 0.01f, land[land.Count * 75 / 100].Rough);
            g.Clean = rgb;
            g.High = new byte[((width + step - 1) / step) * ((height + step - 1) / step)];
            foreach (var s in all) if (s.Kind != "ocean") g.High[s.Y * ((width + step - 1) / step) + s.X] = g.HighOf(s.Rough);
            if (water.Count > 3) Middle(rgb, width, water.OrderBy(s => s.Rough).Take(Math.Max(3, water.Count / 2)).Select(s => (s.X, s.Y)), g.Sea);
            Middle(rgb, width, calm, g.plainMiddle);
            Middle(rgb, width, wild, g.hillMiddle);
            for (int k = 0; k < 3; k++) g.Shore[k] = Math.Min(215, g.plainMiddle[k] * 1.55f + 8);
            if (sea != null)
            {
                // Where one cannot walk is a better sign of water than the words.
                water = all.Where(s => Wet(sea, width, s.X * step, s.Y * step, step)).ToList();
                g.Coast.Middle?.CopyTo(g.Sea, 0);
            }
            HashSet<(int, int)> deep = Deep(water.Select(s => (s.X, s.Y, s.Rough)).ToList());
            Parallel.Invoke(() => g.Cut(points, calm, 11, 55, out g.plain, out g.plainPoints), () => g.Cut(points, wild, 23, 55, out g.hills, out g.hillPoints),
                () => { if (deep != null) g.Cut(points, deep, 37, 12, out g.open, out g.openPoints); });
            return g;
        }

        private static bool Wet(bool[] sea, int w, int x, int y, int size)
        {
            for (int j = 0; j < size; j += 7) for (int i = 0; i < size; i += 7) if (!sea[(y + j) * w + x + i]) return false;
            return true;
        }

        /// <summary>The open sea: water with water on all sides, without signs drawn on it. Null when there is too little.</summary>
        private static HashSet<(int, int)> Deep(List<(int X, int Y, float Rough)> water)
        {
            if (water.Count < 12) return null;
            float usual = water.OrderBy(s => s.Rough).ElementAt(water.Count / 3).Rough * 2 + 1;
            var calm = new HashSet<(int, int)>(water.Where(s => s.Rough <= usual).Select(s => (s.X, s.Y)));
            var all = new HashSet<(int, int)>(water.Select(s => (s.X, s.Y)));
            calm.RemoveWhere(s => !all.Contains((s.Item1 + 1, s.Item2)) || !all.Contains((s.Item1, s.Item2 - 1)) || !all.Contains((s.Item1, s.Item2 + 1)));
            return calm.Count < 6 ? null : calm;
        }

        private void Cut(byte[] points, HashSet<(int, int)> squares, int seed, int alike, out byte[] colours, out byte[] cut)
        {
            int[] from = WorldQuilt.Lay(Clean, Width, Height, squares, Width, Height, seed, alike);
            colours = Taken(Clean, from);
            cut = new byte[from.Length];
            for (int i = 0; i < from.Length; i++) cut[i] = points[from[i]];
        }

        private static byte[] Taken(byte[] rgb, int[] from)
        {
            var o = new byte[from.Length * 3];
            for (int i = 0; i < from.Length; i++) { o[i * 3] = rgb[from[i] * 3]; o[i * 3 + 1] = rgb[from[i] * 3 + 1]; o[i * 3 + 2] = rgb[from[i] * 3 + 2]; }
            return o;
        }

        /// <summary>The points themselves, for a ground that looks just as in the game. Null for all others.</summary>
        public byte[] Points(LandGround g)
        {
            if (!g.AsItIs) return null;
            return g.Look == LandGround.From.Plain ? plainPoints : g.Look == LandGround.From.Hills ? hillPoints : g.Look == LandGround.From.Sea
                ? openPoints : null;
        }

        private byte HighOf(float rough) { return (byte)Math.Max(0, Math.Min(16, (int)Math.Round((rough - low) / (steep - low) * 16))); }
        /// <summary>How high a square of a copied piece is, by the same measure.</summary>
        public byte HighIn(byte[] rgb, int width, int x, int y) { return HighOf(Rough(rgb, width, x, y, EncounterBook.SquareSize)); }

        /// <summary>A sheet as large as the map, to cut a ground out of. Null for water in a game that has none.</summary>
        public byte[] Sheet(LandGround g)
        {
            if (g.Look == LandGround.From.Plain) return plain;
            if (g.Look == LandGround.From.Hills) return hills;
            if (g.Look == LandGround.From.Sea) return open;
            if (g.Picture == null) return null;
            // A small picture is laid out with its mirror images first, so that there are enough pieces to choose from.
            int w = g.PictureWidth, h = g.PictureHeight, bw = w, bh = h;
            while (bw < 150) bw += w;
            while (bh < 150) bh += h;
            var big = new byte[bw * bh * 3];
            for (int y = 0; y < bh; y++)
                for (int x = 0; x < bw; x++)
                {
                    int fx = x / w % 2 == 0 ? x % w : w - 1 - x % w, fy = y / h % 2 == 0 ? y % h : h - 1 - y % h;
                    for (int k = 0; k < 3; k++) big[(y * bw + x) * 3 + k] = g.Picture[(fy * w + fx) * 3 + k];
                }
            var middle = new float[3];
            for (int k = 0; k < 3; k++) { double sum = 0; for (int i = k; i < big.Length; i += 3) sum += big[i]; middle[k] = (float)(sum / (bw * bh)); }
            big = Even(big, bw, bh, middle, 0.4f);
            return Taken(big, WorldQuilt.Lay(big, bw, bh, null, Width, Height, 31));
        }

        private static byte[] Colours(byte[] map, int w, int h, uint[] palette)
        {
            var rgb = new byte[w * h * 3];
            for (int i = 0; i < map.Length; i++)
            {
                uint c = palette[map[i]];
                rgb[i * 3] = (byte)(c >> 16);
                rgb[i * 3 + 1] = (byte)(c >> 8);
                rgb[i * 3 + 2] = (byte)c;
            }
            return rgb;
        }

        /// <summary>Many maps have fine lines round every square, yellow, dark or blue. How they change what lies under them is measured.</summary>
        private void FindGrid(byte[] rgb)
        {
            int size = EncounterBook.SquareSize;
            float most = 0;
            for (int k = 0; k < 3; k++)
            {
                double n = 0, a = 0, b = 0, aa = 0, ab = 0, off = 0;
                for (int x = size; x + 2 < Width; x += size)
                    for (int y = 7; y < Height; y += 5)
                    {
                        if (y % size == 0) continue;
                        int i = (y * Width + x) * 3 + k;
                        double under = (rgb[i - 6] + rgb[i + 6]) * 0.5, line = rgb[i];
                        n++; a += under; b += line; aa += under * under; ab += under * line;
                        off += line - under;
                    }
                if (n == 0) return;
                double wide = aa / n - a / n * (a / n), slope = wide < 1 ? 0 : (ab / n - a / n * (b / n)) / wide;
                GridKeep[k] = (float)Math.Max(0, Math.Min(1, slope));
                GridAdd[k] = (float)(b / n - a / n * GridKeep[k]);
                most = Math.Max(most, (float)Math.Abs(off / n));
            }
            HasGrid = most > 5;
        }

        private static void WithoutGrid(byte[] all, int w, int h, int parts)
        {
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    bool across = x % EncounterBook.SquareSize == 0, down = y % EncounterBook.SquareSize == 0;
                    if (!across && !down) continue;
                    int from = (Math.Min(h - 1, down ? y + 1 : y) * w + Math.Min(w - 1, across ? x + 1 : x)) * parts, to = (y * w + x) * parts;
                    for (int k = 0; k < parts; k++) all[to + k] = all[from + k];
                }
        }

        /// <summary>Takes away that one region is lighter than the next, or pieces from both would show as squares.</summary>
        private static byte[] Even(byte[] rgb, int w, int h, float[] middle, float much)
        {
            const int block = 10;
            int bw = (w + block - 1) / block, bh = (h + block - 1) / block, reach = 3;
            var o = new byte[rgb.Length];
            for (int k = 0; k < 3; k++)
            {
                var part = new float[bw * bh];
                for (int y = 0; y < bh; y++)
                    for (int x = 0; x < bw; x++)
                    {
                        float sum = 0;
                        int n = 0;
                        for (int j = y * block; j < Math.Min(h, (y + 1) * block); j += 2)
                            for (int i = x * block; i < Math.Min(w, (x + 1) * block); i += 2, n++) sum += rgb[(j * w + i) * 3 + k];
                        part[y * bw + x] = sum / n;
                    }
                var soft = new float[bw * bh];
                for (int y = 0; y < bh; y++)
                    for (int x = 0; x < bw; x++)
                    {
                        float sum = 0, all = 0;
                        for (int j = -reach; j <= reach; j++)
                            for (int i = -reach; i <= reach; i++)
                            {
                                float a = 1f / (1 + i * i + j * j);
                                sum += part[Math.Max(0, Math.Min(bh - 1, y + j)) * bw + Math.Max(0, Math.Min(bw - 1, x + i))] * a;
                                all += a;
                            }
                        soft[y * bw + x] = sum / all;
                    }
                int c = k;
                Parallel.For(0, h, y =>
                {
                    float fy = Math.Max(0, Math.Min(bh - 1.001f, (y + 0.5f) / block - 0.5f));
                    int y0 = (int)fy, y1 = Math.Min(bh - 1, y0 + 1);
                    for (int x = 0; x < w; x++)
                    {
                        float fx = Math.Max(0, Math.Min(bw - 1.001f, (x + 0.5f) / block - 0.5f));
                        int x0 = (int)fx, x1 = Math.Min(bw - 1, x0 + 1);
                        float here = (soft[y0 * bw + x0] * (1 - fx + x0) + soft[y0 * bw + x1] * (fx - x0)) * (1 - fy + y0) + (soft[y1 * bw + x0] *
                            (1 - fx + x0) + soft[y1 * bw + x1] * (fx - x0)) * (fy - y0);
                        int i = (y * w + x) * 3 + c;
                        // Dark regions also have weaker stones: they are made as strong as the middle.
                        float grow = Math.Min(2f, (middle[c] + 12) / (here + 12)), v = middle[c] + (rgb[i] - here) * grow;
                        o[i] = (byte)Math.Max(0, Math.Min(255, rgb[i] + (v - rgb[i]) * much + 0.5f));
                    }
                });
            }
            return o;
        }

        private static float Rough(byte[] rgb, int w, int x0, int y0, int size)
        {
            double sum = 0;
            int n = 0;
            for (int y = y0 + 2; y < y0 + size - 4; y += 2)
                for (int x = x0 + 2; x < x0 + size - 4; x += 2)
                {
                    int i = (y * w + x) * 3;
                    sum += Math.Abs(rgb[i + 1] - rgb[i + 10]) + Math.Abs(rgb[i + 1] - rgb[i + w * 9 + 1]);
                    n++;
                }
            return (float)(sum / n);
        }

        private static void Middle(byte[] rgb, int w, IEnumerable<(int X, int Y)> squares, float[] to)
        {
            var sum = new double[3];
            int n = 0, size = EncounterBook.SquareSize;
            foreach (var s in squares)
                for (int y = 3; y < size; y += 3)
                    for (int x = 3; x < size; x += 3, n++)
                        for (int k = 0; k < 3; k++) sum[k] += rgb[((s.Y * size + y) * w + s.X * size + x) * 3 + k];
            if (n > 0) for (int k = 0; k < 3; k++) to[k] = (float)(sum[k] / n);
        }
    }
}
