using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// The sand of a mouth that leads out into the desert. In every original it fills the passage from the way out to one
    /// straight column of edge tiles (cav4012 to cav4014, or cav4015 to cav4017 the other way round), and the cave floor
    /// starts behind that column. The game has no edge tiles for the other two directions.
    /// </summary>
    public sealed partial class CaveMouth
    {
        /// <summary>1 when the sand lies on the +x side of the seam, -1 for the other side, 0 without sand.</summary>
        internal int Outward;
        /// <summary>The column of the seam, relative to the centre.</summary>
        internal int Seam;
        public bool HasSand { get { return Outward != 0; } }
        /// <summary>The hexes people walk on in the original passage: column and row relative to the first hex of the centre square.</summary>
        internal readonly List<(int dx, int dy)> Passage = new List<(int, int)>();
        /// <summary>The sand and edge tiles of the original, relative to the centre.</summary>
        internal readonly Dictionary<(int, int), int> Sand = new Dictionary<(int, int), int>();
        /// <summary>Which sand tile lies beside (true: +x) or below (false: +y) which in the originals.</summary>
        internal HashSet<(int, int, bool)> Pairs;
        internal readonly List<int> EdgeTiles = new List<int>();

        /// <summary>Columns of cave floor that come along behind the seam, and squares of rock kept round the passage.</summary>
        internal const int Throat = 3, RockRound = 4;
        private const int LongestPassage = 18;

        /// <summary>0 for any other tile, 1 for an edge tile with sand on the +x side, -1 for the other side.</summary>
        internal static int EdgeSide(ProtoDatabase db, int tile)
        {
            string n = tile < db.TileNames.Length ? (db.TileNames[tile] ?? "").ToLowerInvariant() : "";
            if (n.Length < 7 || !n.StartsWith("cav40") || !int.TryParse(n.Substring(5, 2), out int i)) return 0;
            return i >= 12 && i <= 14 ? 1 : i >= 15 && i <= 17 ? -1 : 0;
        }

        private static HashSet<(int, int, bool)> SandPairs(IEnumerable<FalloutMap> maps, ProtoDatabase db)
        {
            var pairs = new HashSet<(int, int, bool)>();
            foreach (FalloutMap map in maps)
                for (int e = 0; e < 3; e++)
                {
                    if (!map.HasElevation(e)) continue;
                    int T(int s) { return (int)(map.Tiles[e][s] & 0x0FFF); }
                    for (int s = 0; s < 9900; s++)
                    {
                        if (!CaveBrush.IsOutdoor(db, T(s))) continue;
                        if (s % 100 < 99 && CaveBrush.IsOutdoor(db, T(s + 1))) pairs.Add((T(s), T(s + 1), true));
                        if (CaveBrush.IsOutdoor(db, T(s + 100))) pairs.Add((T(s), T(s + 100), false));
                    }
                }
            return pairs;
        }

        /// <summary>Learns the passage with sand that the exit grids stand in. Returns its squares, the first of the cave included; null when there is no sand.</summary>
        private HashSet<int> LearnSand(FalloutMap map, int e, List<int> exits, ProtoDatabase db, HashSet<(int, int, bool)> pairs)
        {
            int T(int s) { return (int)(map.Tiles[e][s] & 0x0FFF); }
            int cx = At % 100, cy = At / 100;
            HashSet<int> blocked = CaveCheck.Blocked(map, e, db);
            var hexes = new HashSet<int>();
            foreach (MapObject o in map.Objects[e].Where(o => PidUtil.IsExitGrid(o.Pid) && o.Tile >= 0 && exits.Contains(CaveBrush.SquareOf(o.Tile)))) if (!hexes.Contains(o.Tile)) hexes.UnionWith(CaveCheck.Walk(o.Tile, blocked));
            var walk = new HashSet<int>(hexes.Select(CaveBrush.SquareOf));
            var seen = new HashSet<int>(exits.Where(s => CaveBrush.IsOutdoor(db, T(s))));
            var queue = new Queue<int>(seen);
            var seam = new List<int>();
            while (queue.Count > 0)
            {
                int s = queue.Dequeue();
                foreach (int n in new[] { s % 100 > 0 ? s - 1 : -1, s % 100 < 99 ? s + 1 : -1, s - 100, s + 100 })
                {
                    if (n < 0 || n > 9999 || !walk.Contains(n) || Math.Abs(n % 100 - cx) > LongestPassage || Math.Abs(n / 100 - cy) > LongestPassage) continue;
                    if (EdgeSide(db, T(n)) != 0) { if (seen.Add(n)) seam.Add(n); }
                    else if (CaveBrush.IsOutdoor(db, T(n)) && seen.Add(n)) queue.Enqueue(n);
                }
            }
            if (seam.Count < 3 || seam.Select(s => s % 100).Distinct().Count() > 1) return null;
            Outward = EdgeSide(db, T(seam[0]));
            Seam = seam[0] % 100 - cx;
            Dir = Outward > 0 ? 1 : 0;
            Pairs = pairs;
            foreach (int s in Enumerable.Range(0, 10000))
            {
                // Sand and edge tiles that the cliffs of the original hide may show beside another cliff.
                int dx = s % 100 - cx, dy = s / 100 - cy;
                bool edge = EdgeSide(db, T(s)) != 0;
                if (Math.Abs(dx) <= LongestPassage && Math.Abs(dy) <= 12 && (edge ? dx == Seam : CaveBrush.IsOutdoor(db, T(s)) && (dx - Seam) * Outward > 0)) Sand[(dx, dy)] = T(s);
                if (edge) EdgeTiles.Add(T(s));
            }
            // The first squares of the cave, so that the seam lies inside the passage.
            var core = new HashSet<int>(seen);
            var row = seam.ToList();
            for (int i = 0; i < Throat; i++)
            {
                row = row.Select(s => s - Outward).Where(s => s / 100 == (s + Outward) / 100 && walk.Contains(s)).ToList();
                core.UnionWith(row);
            }
            foreach (int h in hexes.Where(h => core.Contains(CaveBrush.SquareOf(h)))) Passage.Add((h % 200 - 2 * cx, h / 200 - 2 * cy));
            return core;
        }

        /// <summary>The passage and the rock round it, but nothing further into the cave.</summary>
        private HashSet<int> SandSpan(HashSet<int> core)
        {
            int cx = At % 100;
            return new HashSet<int>(CaveBrush.Around(core, RockRound).Where(s => (s % 100 - cx - Seam) * Outward >= -Throat));
        }
    }
}
