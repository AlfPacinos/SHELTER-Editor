using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace OFFalloutEditor
{
    /// <summary>
    /// The squares, and how they meet: what every point of the map belongs to. A square alone is a round spot, squares of one kind grow
    /// together, corners go round, and rivers and roads find the way to their neighbours.
    /// </summary>
    public sealed partial class WorldPaint
    {
        /// <summary>How far a square can reach into the ones beside it.</summary>
        private const int Spread = 104;
        private const float Soft = 0.46f;
        /// <summary>For each point: the number of its ground, the square it comes from (plus one), and if it is water.</summary>
        private readonly byte[] what;
        private readonly ushort[] from;
        public readonly bool[] Wet;

        public byte What(int point) { return what[point]; }

        /// <summary>Puts one kind of ground on squares. Number 0 gives the old map back.</summary>
        public void Place(IEnumerable<(int X, int Y)> where, byte number)
        {
            LandGround g = GroundOf(number);
            foreach (var p in where)
            {
                if (p.X < 0 || p.Y < 0 || p.X >= Across || p.Y >= Down) continue;
                int i = p.Y * Across + p.X;
                Square s = Squares[i];
                if (number == 0) s = default;
                else if (g.IsLine) { s.Line = number; Set(p.X, p.Y, s, true); continue; }
                else s = new Square { Ground = number, Line = g.IsWater ? (byte)0 : s.Line };
                Set(p.X, p.Y, s);
            }
            Placed();
        }

        /// <summary>Takes only rivers and roads off the squares.</summary>
        public void Unline(IEnumerable<(int X, int Y)> where)
        {
            foreach (var p in where)
            {
                if (p.X < 0 || p.Y < 0 || p.X >= Across || p.Y >= Down) continue;
                Square s = Squares[p.Y * Across + p.X];
                if (s.Line == 0) continue;
                s.Line = 0;
                Set(p.X, p.Y, s, true);
            }
            Placed();
        }

        /// <summary>Puts a copied piece down with its upper left square here.</summary>
        public void Place(LandPiece piece, int x, int y)
        {
            int number = Pieces.IndexOf(piece);
            if (number < 0) { number = Pieces.Count; Pieces.Add(piece); }
            for (int j = 0; j < piece.Down; j++)
                for (int i = 0; i < piece.Across; i++)
                    if (x + i >= 0 && y + j >= 0 && x + i < Across && y + j < Down)
                        Set(x + i, y + j, new Square { Ground = CopiedLand, Piece = (short)number, X = (short)i, Y = (short)j });
            Placed();
        }

        /// <summary>A line leaves what the brush painted under it. All else takes its place.</summary>
        private void Set(int x, int y, Square s, bool line = false)
        {
            int l = x * Size, t = y * Size, r = Math.Min(Width, l + Size) - 1, b = Math.Min(Height, t + Size) - 1;
            bool painted = false;
            for (int j = t; j <= b; j++)
                for (int i = j * Width + l; i <= j * Width + r; i++)
                {
                    if (line ? Over[i] == 0 : Brush[i] == 0) continue;
                    if (!line) Brush[i] = 0;
                    Over[i] = 0;
                    painted = true;
                }
            if (!painted && Squares[y * Across + x].Equals(s)) return;
            Squares[y * Across + x] = s;
            Touched(l, t, r, b);
            newLeft = Math.Min(newLeft, l); newTop = Math.Min(newTop, t); newRight = Math.Max(newRight, r); newBottom = Math.Max(newBottom, b);
        }

        private int newLeft = int.MaxValue, newTop = int.MaxValue, newRight = -1, newBottom = -1;

        /// <summary>Draws all squares that were just put down in one go.</summary>
        private void Placed()
        {
            if (newRight >= newLeft) Change(newLeft, newTop, newRight, newBottom);
            newLeft = newTop = int.MaxValue;
            newRight = newBottom = -1;
        }

        /// <summary>Works out again what the points here belong to, then draws them.</summary>
        private void Change(int l, int t, int r, int b)
        {
            Version++;
            l = Math.Max(0, l - Spread);
            t = Math.Max(0, t - Spread);
            r = Math.Min(Width - 1, r + Spread);
            b = Math.Min(Height - 1, b + Spread);
            Look(l / Size, t / Size, r / Size, b / Size);
            Parallel.For(t, b + 1, y => { for (int x = l; x <= r; x++) Resolve(x, y); });
            Draw(l, t, r, b);
        }

        private bool[] lines, calm;

        /// <summary>Squares in the middle of many of their kind, and squares without a river or road near, need no work for each point.</summary>
        private void Look(int l, int t, int r, int b)
        {
            if (lines == null) { lines = new bool[Squares.Length]; calm = new bool[Squares.Length]; }
            for (int y = t; y <= b; y++)
                for (int x = l; x <= r; x++)
                {
                    byte kind = Squares[y * Across + x].Ground;
                    bool one = kind != CopiedLand, line = false;
                    for (int j = -2; j <= 2; j++)
                        for (int i = -2; i <= 2; i++)
                        {
                            one &= At(x + i, y + j).Ground == kind;
                            line |= Math.Abs(i) < 2 && Math.Abs(j) < 2 && At(x + i, y + j).Line != 0;
                        }
                    calm[y * Across + x] = one;
                    lines[y * Across + x] = line;
                }
        }

        private Square At(int x, int y) { return Squares[Clamp(y, Down) * Across + Clamp(x, Across)]; }

        private void Resolve(int x, int y)
        {
            int p = y * Width + x;
            byte brush = Brush[p];
            what[p] = 0;
            from[p] = 0;
            Wet[p] = oldSea[p];
            int here = y / Size * Across + x / Size;
            if ((brush == 0 || Over[p] == 0) && lines[here])
            {
                byte line = LineAt(x, y, x / Size, y / Size);
                if (line != 0) { what[p] = line; Wet[p] = Grounds[line - 1].IsWater; return; }
            }
            if (brush == OldMap) return;
            if (brush == UserPicture) { what[p] = brush; return; }
            if (brush != 0) { what[p] = brush; Wet[p] = Grounds[brush - 1].IsWater; return; }
            if (calm[here])
            {
                byte all = Squares[here].Ground;
                if (all == 0) return;
                what[p] = all;
                from[p] = (ushort)(here + 1);
                Wet[p] = Grounds[all - 1].IsWater;
                return;
            }

            // Each square has a soft weight around it. The kind with the most of it wins the point.
            float wx = x + 0.5f + 32f * WorldNoise.At(x, y, 83, 71) + 13f * WorldNoise.At(x, y, 31, 72) + 3f * WorldNoise.At(x, y, 7, 75);
            float wy = y + 0.5f + 32f * WorldNoise.At(x, y, 83, 73) + 13f * WorldNoise.At(x, y, 31, 74) + 3f * WorldNoise.At(x, y, 7, 76);
            int sx = (int)Math.Floor(wx / Size), sy = (int)Math.Floor(wy / Size);
            bool any = false;
            for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) any |= At(sx + i, sy + j).Ground != 0;
            if (!any) return;
            Span<float> ax = stackalloc float[3], ay = stackalloc float[3];
            for (int i = 0; i < 3; i++) { ax[i] = Weight(wx / Size - sx - i + 0.5f); ay[i] = Weight(wy / Size - sy - i + 0.5f); }
            float best = -1;
            int win = 0;
            Square won = default;
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    Square s = At(sx + i, sy + j);
                    float sum = 0;
                    for (int v = -1; v <= 1; v++)
                        for (int u = -1; u <= 1; u++)
                            if (Joins(At(sx + u, sy + v), s, u - i, v - j)) sum += ax[u + 1] * ay[v + 1];
                    // Two corners that touch become one.
                    if (s.Ground != 0) sum += 0.05f + (s.Ground != CopiedLand && Grounds[s.Ground - 1].Is != LandGround.Shape.Flat ? 0.05f : 0);
                    if (sum <= best + 1e-6f) continue;
                    best = sum;
                    won = s;
                    win = Clamp(sy + j, Down) * Across + Clamp(sx + i, Across);
                }
            if (won.Ground == 0) return;
            what[p] = won.Ground;
            from[p] = (ushort)(win + 1);
            if (won.Ground != CopiedLand) { Wet[p] = Grounds[won.Ground - 1].IsWater; return; }
            int q = InPiece(p, win, Pieces[won.Piece]);
            Wet[p] = Pieces[won.Piece].Sea[q];
        }

        private static float Weight(float d) { return 1 - WorldNoise.Soft(0.5f - Soft, 0.5f + Soft, Math.Abs(d)); }

        /// <summary>One ground, or two squares that also lie side by side in the piece they were copied from.</summary>
        private static bool Joins(Square a, Square b, int dx, int dy)
        {
            if (a.Ground != b.Ground) return false;
            return a.Ground != CopiedLand || a.Piece == b.Piece && a.X - b.X == dx && a.Y - b.Y == dy;
        }

        /// <summary>The point of a copied piece that belongs to a point of the map.</summary>
        private int InPiece(int point, int square, LandPiece piece)
        {
            Square s = Squares[square];
            int x = point % Width - square % Across * Size + s.X * Size + LandPiece.Around,
                y = point / Width - square / Across * Size + s.Y * Size + LandPiece.Around;
            return Clamp(y, piece.Height) * piece.Width + Clamp(x, piece.Width);
        }

        // ---- Rivers and roads

        private float NodeX(int cx, int cy) { return (cx + 0.5f + 0.2f * WorldNoise.Dice(cx, cy, 81)) * Size; }
        private float NodeY(int cx, int cy) { return (cy + 0.5f + 0.2f * WorldNoise.Dice(cx, cy, 82)) * Size; }

        private byte LineAt(int x, int y, int cx, int cy)
        {
            byte found = 0;
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    int sx = cx + i, sy = cy + j;
                    if (sx < 0 || sy < 0 || sx >= Across || sy >= Down) continue;
                    byte line = Squares[sy * Across + sx].Line;
                    // A road goes over a river, not under it.
                    if (line == 0 || found != 0 && Grounds[line - 1].IsWater) continue;
                    if (Near(x, y, sx, sy, line, Grounds[line - 1])) found = line;
                }
            return found;
        }

        /// <summary>
        /// A line comes into a square in the middle between two and goes out in the same way, in one soft bend. So it has no corners.
        /// </summary>
        private bool Near(int x, int y, int sx, int sy, byte line, LandGround g)
        {
            bool river = g.IsWater;
            float nx = NodeX(sx, sy), ny = NodeY(sx, sy);
            if (Math.Abs(x - nx) > Size * 1.7f || Math.Abs(y - ny) > Size * 1.7f) return false;
            float bend = river ? 13f : 9f, small = river ? 3f : 1f;
            float wx = x + bend * WorldNoise.At(x, y, 41, 83) + small * WorldNoise.At(x, y, 13, 86);
            float wy = y + bend * WorldNoise.At(x, y, 41, 84) + small * WorldNoise.At(x, y, 13, 87);
            float half = g.Width * 0.5f * (river ? 1 + 0.2f * WorldNoise.At(x, y, 23, 85) : 1);
            Span<float> ex = stackalloc float[8], ey = stackalloc float[8];
            int joined = 0;
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    if (i == 0 && j == 0 || !Leads(sx, sy, i, j, line, river)) continue;
                    // Half the way to its own kind, which comes from there. All the way into a lake.
                    float part = HasLine(sx + i, sy + j, line) ? 0.5f : 1f;
                    ex[joined] = nx + (NodeX(sx + i, sy + j) - nx) * part;
                    ey[joined++] = ny + (NodeY(sx + i, sy + j) - ny) * part;
                }
            if (joined == 0) return Within(wx - nx, wy - ny, g.Width * 1.3f);
            if (joined == 2)
            {
                float px = ex[0], py = ey[0];
                for (int k = 1; k <= 10; k++)
                {
                    float t = k / 10f, u = 1 - t, qx = u * u * ex[0] + 2 * u * t * nx + t * t * ex[1], qy = u * u * ey[0] + 2 * u * t * ny + t * t * ey[1];
                    if (Beside(wx, wy, px, py, qx, qy, half, half)) return true;
                    px = qx;
                    py = qy;
                }
                return false;
            }
            // A river begins thin.
            for (int k = 0; k < joined; k++) if (Beside(wx, wy, nx, ny, ex[k], ey[k], joined == 1 && river ? half * 0.35f : half, half)) return true;
            return false;
        }

        private static bool Within(float x, float y, float far) { return x * x + y * y <= far * far; }

        /// <summary>By a straight piece that can be thinner at its start.</summary>
        private static bool Beside(float x, float y, float x0, float y0, float x1, float y1, float from, float to)
        {
            float dx = x1 - x0, dy = y1 - y0, k = Math.Max(0, Math.Min(1, ((x - x0) * dx + (y - y0) * dy) / Math.Max(1e-4f, dx * dx + dy * dy)));
            return Within(x - x0 - dx * k, y - y0 - dy * k, from + (to - from) * k);
        }

        private bool Leads(int sx, int sy, int i, int j, byte line, bool river)
        {
            if (!Meets(sx + i, sy + j, line, river)) return false;
            // Across a corner only when there is no way round it.
            return i == 0 || j == 0 || !Meets(sx + i, sy, line, river) && !Meets(sx, sy + j, line, river) && HasLine(sx + i, sy + j, line);
        }

        private bool HasLine(int x, int y, byte line) { return x >= 0 && y >= 0 && x < Across && y < Down && Squares[y * Across + x].Line == line; }

        private bool Meets(int x, int y, byte line, bool river)
        {
            if (x < 0 || y < 0 || x >= Across || y >= Down) return false;
            Square s = Squares[y * Across + x];
            if (s.Line == line) return true;
            if (!river) return false;
            if (s.Ground == CopiedLand) { LandPiece p = Pieces[s.Piece]; return p.Sea[(LandPiece.Around + s.Y * Size + Size / 2) * p.Width +
                LandPiece.Around + s.X * Size + Size / 2]; }
            if (s.Ground != 0) return Grounds[s.Ground - 1].IsWater;
            return oldSea[Clamp(y * Size + Size / 2, Height) * Width + Clamp(x * Size + Size / 2, Width)];
        }
    }
}
