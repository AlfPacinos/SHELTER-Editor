using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// Looks at a sprite sheet and finds out by itself how it is laid out: the colour behind the figures, how many rows and columns of
    /// figures there are, which of them are directions, and how large a figure is.
    /// </summary>
    public sealed class SheetFinder
    {
        private readonly SheetPicture picture;
        private readonly RectInt part;
        private readonly bool[] ink;
        private readonly int w, h;
        public readonly bool UseKey;
        public readonly int Key;
        /// <summary>Lines of figures one below the other, and side by side.</summary>
        public int Rows = 1, Columns = 1;
        /// <summary>The first cell, in pixels of the picture, and how far it is to the next.</summary>
        public RectInt First;
        /// <summary>Empty pixels between two cells.</summary>
        public Vector2Int Gap;
        private readonly bool whole;

        /// <summary>"part" is the piece of the picture to look at; an empty one means all of it. "key" is the background, when the user picked it.</summary>
        public SheetFinder(SheetPicture p, RectInt part, int tolerance, int key = -1)
        {
            picture = p;
            whole = part.width < 1 || part.height < 1;
            this.part = part = WithoutFrame(p, part.width < 1 || part.height < 1 ? new RectInt(0, 0, p.Width, p.Height) : part);
            w = part.width;
            h = part.height;
            UseKey = key >= 0 || !p.HasHoles;
            Key = key >= 0 ? key : UseKey ? Behind() : 0;
            ink = new bool[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    uint c = p.Pixels[(part.y + y) * p.Width + part.x + x];
                    ink[y * w + x] = c >> 24 >= 128 && !(UseKey && Near(c, Key, tolerance));
                }
            Band rows = Bands(true), columns = Bands(false);
            Rows = rows.Count;
            Columns = columns.Count;
            First = new RectInt(this.part.x + columns.Start, this.part.y + rows.Start, columns.Cell, rows.Cell);
            Gap = new Vector2Int(columns.Step - columns.Cell, rows.Step - rows.Cell);
        }

        private static bool Near(uint c, int key, int most)
        {
            return Math.Abs((int)(c >> 16 & 255) - (key >> 16 & 255)) <= most && Math.Abs((int)(c >> 8 & 255) - (key >> 8 & 255)) <= most
                && Math.Abs((int)(c & 255) - (key & 255)) <= most;
        }

        /// <summary>A screenshot or a photo has soft edges, where the background shines through; a sheet in the colours of the game has not.</summary>
        public static int ToleranceFor(SheetPicture p)
        {
            var seen = new HashSet<uint>();
            for (int i = 0; i < p.Pixels.Length && seen.Count <= 260; i += 1 + p.Pixels.Length / 200000) seen.Add(p.Pixels[i]);
            return seen.Count > 260 ? 26 : 8;
        }

        /// <summary>Leaves out a thin line drawn round the sheet: a border of one colour that is not the most common one inside.</summary>
        private static RectInt WithoutFrame(SheetPicture p, RectInt r)
        {
            var count = new Dictionary<uint, int>();
            for (int i = 0; i < 4000; i++)
            {
                uint c = p.Pixels[(r.y + (int)((i * 7919L) % r.height)) * p.Width + r.x + (int)((i * 104729L) % r.width)];
                count.TryGetValue(c, out int n);
                count[c] = n + 1;
            }
            uint common = count.OrderByDescending(c => c.Value).First().Key;
            bool Line(int x, int y, int dx, int dy, int n)
            {
                uint c = p.Pixels[y * p.Width + x];
                if (c == common || c >> 24 < 128) return false;
                for (int i = 1; i < n; i++) if (p.Pixels[(y + dy * i) * p.Width + x + dx * i] != c) return false;
                return true;
            }
            for (int i = 0; i < 4 && r.width > 16 && r.height > 16; i++)
            {
                if (!Line(r.x, r.y, 1, 0, r.width) || !Line(r.x, r.yMax - 1, 1, 0, r.width) || !Line(r.x, r.y, 0, 1, r.height)
                    || !Line(r.xMax - 1, r.y, 0, 1, r.height)) break;
                r = new RectInt(r.x + 1, r.y + 1, r.width - 2, r.height - 2);
            }
            return r;
        }

        /// <summary>The most common colour along the edge.</summary>

        private int Behind()
        {
            var count = new Dictionary<int, int>();
            void Add(int x, int y)
            {
                int c = (int)(picture.Pixels[(part.y + y) * picture.Width + part.x + x] & 0xFFFFFF);
                count.TryGetValue(c, out int n);
                count[c] = n + 1;
            }
            for (int x = 0; x < w; x++) { Add(x, 0); Add(x, h - 1); }
            for (int y = 0; y < h; y++) { Add(0, y); Add(w - 1, y); }
            return count.OrderByDescending(c => c.Value).First().Key;
        }

        /// <summary>Lines of figures: where the first cell begins, how large a cell is, and how far it is to the next one.</summary>
        private struct Band { public int Start, Cell, Step, Count; public float Exact; }

        /// <summary>First the even cuts through the whole picture are tried; when none fits, the empty stripes between the figures tell.</summary>
        private Band Bands(bool down)
        {
            int size = down ? h : w, across = down ? w : h;
            var fill = new int[size];
            // How many pixels of a figure go on from one line to the next: a cut there would go through it.
            var joined = new int[size + 1];
            for (int i = 0; i < size; i++)
                for (int k = 0; k < across; k++)
                {
                    if (!Ink(down, i, k)) continue;
                    fill[i]++;
                    if (i > 0 && Ink(down, i - 1, k)) joined[i]++;
                }
            int most = Math.Max(1, fill.Max());
            Band stripes = Stripes(fill);
            for (int n = Math.Min(size / 12, 40); n >= Math.Max(2, stripes.Count); n--)
            {
                if (size % n > n / 2 && size % n < n - n / 2 && size / n < 24) continue;
                float step = size / (float)n;
                // With an empty edge round the figures they stand nearer to each other than an even cut would have them.
                if (n == stripes.Count && Math.Abs(step - stripes.Exact) * (n - 1) > step * (whole && size % n == 0 ? 0.3f : 0.07f)) continue;
                int cut = 0, empty = 0;
                for (int i = 1; i < n; i++) cut += joined[Mathf.RoundToInt(i * step)];
                for (int i = 0; i < n; i++)
                {
                    int all = 0;
                    for (int k = Mathf.RoundToInt(i * step); k < Mathf.RoundToInt((i + 1) * step) && k < size; k++) all += fill[k];
                    if (all < 6) empty++;
                }
                if (empty > 0 || cut > (n - 1) * Math.Max(1, most / 100)) continue;
                return Plausible(fill, step) ? new Band { Cell = (int)step, Step = (int)step, Count = n } : stripes;
            }
            return stripes;
        }

        private bool Ink(bool down, int i, int k) { return down ? ink[i * w + k] : ink[k * w + i]; }

        /// <summary>The figures of an even sheet take up a good part of their cells; else a small gap was taken for a border.</summary>
        private static bool Plausible(int[] fill, float step)
        {
            int n = Mathf.RoundToInt(fill.Length / step), thin = 0;
            for (int i = 0; i < n; i++)
            {
                int from = Mathf.RoundToInt(i * step), used = 0;
                for (int k = from; k < Mathf.RoundToInt(from + step) && k < fill.Length; k++) if (fill[k] > 0) used++;
                if (used < step * 0.12f) thin++;
            }
            return thin * 4 <= n;
        }

        /// <summary>Figures that stand at even distances with empty stripes between them, but not from edge to edge.</summary>
        private static Band Stripes(int[] fill)
        {
            var bands = new List<Vector2Int>();
            for (int i = 0; i < fill.Length; i++)
            {
                if (fill[i] == 0) continue;
                int from = i;
                while (i < fill.Length && fill[i] > 0) i++;
                if (bands.Count > 0 && from - bands[bands.Count - 1].y < 3) bands[bands.Count - 1] = new Vector2Int(bands[bands.Count - 1].x, i);
                else bands.Add(new Vector2Int(from, i));
            }
            var one = new Band { Cell = fill.Length, Step = fill.Length, Count = 1, Exact = fill.Length };
            if (bands.Count < 2) return one;
            int large = bands.Max(b => b.y - b.x);
            bands.RemoveAll(b => b.y - b.x < large * 0.25f);
            if (bands.Count < 2) return one;
            float first = (bands[0].x + bands[0].y) / 2f, last = (bands[bands.Count - 1].x + bands[bands.Count - 1].y) / 2f,
                step = (last - first) / (bands.Count - 1);
            for (int i = 0; i < bands.Count; i++) if (Math.Abs((bands[i].x + bands[i].y) / 2f - first - i * step) > step * 0.2f) return one;
            // The cells are laid round the figures. At the edge of the picture they get smaller, but never nearer to each other.
            int next = Mathf.RoundToInt(step), start = Math.Max(0, Mathf.RoundToInt(first - step / 2f));
            int cell = Math.Min(next, fill.Length - start - next * (bands.Count - 1));
            return cell < next / 2 ? one : new Band { Start = start, Cell = cell, Step = next, Count = bands.Count, Exact = step };
        }

        /// <summary>How many times larger the picture was made: 2 when every pixel is a block of 2 x 2.</summary>
        public int Enlarged()
        {
            for (int k = 4; k > 1; k--)
            {
                if (w % k != 0 || h % k != 0) continue;
                bool same = true;
                for (int y = 0; y < h && same; y++)
                    for (int x = 0; x < w && same; x++)
                        same = At(x, y) == At(x - x % k, y - y % k);
                if (same) return k;
            }
            return 1;
        }

        private uint At(int x, int y) { return picture.Pixels[(part.y + y) * picture.Width + part.x + x]; }

        /// <summary>The height of the tallest figure in the first cells.</summary>
        public int FigureHeight()
        {
            int best = 0;
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Math.Min(Columns, 2); c++)
                {
                    int x0 = First.x - part.x + c * (First.width + Gap.x), y0 = First.y - part.y + r * (First.height + Gap.y), top = -1, low = -1;
                    for (int y = y0; y < Math.Min(h, y0 + First.height); y++)
                        for (int x = x0; x < Math.Min(w, x0 + First.width); x++)
                            if (ink[y * w + x]) { if (top < 0) top = y; low = y; break; }
                    if (top >= 0) best = Math.Max(best, low - top + 1);
                }
            return best;
        }

        /// <summary>Sets a sheet up as the picture asks for.</summary>
        public void Apply(CharacterSheet s)
        {
            s.UseKey = UseKey;
            if (UseKey) s.Key = Key;
            s.MarginX = First.x;
            s.MarginY = First.y;
            s.GapX = Gap.x;
            s.GapY = Gap.y;
            s.FirstColumn = 0;
            s.CellW = First.width;
            s.CellH = First.height;
            int layout = SpriteSheet.LayoutFor(Rows, Columns, s.Code == "aa");
            SpriteSheet.UseLayout(s, layout);
            s.Frames = Math.Min(SpriteSheet.MaxFrames, s.Across ? Rows : Columns);
            s.Scale = 100;
            int large = Enlarged(), tall = FigureHeight() / large;
            if (large > 1) s.Scale = 100 / large;
            // People of the game are about 65 pixels high, the largest creatures some 100.
            if (tall > 125) s.Scale = Math.Max(5, s.Scale * 68 / tall);
        }
    }
}
