using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Makes a ground as large as the map out of large pieces of a picture. The pieces are not changed: they meet along the line where
    /// one differs least from the other, so every point is a point of the original.
    /// </summary>
    public static class WorldQuilt
    {
        /// <summary>For every point of the new ground, the point of the picture it is. "good" are the squares to cut from, or null
        /// for all. "alike" is how many percent of the places are used: those with the most usual colour.</summary>
        public static int[] Lay(byte[] rgb, int sw, int sh, HashSet<(int, int)> good, int w, int h, int seed, int alike = 55)
        {
            int size = Math.Min(sw, sh);
            List<int> tops = null;
            foreach (var t in new[] { (150, 0.85f), (112, 0.85f), (80, 0.9f), (56, 0.6f), (50, 0f) })
            {
                size = Math.Min(t.Item1, Math.Min(sw, sh));
                tops = Tops(good, sw, sh, size, t.Item2);
                if (tops.Count >= 90 || good == null && tops.Count > 0) break;
            }
            tops = Usual(rgb, sw, size, tops, alike);
            int lap = size / 3, step = size - lap;
            var dice = new Random(seed);
            var o = new int[w * h];
            var used = new List<(int X, int Y, int Top)>();
            int[] left = new int[size], top = new int[size];
            for (int y = 0; y < h; y += step)
                for (int x = 0; x < w; x += step)
                {
                    int best = tops[dice.Next(tops.Count)];
                    if (x > 0 || y > 0)
                    {
                        float least = float.MaxValue;
                        for (int t = 0; t < 220; t++)
                        {
                            int s = tops[dice.Next(tops.Count)];
                            float off = Off(s) * (1 + Seen(s, x, y));
                            if (off < least) { least = off; best = s; }
                        }
                    }
                    if (x > 0) Seam(left, true);
                    if (y > 0) Seam(top, false);
                    for (int j = 0; j < size && y + j < h; j++)
                        for (int i = 0; i < size && x + i < w; i++)
                            if ((x == 0 || i >= left[j]) && (y == 0 || j >= top[i])) o[(y + j) * w + x + i] = best + j * sw + i;
                    used.Add((x, y, best));

                    float Off(int s)
                    {
                        float sum = 0;
                        int n = 0;
                        for (int j = 0; j < size && y + j < h; j += 4)
                            for (int i = 0; i < size && x + i < w; i += 4)
                                if (x > 0 && i < lap || y > 0 && j < lap) { sum += Apart(s, i, j); n++; }
                        return sum / Math.Max(1, n) + 60;
                    }

                    float Apart(int s, int i, int j)
                    {
                        int a = o[(y + j) * w + x + i] * 3, b = (s + j * sw + i) * 3, r = rgb[a] - rgb[b], g = rgb[a + 1] - rgb[b + 1],
                            c = rgb[a + 2] - rgb[b + 2];
                        return r * r + 2 * g * g + c * c;
                    }

                    // The cheapest way through the strip where both lie, from one end to the other.
                    void Seam(int[] cut, bool upright)
                    {
                        int most = Math.Min(size, upright ? h - y : w - x);
                        var cost = new float[most, lap];
                        for (int a = 0; a < most; a++)
                            for (int b = 0; b < lap; b++)
                            {
                                int i = upright ? b : a, j = upright ? a : b;
                                float here = x + i < w && y + j < h ? Apart(best, i, j) : 0, before = 0;
                                if (a > 0) before = Math.Min(cost[a - 1, b], Math.Min(cost[a - 1, Math.Max(0, b - 1)], cost[a - 1, Math.Min(lap - 1, b + 1)]));
                                cost[a, b] = here + before;
                            }
                        int at = Enumerable.Range(0, lap).OrderBy(b => cost[most - 1, b]).First();
                        for (int a = most - 1; a >= 0; a--)
                        {
                            cut[a] = at;
                            if (a == 0) break;
                            int next = at;
                            for (int b = Math.Max(0, at - 1); b <= Math.Min(lap - 1, at + 1); b++) if (cost[a - 1, b] < cost[a - 1, next]) next = b;
                            at = next;
                        }
                    }
                }
            return o;

            // The same place again near by would be seen at once.
            float Seen(int s, int x, int y)
            {
                float bad = 0;
                foreach (var u in used)
                {
                    int dx = Math.Abs(u.Top % sw - s % sw), dy = Math.Abs(u.Top / sw - s / sw);
                    if (dx > size * 2 / 3 || dy > size * 2 / 3) continue;
                    bad += Math.Abs(u.X - x) + Math.Abs(u.Y - y) < size * 4 ? 1.2f : 0.15f;
                }
                return bad;
            }
        }

        /// <summary>Leaves the places out whose colour is far from the usual one, or light and dark pieces would lie side by side.</summary>
        private static List<int> Usual(byte[] rgb, int sw, int size, List<int> tops, int alike)
        {
            if (tops.Count < 60) return tops;
            var tone = new float[tops.Count][];
            for (int t = 0; t < tone.Length; t++)
            {
                tone[t] = new float[3];
                int n = 0;
                for (int j = 0; j < size; j += 9) for (int i = 0; i < size; i += 9,
                    n++) for (int k = 0; k < 3; k++) tone[t][k] += rgb[(tops[t] + j * sw + i) * 3 + k];
                for (int k = 0; k < 3; k++) tone[t][k] /= n;
            }
            var middle = Enumerable.Range(0, 3).Select(k => tone.Select(v => v[k]).OrderBy(v => v).ElementAt(tone.Length / 2)).ToArray();
            return Enumerable.Range(0, tone.Length).OrderBy(t => Enumerable.Range(0, 3).Sum(k => Math.Abs(tone[t][k] - middle[k])))
                .Take(Math.Max(30, tone.Length * alike / 100)).Select(t => tops[t]).ToList();
        }

        private static List<int> Tops(HashSet<(int, int)> good, int sw, int sh, int size, float part)
        {
            const int square = EncounterBook.SquareSize;
            var list = new List<int>();
            for (int y = 0; y + size <= sh; y += 6)
                for (int x = 0; x + size <= sw; x += 6)
                {
                    float all = 0, fits = 0;
                    if (good != null)
                        for (int j = 5; j < size; j += 10)
                            for (int i = 5; i < size; i += 10, all++) if (good.Contains(((x + i) / square, (y + j) / square))) fits++;
                    if (fits >= all * part) list.Add(y * sw + x);
                }
            return list;
        }
    }
}
