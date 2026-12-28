using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace OFFalloutEditor
{
    /// <summary>
    /// A world map made of squares over the map of the game. Each square knows only what it is; how it looks at its edges comes from the
    /// squares beside it. A free brush lies above them. Where there is nothing, the old map stays as it is, point for point.
    /// </summary>
    public sealed partial class WorldPaint
    {
        public const int Size = EncounterBook.SquareSize;
        /// <summary>Numbers in the brush layer and in the squares: nothing here, the picture of the user, and the old map on purpose.</summary>
        public const byte Nothing = 0, UserPicture = 253, CopiedLand = 254, OldMap = 255;

        /// <summary>What one square is. Ground and Line are places in Grounds, plus one. A copied square says which of its piece it is.</summary>
        public struct Square : IEquatable<Square>
        {
            public byte Ground, Line;
            public short Piece, X, Y;
            public bool Equals(Square o) { return Ground == o.Ground && Line == o.Line && Piece == o.Piece && X == o.X && Y == o.Y; }
        }

        public readonly int Width, Height, Across, Down;
        /// <summary>The map of the game, and what comes out, in the game's colours.</summary>
        public readonly byte[] Base, Result;
        public readonly byte[] Brush;
        /// <summary>1 where the brush was used after the rivers and roads, so that it lies over them.</summary>
        public readonly byte[] Over;
        public readonly Square[] Squares;
        public readonly List<LandGround> Grounds = new List<LandGround>();
        public readonly List<LandPiece> Pieces = new List<LandPiece>();
        /// <summary>Sheets made of own pictures. One goes when its picture is no longer used.</summary>
        private readonly System.Runtime.CompilerServices.ConditionalWeakTable<byte[],
            byte[]> sheets = new System.Runtime.CompilerServices.ConditionalWeakTable<byte[], byte[]>();
        private readonly bool[] oldSea;
        private readonly WorldGround ground;
        private readonly uint[] palette;
        private readonly byte[] nearest = new byte[1 << 18];
        private uint[] picture;

        private struct Step { public int X, Y, W, H; public byte[] Was, Now, OverWas, OverNow; public Square[] SquaresWas,
            SquaresNow; public uint[] PictureWas, PictureNow; }
        private readonly List<Step> steps = new List<Step>();
        private int at;
        /// <summary>How many changes were made since the start.</summary>
        public int Made { get; private set; }
        /// <summary>Counts every change, also Undo.</summary>
        public int Version { get; private set; }
        private byte[] before, overBefore;
        private Square[] squaresBefore;
        private uint[] pictureBefore;
        private int left, top, right, bottom;

        public WorldPaint(byte[] map, int width, int height, uint[] palette, WorldGround ground, bool[] oldSea)
        {
            Base = map;
            Width = width;
            Height = height;
            Across = (width + Size - 1) / Size;
            Down = (height + Size - 1) / Size;
            this.palette = palette;
            this.ground = ground;
            this.oldSea = oldSea;
            Brush = new byte[map.Length];
            Over = new byte[map.Length];
            Squares = new Square[Across * Down];
            Result = (byte[])map.Clone();
            what = new byte[map.Length];
            from = new ushort[map.Length];
            Wet = (bool[])oldSea.Clone();
            Grounds.AddRange(LandGround.Ready());
            Parallel.For(0, nearest.Length, i => nearest[i] = Nearest((i >> 12) * 4 + 2, (i >> 6 & 63) * 4 + 2, (i & 63) * 4 + 2));
        }

        /// <summary>The nearest steady colour. A brown must not turn olive, so the tint counts more than the light.</summary>
        private byte Nearest(int r, int g, int b)
        {
            int best = int.MaxValue, at = 1;
            for (int i = 1; i <= 228; i++)
            {
                int dr = r - (int)(palette[i] >> 16 & 255), dg = g - (int)(palette[i] >> 8 & 255), db = b - (int)(palette[i] & 255);
                int far = 2 * dr * dr + 4 * dg * dg + db * db + 5 * (dr - dg) * (dr - dg) + 3 * (dg - db) * (dg - db);
                if (far < best) { best = far; at = i; }
            }
            return (byte)at;
        }

        public uint[] Palette { get { return palette; } }
        public uint[] Picture { get { return picture; } }
        public bool CanUndo { get { return at > 0; } }
        public bool CanRedo { get { return at < steps.Count; } }
        public bool Changed { get { return Squares.Any(s => s.Ground != 0 || s.Line != 0) || Array.Exists(Brush, b => b != 0); } }
        public LandGround GroundOf(byte number) { return number == 0 || number > Grounds.Count ? null : Grounds[number - 1]; }
        public byte NumberOf(string id) { return (byte)(Grounds.FindIndex(g => g.Id == id) + 1); }

        /// <summary>A ground of the user, new here or changed. Every square that has it changes too.</summary>
        public byte Use(LandGround g)
        {
            int had = Grounds.FindIndex(x => x.Id == g.Id);
            if (had < 0 && Grounds.Count >= 250) return 0;
            if (had < 0) { Grounds.Add(g); Version++; return (byte)Grounds.Count; }
            Grounds[had] = g;
            Version++;
            byte number = (byte)(had + 1);
            if (Squares.Any(s => s.Ground == number || s.Line == number) || Array.IndexOf(Brush, number) >= 0) DrawAll();
            return number;
        }

        /// <summary>A painting from its file.</summary>
        public void Restore(List<LandGround> grounds, List<LandPiece> pieces, Square[] squares, byte[] brush, byte[] over, uint[] pixels)
        {
            Grounds.Clear();
            Grounds.AddRange(grounds);
            Pieces.Clear();
            Pieces.AddRange(pieces);
            for (int i = 0; i < Squares.Length; i++) Squares[i] = Right(squares[i]) ? squares[i] : default;
            for (int i = 0; i < Brush.Length; i++) Brush[i] = brush[i] <= Grounds.Count || brush[i] == UserPicture || brush[i] == OldMap ? brush[i] : Nothing;
            Buffer.BlockCopy(over, 0, Over, 0, Over.Length);
            picture = pixels != null && pixels.Length == Brush.Length ? pixels : null;
            DrawAll();
        }

        private bool Right(Square s)
        {
            if (s.Line > Grounds.Count) return false;
            if (s.Ground != CopiedLand) return s.Ground <= Grounds.Count;
            return s.Piece >= 0 && s.Piece < Pieces.Count && s.X >= 0 && s.Y >= 0 && s.X < Pieces[s.Piece].Across && s.Y < Pieces[s.Piece].Down;
        }

        // ---- Steps

        public void Begin()
        {
            before = (byte[])Brush.Clone();
            overBefore = (byte[])Over.Clone();
            squaresBefore = (Square[])Squares.Clone();
            pictureBefore = picture;
            left = Width; top = Height; right = bottom = -1;
        }

        private void Touched(int l, int t, int r, int b)
        {
            left = Math.Min(left, l);
            top = Math.Min(top, t);
            right = Math.Max(right, r);
            bottom = Math.Max(bottom, b);
        }

        /// <summary>The end of a stroke: one step for Undo.</summary>
        public void End()
        {
            if (before == null) return;
            byte[] was = before;
            before = null;
            if (right < left) return;
            var s = new Step { X = left, Y = top, W = right - left + 1, H = bottom - top + 1, PictureWas = pictureBefore, PictureNow = picture,
                SquaresWas = squaresBefore, SquaresNow = (Square[])Squares.Clone() };
            (s.Was, s.Now) = Cut(was, Brush, s);
            (s.OverWas, s.OverNow) = Cut(overBefore, Over, s);
            if (s.Was == s.Now && s.OverWas == s.OverNow && s.PictureWas == s.PictureNow && s.SquaresWas.SequenceEqual(s.SquaresNow)) return;
            steps.RemoveRange(at, steps.Count - at);
            steps.Add(s);
            Made++;
            if (steps.Count > 80) steps.RemoveAt(0);
            at = steps.Count;
        }

        /// <summary>One part from before and after. Equal ones are kept once and empty ones not at all, for there can be many steps.</summary>
        private (byte[], byte[]) Cut(byte[] was, byte[] now, Step s)
        {
            byte[] a = Cut(was, s), b = Cut(now, s);
            return a != null && b != null && a.AsSpan().SequenceEqual(b) ? (a, a) : (a, b);
        }

        private byte[] Cut(byte[] all, Step s)
        {
            var o = new byte[s.W * s.H];
            for (int y = 0; y < s.H; y++) Buffer.BlockCopy(all, (s.Y + y) * Width + s.X, o, y * s.W, s.W);
            return Array.Exists(o, v => v != 0) ? o : null;
        }

        public void Undo() { if (CanUndo) Put(steps[--at], false); }
        public void Redo() { if (CanRedo) Put(steps[at++], true); }

        private void Put(Step s, bool now)
        {
            picture = now ? s.PictureNow : s.PictureWas;
            (now ? s.SquaresNow : s.SquaresWas).CopyTo(Squares, 0);
            Back(now ? s.Now : s.Was, Brush, s);
            Back(now ? s.OverNow : s.OverWas, Over, s);
            Change(s.X, s.Y, s.X + s.W - 1, s.Y + s.H - 1);
        }

        private void Back(byte[] part, byte[] into, Step s)
        {
            for (int y = 0; y < s.H; y++)
                if (part == null) Array.Clear(into, (s.Y + y) * Width + s.X, s.W); else Buffer.BlockCopy(part, y * s.W, into, (s.Y + y) * Width + s.X, s.W);
        }

        private static int Clamp(int v, int size) { return v < 0 ? 0 : v >= size ? size - 1 : v; }

        // ---- The free brush

        /// <summary>A way of the brush through many points, drawn once at its end. The edge is ragged, only a line is even.</summary>
        public void Way(float x, float y, List<(float X, float Y)> points, float size, byte number)
        {
            LandGround g = GroundOf(number);
            bool even = g != null && g.IsLine;
            int l = int.MaxValue, t = int.MaxValue, r = -1, b = -1;
            foreach (var p in points)
            {
                Dab(x, y, p.X, p.Y, size, number, even, ref l, ref t, ref r, ref b);
                x = p.X;
                y = p.Y;
            }
            if (r < l) return;
            Touched(l, t, r, b);
            Change(l, t, r, b);
        }

        public void Stroke(float x0, float y0, float x1, float y1, float size, byte number) { Way(x0, y0, new List<(float, float)> { (x1, y1) },
            size, number); }

        private void Dab(float x0, float y0, float x1, float y1, float size, byte number, bool even, ref int left, ref int top, ref int right, ref int bottom)
        {
            float radius = Math.Max(1f, size / 2f), reach = even ? radius : radius * 1.3f + 1;
            int l = Clamp((int)(Math.Min(x0, x1) - reach), Width), t = Clamp((int)(Math.Min(y0, y1) - reach), Height);
            int r = Clamp((int)(Math.Max(x0, x1) + reach + 1), Width), b = Clamp((int)(Math.Max(y0, y1) + reach + 1), Height);
            float dx = x1 - x0, dy = y1 - y0, all = Math.Max(1e-4f, dx * dx + dy * dy);
            for (int y = t; y <= b; y++)
                for (int x = l; x <= r; x++)
                {
                    float k = Math.Max(0, Math.Min(1, ((x - x0) * dx + (y - y0) * dy) / all));
                    float ox = x - x0 - dx * k, oy = y - y0 - dy * k, far = (float)Math.Sqrt(ox * ox + oy * oy);
                    float edge = even ? radius : radius * (1 + 0.2f * WorldNoise.At(x, y, 14 + radius * 0.3f, 5) + 0.1f * WorldNoise.At(x, y, 5, 6));
                    if (far <= edge) { Brush[y * Width + x] = number; Over[y * Width + x] = 1; }
                }
            left = Math.Min(left, l); top = Math.Min(top, t); right = Math.Max(right, r); bottom = Math.Max(bottom, b);
        }

        /// <summary>A picture of the user over the whole map, already cut to its size.</summary>
        public void Lay(uint[] pixels) { All(() => { picture = pixels; Fill(Brush, UserPicture); Fill(Over, 1); }); }

        /// <summary>Takes everything away. What was there before comes back with Undo.</summary>
        public void Clear() { All(() => { Fill(Brush, Nothing); Array.Clear(Squares, 0, Squares.Length); }); }

        private static void Fill(byte[] into, byte with) { for (int i = 0; i < into.Length; i++) into[i] = with; }

        private void All(Action change)
        {
            Begin();
            change();
            Touched(0, 0, Width - 1, Height - 1);
            End();
            DrawAll();
        }

        private void DrawAll() { Change(0, 0, Width - 1, Height - 1); }
    }
}
