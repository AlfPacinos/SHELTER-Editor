using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// A top-view plan of a cave: 50 x 50 cells, each 2 x 2 floor squares of the map.
    /// Cells are rock, walkable floor, or exit (walkable floor with exit grids to the world map).
    /// </summary>
    public sealed class CavePlan
    {
        public const int Size = 50;
        public const byte Rock = 0, Floor = 1, Exit = 2;
        public readonly byte[] Cells = new byte[Size * Size];

        public byte Get(int cx, int cy) { return cx < 0 || cy < 0 || cx >= Size || cy >= Size ? Rock : Cells[cy * Size + cx]; }
        public void Set(int cx, int cy, byte value) { if (cx >= 0 && cy >= 0 && cx < Size && cy < Size) Cells[cy * Size + cx] = value; }
        public bool IsOpen(int cx, int cy) { return Get(cx, cy) != Rock; }
        public int Count(byte value) { return Cells.Count(c => c == value); }
        public void Clear() { for (int i = 0; i < Cells.Length; i++) Cells[i] = Rock; }

        /// <summary>Paints a round brush of the given radius (0 = one cell).</summary>
        public void Paint(int cx, int cy, int radius, byte value)
        {
            for (int y = cy - radius; y <= cy + radius; y++)
                for (int x = cx - radius; x <= cx + radius; x++)
                    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= radius * radius + radius) Set(x, y, value);
        }

        /// <summary>What stops Generate: no floor, or no exit next to the floor.</summary>
        public List<string> Problems()
        {
            var problems = new List<string>();
            if (Count(Floor) + Count(Exit) == 0) problems.Add("Paint the cave floor first (Floor brush).");
            if (Count(Exit) == 0) problems.Add("The cave needs at least one exit: paint an Exit cell at the end of a tunnel.");
            return problems;
        }

        /// <summary>Floor cells that no exit can be reached from.</summary>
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
            return Cells.Where((c, i) => c != Rock && !seen.Contains(i)).Count();
        }
    }
}
