using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Cave modules: pieces of 10 x 10 squares cut out of an original cave, each a room, corridor, bend, junction or dead
    /// end. A module opens on a side when the cave's floor crosses that side in one gap. A gap that reaches the corner
    /// square makes an open corner: rooms are made of modules with open corners, so no rock is left where four of them meet.
    /// </summary>
    public static class CaveModules
    {
        public const int Size = 10;
        /// <summary>Sides: north is a smaller row, east a bigger column. On screen the map is mirrored, so east is to the left.</summary>
        public const int N = 1, E = 2, S = 4, W = 8;

        public sealed class Module
        {
            /// <summary>Which sides are open (N, E, S, W).</summary>
            public int Sides;
            /// <summary>Which corner squares are floor: bit 0 north west, 1 north east, 2 south east, 3 south west.</summary>
            public int Corners;
            public int Source, X0, Y0;
            /// <summary>Where it was cut: map name and square, the same every time the game maps are read.</summary>
            public string Origin = "";
            /// <summary>The library entry of a module edited or made by the user; null for a piece of an original cave.</summary>
            public CaveModuleLibrary.Entry Entry;
            /// <summary>Hidden modules are never picked by Generate.</summary>
            public bool Hidden;
            /// <summary>Where each side's opening starts and ends along the side (0..9), by side N, E, S, W.</summary>
            public readonly int[] From = new int[4], To = new int[4];
            /// <summary>How much of the module is floor (0..1): rooms are open, corridors narrow.</summary>
            public float Fill;
            public bool Open(int side) { return (Sides & (1 << side)) != 0; }
        }

        /// <summary>Cuts every module out of a style's caves. Overlapping cuts of the same shape keep only the best centred one.</summary>
        public static List<Module> Cut(CaveBrush.Style style)
        {
            var found = new List<(Module m, float score)>();
            foreach (var group in style.Samples.GroupBy(s => s.Source))
            {
                var open = new bool[10000];
                foreach (CaveBrush.SquareSample s in group) open[s.Square] = (s.Key & 256) == 0;
                for (int y0 = 1; y0 + Size < 100; y0++)
                    for (int x0 = 1; x0 + Size < 100; x0++)
                    {
                        Module m = Try(group.Key, x0, y0, open, false, out float score, out _);
                        if (m != null) found.Add((m, score));
                    }
            }
            // Best first; a cut that overlaps a kept cut of the same shape by more than a quarter is left out.
            var kept = new List<Module>();
            foreach (var f in found.OrderBy(f => f.score))
            {
                bool clash = kept.Any(k => k.Source == f.m.Source && k.Sides == f.m.Sides && k.Corners == f.m.Corners
                    && System.Math.Abs(k.X0 - f.m.X0) < Size * 3 / 4 && System.Math.Abs(k.Y0 - f.m.Y0) < Size * 3 / 4);
                if (!clash) kept.Add(f.m);
            }
            return kept;
        }

        /// <summary>
        /// The module in a 10 x 10 window, or null and why not. Modules made by the user may have pillars, and need no floor
        /// outside the window.
        /// </summary>
        internal static Module Try(int src, int x0, int y0, bool[] open, bool user, out float score, out string why)
        {
            score = 0;
            why = null;
            bool Is(int x, int y) { return open[(y0 + y) * 100 + x0 + x]; }
            int floor = 0;
            for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++) if (Is(x, y)) floor++;
            if (floor < 12) { why = "It needs at least 12 walkable floor squares inside the frame; it has " + floor + "."; return null; }
            var m = new Module { Source = src, X0 = x0, Y0 = y0, Fill = floor / (float)(Size * Size) };
            for (int side = 0; side < 4; side++)
            {
                // The squares along the side, in order.
                var runs = new List<(int a, int b)>();
                int start = -1;
                for (int i = 0; i <= Size; i++)
                {
                    bool o = i < Size && Edge(side, i, Is);
                    if (o && start < 0) start = i;
                    if (!o && start >= 0) { runs.Add((start, i - 1)); start = -1; }
                }
                if (runs.Count == 0) continue;
                if (runs.Count > 1) { why = "The " + SideName(side) + " side has " + runs.Count + " separate openings; a side can have only one."; return null; }
                var (a, b) = runs[0];
                int width = b - a + 1;
                if (width < 3) { why = "The opening on the " + SideName(side) + " side is " + width + " square(s) wide; it needs at least 3."; return null; }
                // The floor must cross the side, not just touch it: the squares just outside are floor too.
                int outside = 0;
                for (int i = a; i <= b; i++) if (Outside(side, i, x0, y0, open)) outside++;
                if (!user && outside < width - 1) return null;
                m.Sides |= 1 << side;
                m.From[side] = a;
                m.To[side] = b;
                // Openings into a tunnel are best in the middle of the side; openings inside a room reach the corner.
                if (a > 0 && b < Size - 1) score += System.Math.Abs((a + b) / 2f - (Size - 1) / 2f);
            }
            m.Corners = (Is(0, 0) ? 1 : 0) | (Is(Size - 1, 0) ? 2 : 0) | (Is(Size - 1, Size - 1) ? 4 : 0) | (Is(0, Size - 1) ? 8 : 0);
            if (m.Sides == 0) { why = "No side is open: the floor must reach the edge of the frame on at least one side."; return null; }
            if (!Spread(Is, true, floor)) { why = "The floor is in separate pieces: every opening must lead to the others."; return null; }
            if (!user && !Spread(Is, false, Size * Size - floor)) return null;
            return m;
        }

        private static bool Edge(int side, int i, System.Func<int, int, bool> isOpen)
        {
            switch (side)
            {
                case 0: return isOpen(i, 0);
                case 1: return isOpen(Size - 1, i);
                case 2: return isOpen(i, Size - 1);
                default: return isOpen(0, i);
            }
        }

        private static bool Outside(int side, int i, int x0, int y0, bool[] open)
        {
            int x, y;
            switch (side)
            {
                case 0: x = x0 + i; y = y0 - 1; break;
                case 1: x = x0 + Size; y = y0 + i; break;
                case 2: x = x0 + i; y = y0 + Size; break;
                default: x = x0 - 1; y = y0 + i; break;
            }
            return open[y * 100 + x];
        }

        /// <summary>
        /// Floor: true when all of it is one piece. Rock: true when all of it reaches the edge of the window; rock that does
        /// not is a pillar in the floor, and rooms built of such pieces look like a maze.
        /// </summary>
        private static bool Spread(System.Func<int, int, bool> isOpen, bool floor, int total)
        {
            var seen = new HashSet<int>();
            var queue = new Queue<int>();
            for (int p = 0; p < Size * Size; p++)
            {
                int x = p % Size, y = p / Size;
                bool edge = x == 0 || y == 0 || x == Size - 1 || y == Size - 1;
                if (isOpen(x, y) != floor || (floor ? seen.Count > 0 : !edge)) continue;
                seen.Add(p);
                queue.Enqueue(p);
            }
            while (queue.Count > 0)
            {
                int p = queue.Dequeue(), px = p % Size, py = p / Size;
                foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int nx = px + dx, ny = py + dy;
                    if (nx < 0 || ny < 0 || nx >= Size || ny >= Size || isOpen(nx, ny) != floor) continue;
                    if (seen.Add(ny * Size + nx)) queue.Enqueue(ny * Size + nx);
                }
            }
            return seen.Count == total;
        }

        /// <summary>A side as it lies in the cave planner, where the map is mirrored left to right.</summary>
        public static string SideName(int side) { return side == 0 ? "top" : side == 1 ? "left" : side == 2 ? "bottom" : "right"; }

        /// <summary>The open sides in words, for lists and messages.</summary>
        public static string Describe(Module m)
        {
            string sides = string.Join(", ", new[] { 0, 2, 1, 3 }.Where(m.Open).Select(SideName));
            string kind = m.Corners != 0 ? "Room" : new[] { "Closed", "Dead end", m.Sides == (N | S) || m.Sides == (E | W) ? "Tunnel" : "Bend", "Junction", "Crossing" }[Enumerable.Range(0, 4).Count(m.Open)];
            return kind + ": " + sides;
        }

        /// <summary>A short name for a set of open sides, for reports.</summary>
        public static string Name(int sides)
        {
            string s = ((sides & N) != 0 ? "N" : "") + ((sides & E) != 0 ? "E" : "") + ((sides & S) != 0 ? "S" : "") + ((sides & W) != 0 ? "W" : "");
            return s.Length == 0 ? "-" : s;
        }
    }
}
