using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// A top-view plan of a cave. It is kept per floor square (100 x 100), but painted in grid cells of 5 x 5 squares.
    /// Cells are rock or walkable floor; entrances are real cave mouths placed on the plan, and their open squares are exits.
    /// </summary>
    public sealed partial class CavePlan
    {
        public const int Size = 100, CellSize = 5, Grid = Size / CellSize;
        public const byte Rock = 0, Floor = 1, Exit = 2;
        public readonly byte[] Cells = new byte[Size * Size];

        /// <summary>A cave mouth placed on the plan: which one, and the square its centre is on.</summary>
        public sealed class Entrance
        {
            public CaveMouth Mouth;
            public int X, Y;
            public IEnumerable<(int x, int y, bool open)> Footprint()
            {
                foreach (var s in Mouth.Squares) yield return (X + s.dx, Y + s.dy, s.open);
            }
        }

        public readonly List<Entrance> Entrances = new List<Entrance>();

        public byte Get(int cx, int cy) { return cx < 0 || cy < 0 || cx >= Size || cy >= Size ? Rock : Cells[cy * Size + cx]; }
        public void Set(int cx, int cy, byte value) { if (cx >= 0 && cy >= 0 && cx < Size && cy < Size) Cells[cy * Size + cx] = value; }
        public bool IsOpen(int cx, int cy) { return Get(cx, cy) != Rock; }
        public int Count(byte value) { return Cells.Count(c => c == value); }
        public void Clear() { for (int i = 0; i < Cells.Length; i++) Cells[i] = Rock; Entrances.Clear(); }

        public CavePlan Clone()
        {
            var c = new CavePlan();
            c.CopyFrom(this);
            return c;
        }

        public void CopyFrom(CavePlan other)
        {
            System.Array.Copy(other.Cells, Cells, Cells.Length);
            Entrances.Clear();
            foreach (Entrance e in other.Entrances) Entrances.Add(new Entrance { Mouth = e.Mouth, X = e.X, Y = e.Y });
        }

        public bool SameAs(CavePlan other)
        {
            return other != null && Cells.SequenceEqual(other.Cells) && Entrances.Count == other.Entrances.Count
                && Entrances.Zip(other.Entrances, (a, b) => a.Mouth == b.Mouth && a.X == b.X && a.Y == b.Y).All(same => same);
        }

        /// <summary>Paints a block of size x size grid cells around grid cell (gx, gy). Entrance squares are not painted over.</summary>
        public void PaintCells(int gx, int gy, int size, byte value)
        {
            var mouth = new HashSet<int>(Entrances.SelectMany(e => e.Footprint()).Select(s => s.y * Size + s.x));
            for (int cy = gy - (size - 1) / 2; cy <= gy + size / 2; cy++)
                for (int cx = gx - (size - 1) / 2; cx <= gx + size / 2; cx++)
                {
                    if (cx < 0 || cy < 0 || cx >= Grid || cy >= Grid) continue;
                    for (int y = cy * CellSize; y < (cy + 1) * CellSize; y++)
                        for (int x = cx * CellSize; x < (cx + 1) * CellSize; x++)
                            if (!mouth.Contains(y * Size + x)) Set(x, y, value);
                }
        }

        /// <summary>Places a cave mouth centred on a square. Its open squares become exits. A mouth with sand keeps the rock round its passage.</summary>
        public Entrance PlaceEntrance(CaveMouth mouth, int x, int y)
        {
            var e = new Entrance { Mouth = mouth, X = x, Y = y };
            Entrances.Add(e);
            foreach (var s in e.Footprint()) if (s.open) Set(s.x, s.y, Exit); else if (mouth.HasSand && Get(s.x, s.y) == Floor) Set(s.x, s.y, Rock);
            return e;
        }

        /// <summary>Removes the entrance that covers a square. Returns false when none does.</summary>
        public bool RemoveEntranceAt(int x, int y)
        {
            Entrance hit = Entrances.LastOrDefault(e => e.Footprint().Any(s => s.x == x && s.y == y));
            if (hit == null) return false;
            Entrances.Remove(hit);
            foreach (var s in hit.Footprint()) if (Get(s.x, s.y) == Exit) Set(s.x, s.y, Rock);
            return true;
        }

        /// <summary>What stops Generate: no floor, or no entrance.</summary>
        public List<string> Problems()
        {
            var problems = new List<string>();
            if (Count(Floor) == 0) problems.Add("Paint the cave floor first (Floor brush).");
            if (Count(Exit) == 0) problems.Add("The cave needs at least one entrance: pick one in the Entrance list and click the grid.");
            return problems;
        }

        /// <summary>Floor cells (of 5 x 5 squares) that no exit can be reached from.</summary>
        public int CutOffCells()
        {
            var seen = new HashSet<int>();
            var queue = new Queue<int>();
            for (int i = 0; i < Cells.Length; i++) if (Cells[i] == Exit) { seen.Add(i); queue.Enqueue(i); }
            while (queue.Count > 0)
            {
                int i = queue.Dequeue(), x = i % Size, y = i / Size;
                foreach (var (nx, ny) in new[] { (x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1) })
                {
                    int n = ny * Size + nx;
                    if (IsOpen(nx, ny) && seen.Add(n)) queue.Enqueue(n);
                }
            }
            int cut = Cells.Where((c, i) => c != Rock && !seen.Contains(i)).Count();
            return (cut + CellSize * CellSize - 1) / (CellSize * CellSize);
        }
    }
}
