using System.Collections.Generic;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// Hex neighbours by their place on screen. The game's hex numbers shift with the column, but on screen
    /// every hex has the same 6 neighbours and the same 12 hexes two steps away, in the same directions.
    /// </summary>
    public static class HexLattice
    {
        /// <summary>Screen offsets of the 6 neighbours, then the 12 hexes two steps away, in a fixed order.</summary>
        public static readonly Vector2Int[] Offsets;
        /// <summary>Columns and rows Step can cross at once: enough for the widest scenery.</summary>
        private const int Reach = 16;
        private static readonly Dictionary<Vector2Int, Vector2Int>[] steps = { new Dictionary<Vector2Int, Vector2Int>(), new Dictionary<Vector2Int, Vector2Int>() };

        static HexLattice()
        {
            for (int parity = 0; parity < 2; parity++)
            {
                int hx = 100 + parity, hy = 100;
                Center(BuildingGeometry.Tile(hx, hy), out Vector2Int c);
                for (int dy = -Reach; dy <= Reach; dy++)
                    for (int dx = -Reach; dx <= Reach; dx++)
                    {
                        Center(BuildingGeometry.Tile(hx + dx, hy + dy), out Vector2Int n);
                        steps[parity][n - c] = new Vector2Int(dx, dy);
                    }
            }
            var ring1 = new List<Vector2Int> { new Vector2Int(32, 0), new Vector2Int(16, 12), new Vector2Int(-16, 12), new Vector2Int(-32, 0), new Vector2Int(-16, -12), new Vector2Int(16, -12) };
            var all = new List<Vector2Int>(ring1);
            foreach (var a in ring1)
                foreach (var b in ring1)
                {
                    Vector2Int s = a + b;
                    if (s != Vector2Int.zero && !all.Contains(s)) all.Add(s);
                }
            Offsets = all.ToArray();
        }

        private static void Center(int tile, out Vector2Int c)
        {
            MapScenePainter.HexCenter(tile, out float x, out float y);
            c = new Vector2Int(Mathf.RoundToInt(x), Mathf.RoundToInt(y));
        }

        /// <summary>The hexes on a straight line across the screen, both ends too, each beside the one before it.</summary>
        public static List<int> Line(int a, int b)
        {
            var line = new List<int> { a };
            MapScenePainter.HexCenter(a, out float ax, out float ay);
            MapScenePainter.HexCenter(b, out float bx, out float by);
            int steps = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(bx - ax) / 4f, Mathf.Abs(by - ay) / 3f));
            for (int i = 1; i <= steps; i++)
            {
                int hex = i == steps ? b : HexMath.WorldToHex(Mathf.Lerp(ax, bx, i / (float)steps), Mathf.Lerp(ay, by, i / (float)steps), out _);
                if (hex >= 0 && line[line.Count - 1] != hex) line.Add(hex);
            }
            return line;
        }

        /// <summary>The hex at a screen offset from a hex, or -1 off the map.</summary>
        public static int Step(int tile, Vector2Int offset)
        {
            int hx = BuildingGeometry.Hx(tile), hy = BuildingGeometry.Hy(tile);
            if (!steps[hx & 1].TryGetValue(offset, out Vector2Int d)) return -1;
            int nx = hx + d.x, ny = hy + d.y;
            if (nx < 0 || ny < 0 || nx >= MapConstants.HexWidth || ny >= MapConstants.HexWidth) return -1;
            return BuildingGeometry.Tile(nx, ny);
        }

        public static IEnumerable<int> Ring1(int tile)
        {
            for (int i = 0; i < 6; i++)
            {
                int n = Step(tile, Offsets[i]);
                if (n >= 0) yield return n;
            }
        }

        /// <summary>One bit per hex around (6 neighbours, then 12 further out): set where the test is true.</summary>
        public static int Signature(int tile, System.Func<int, bool> test)
        {
            int sig = 0;
            for (int i = 0; i < Offsets.Length; i++)
            {
                int n = Step(tile, Offsets[i]);
                if (n >= 0 && test(n)) sig |= 1 << i;
            }
            return sig;
        }

        /// <summary>Hexes within a radius (in neighbour steps) of a hex.</summary>
        public static HashSet<int> Disc(int tile, int radius)
        {
            var set = new HashSet<int> { tile };
            var frontier = new List<int> { tile };
            for (int r = 0; r < radius; r++)
            {
                var next = new List<int>();
                foreach (int t in frontier)
                    foreach (int n in Ring1(t))
                        if (set.Add(n)) next.Add(n);
                frontier = next;
            }
            return set;
        }
    }
}
