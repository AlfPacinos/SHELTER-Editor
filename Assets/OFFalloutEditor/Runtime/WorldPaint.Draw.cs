using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace OFFalloutEditor
{
    /// <summary>Draws the map in parts. Each point depends only on what is near it, so a part drawn alone fits the rest without a seam.</summary>
    public sealed partial class WorldPaint
    {
        /// <summary>How far a point can change others: the shallow water at a coast.</summary>
        private const int Reach = 46, Part = 256;
        /// <summary>The part of the result that is new since somebody asked.</summary>
        public int NewLeft = int.MaxValue, NewTop = int.MaxValue, NewRight = -1, NewBottom = -1;

        public void Seen() { NewLeft = NewTop = int.MaxValue; NewRight = NewBottom = -1; }
        public void AllNew() { NewLeft = NewTop = 0; NewRight = Width - 1; NewBottom = Height - 1; }

        private byte[] SheetOf(LandGround g)
        {
            if (g.Look != LandGround.From.Own || g.Picture == null) return ground.Sheet(g);
            lock (sheets)
            {
                if (!sheets.TryGetValue(g.Picture, out byte[] s)) sheets.Add(g.Picture, s = ground.Sheet(g));
                return s;
            }
        }

        private void Draw(int l, int t, int r, int b)
        {
            l = Math.Max(0, l - Reach);
            t = Math.Max(0, t - Reach);
            r = Math.Min(Width - 1, r + Reach);
            b = Math.Min(Height - 1, b + Reach);
            int across = (r - l) / Part + 1, down = (b - t) / Part + 1;
            Parallel.For(0, across * down, i =>
            {
                int x = l + i % across * Part, y = t + i / across * Part;
                new Drawer(this, x, y, Math.Min(r, x + Part - 1), Math.Min(b, y + Part - 1)).Draw();
            });
            NewLeft = Math.Min(NewLeft, l);
            NewTop = Math.Min(NewTop, t);
            NewRight = Math.Max(NewRight, r);
            NewBottom = Math.Max(NewBottom, b);
        }

        /// <summary>A small picture of a ground for its button.</summary>
        public uint[] Sample(LandGround g, int size)
        {
            var o = new uint[size * size];
            var c = new float[3];
            byte[] sheet = g == null ? ground.Clean : SheetOf(g), plain = ground.Sheet(Grounds[1]);
            for (int i = 0; i < o.Length; i++)
            {
                int x = Width / 2 + i % size, y = Height / 2 + i / size, p = (y * Width + x) * 3, across = i % size - i / size;
                bool line = g != null && g.IsLine, on = !line || Math.Abs(across + 3 * (float)Math.Sin(i / size * 0.3f)) < g.Width * 0.7f;
                for (int k = 0; k < 3; k++) c[k] = !on ? plain[p + k] : g != null
                    && g.Is == LandGround.Shape.Road ? ground.Shore[k] : sheet == null ? ground.Sea[k] : sheet[p + k];
                if (g != null && on) g.Adjust(c);
                o[i] = palette[Match(c, x, y)];
            }
            return o;
        }

        private static readonly int[] Order = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

        /// <summary>
        /// A colour of the game. Four are found that make the wanted one together, and the place says which of them it gets: so the same
        /// point never changes by itself, and brown stays brown though the game has few browns.
        /// </summary>
        private byte Match(float[] c, int x, int y)
        {
            Span<byte> four = stackalloc byte[4];
            float r = 0, g = 0, b = 0;
            for (int i = 0; i < 4; i++)
            {
                byte at = nearest[Quarter(c[0] + r) << 12 | Quarter(c[1] + g) << 6 | Quarter(c[2] + b)];
                uint p = palette[at];
                r += (c[0] - (p >> 16 & 255)) * 0.85f;
                g += (c[1] - (p >> 8 & 255)) * 0.85f;
                b += (c[2] - (p & 255)) * 0.85f;
                int k = i;
                for (; k > 0 && Light(four[k - 1]) > Light(at); k--) four[k] = four[k - 1];
                four[k] = at;
            }
            return four[Order[(y & 3) * 4 + (x & 3)] >> 2];
        }
        private int Light(byte at) { uint p = palette[at]; return (int)((p >> 16 & 255) * 3 + (p >> 8 & 255) * 6 + (p & 255)); }
        private static int Quarter(float v) { return v <= 0 ? 0 : v >= 255 ? 63 : (int)v >> 2; }

        // ---- Copying land

        /// <summary>Copies squares as they look now, with the land around them, to be put down elsewhere.</summary>
        public LandPiece CopyOf(int x, int y, int across, int down)
        {
            x = Clamp(x, Across); y = Clamp(y, Down);
            var p = new LandPiece(Math.Max(1, Math.Min(Math.Min(across, LandPiece.MostSquares), Width / Size - x)), Math.Max(1,
                Math.Min(Math.Min(down, LandPiece.MostSquares), Height / Size - y)));
            int l = x * Size - LandPiece.Around, t = y * Size - LandPiece.Around;
            for (int j = 0; j < p.Height; j++)
                for (int i = 0; i < p.Width; i++)
                {
                    int q = Unlined(Folded(l + i, Width), Width) + Unlined(Folded(t + j, Height), Height) * Width, to = j * p.Width + i;
                    uint c = palette[Result[q]];
                    p.Rgb[to * 3] = (byte)(c >> 16);
                    p.Rgb[to * 3 + 1] = (byte)(c >> 8);
                    p.Rgb[to * 3 + 2] = (byte)c;
                    p.Sea[to] = Wet[q];
                    p.Block[to] = Blocked(q);
                    p.Road[to] = Leading(q);
                }
            for (int j = 0; j < p.Down; j++)
                for (int i = 0; i < p.Across; i++)
                {
                    p.High[j * p.Across + i] = ground.HighIn(p.Rgb, p.Width, LandPiece.Around + i * Size, LandPiece.Around + j * Size);
                    p.Words[j * p.Across + i] = WordOf(x + i, y + j) ?? "";
                }
            return p;
        }

        /// <summary>Gives a ground the look of a part of this map.</summary>
        public void Cut(LandGround g, int x, int y, int w, int h)
        {
            var px = new uint[w * h];
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++) px[j * w + i] = palette[Result[Unlined(Clamp(y + j, Height), Height) * Width + Unlined(Clamp(x + i,
                    Width), Width)]];
            g.TakePicture(px, w, h);
        }

        /// <summary>Beyond the edge of the map the land goes on as its mirror image.</summary>
        private static int Folded(int v, int size) { return Clamp(v < 0 ? -v : v >= size ? 2 * size - 2 - v : v, size); }

        /// <summary>Steps off a yellow line of the map, onto the point beside it.</summary>
        private int Unlined(int v, int size) { return ground.HasGrid && v % Size == 0 ? Math.Min(size - 1, v + 1) : v; }

        /// <summary>The word of the old map for a square; the painting sets it.</summary>
        public Func<int, int, string> OldWord = (x, y) => null;

        /// <summary>True where nobody can walk.</summary>
        /// <summary>A road one can walk on. However thin it is, it must lead over the water.</summary>
        public bool Leading(int p)
        {
            byte k = what[p];
            if (k == 0 || k == UserPicture) return false;
            if (k != CopiedLand) return Grounds[k - 1].Is == LandGround.Shape.Road && Grounds[k - 1].Walk;
            LandPiece piece = Pieces[Squares[from[p] - 1].Piece];
            return piece.Road[InPiece(p, from[p] - 1, piece)];
        }

        /// <summary>A number for all that the game needs beside the picture: where one can walk, and the ground of each square.</summary>
        public long Rules()
        {
            unchecked
            {
                long h = 1469598103934665603;
                for (int i = 0; i < what.Length; i++) h = (h ^ (Blocked(i) ? 1 : 0) + (Leading(i) ? 2 : 0) + 7) * 1099511628211;
                for (int i = 0; i < Squares.Length; i++) foreach (char c in WordOf(i % Across,
                    i / Across) ?? "-") h = (h ^ char.ToLowerInvariant(c)) * 1099511628211;
                return h;
            }
        }

        public bool Blocked(int p)
        {
            byte k = what[p];
            if (k == 0 || k == UserPicture) return oldSea[p];
            if (k != CopiedLand) return !Grounds[k - 1].Walk;
            LandPiece piece = Pieces[Squares[from[p] - 1].Piece];
            return piece.Block[InPiece(p, from[p] - 1, piece)];
        }

        /// <summary>What the game calls the ground of a square now: the word of what fills most of it.</summary>
        public string WordOf(int sx, int sy)
        {
            var count = new Dictionary<string, int>();
            int most = 0;
            string best = null;
            for (int y = sy * Size; y < Math.Min(Height, (sy + 1) * Size); y += 2)
                for (int x = sx * Size; x < Math.Min(Width, (sx + 1) * Size); x += 2)
                {
                    int p = y * Width + x;
                    byte k = what[p];
                    string w = null;
                    if (k == CopiedLand) { Square s = Squares[from[p] - 1]; w = Pieces[s.Piece].Words[s.Y * Pieces[s.Piece].Across + s.X]; }
                    else if (k != 0 && k != UserPicture) w = Grounds[k - 1].Word;
                    if (string.IsNullOrEmpty(w)) w = OldWord(sx, sy);
                    if (w == null) continue;
                    count.TryGetValue(w, out int n);
                    count[w] = ++n;
                    if (n > most) { most = n; best = w; }
                }
            return best;
        }
    }
}
