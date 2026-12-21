using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Cave mouths: the squares around a group of exit grids in an original cave (Vault 13 entrance, Broken Hills mine,
    /// Umbra cave), with their floor, cliffs and exit grids. The cave planner copies one onto each Exit it is given,
    /// picking a mouth that opens the same way (the side the walkable cave is on).
    /// </summary>
    public sealed class CaveMouth
    {
        /// <summary>Side the cave floor is on, seen from the exit: 0 = +x, 1 = -x, 2 = +y, 3 = -y (square coordinates).</summary>
        public int Dir;
        public string Source = "";
        /// <summary>Name for the entrance list: the place the mouth comes from.</summary>
        public string Label
        {
            get
            {
                string place = Source.StartsWith("V13ENT") ? "Vault 13 entrance" : Source.StartsWith("BROKEN2") ? "Broken Hills mine" : Source.StartsWith("TRIBE02") ? "Umbra cave" : Source;
                return place + (Number > 1 ? " " + Number : "");
            }
        }
        public int Number = 1;
        internal int At;
        /// <summary>Squares relative to the exit group centre: floor tile, open or not, and the objects standing there.</summary>
        public readonly List<(int dx, int dy, int floor, bool open, List<MapObject> objects)> Squares = new List<(int, int, int, bool, List<MapObject>)>();

        /// <summary>Where the mouths come from: map, elevation (-1 = the map's start elevation).</summary>
        private static readonly (string map, int elevation)[] Sources = { ("V13ENT", -1), ("BROKEN2", 2), ("TRIBE02", 1) };
        private const int Reach = 4;

        public static int DirOf(double vx, double vy) { return Math.Abs(vx) >= Math.Abs(vy) ? (vx >= 0 ? 0 : 1) : (vy >= 0 ? 2 : 3); }

        public static List<CaveMouth> Learn(IEnumerable<(string, FalloutMap)> maps, ProtoDatabase db, GameArt art, HashSet<int> rockTiles)
        {
            var mouths = new List<CaveMouth>();
            foreach (var (name, map) in maps)
                foreach (var (srcName, srcElev) in Sources.Where(s => s.map == name))
                {
                    int e = srcElev < 0 ? map.EnteringElevation : srcElev;
                    if (!map.HasElevation(e)) continue;
                    uint[] tiles = map.Tiles[e];
                    Func<int, bool> open = s => (tiles[s] & 0x0FFF) > 1 && !rockTiles.Contains((int)(tiles[s] & 0x0FFF));
                    // Only ways out: to the world map, or up to another elevation of the same map (not a vault door to another map).
                    int self = map.MapIndex;
                    var exitSquares = new HashSet<int>(map.Objects[e].Where(o => o.Tile >= 0 && PidUtil.IsExitGrid(o.Pid) && o.Data.Length >= 5 && (o.Data[1] == -2 || o.Data[1] == self)).Select(o => CaveBrush.SquareOf(o.Tile)));
                    foreach (List<int> group in Groups(exitSquares).Where(g => g.Count >= 2))
                    {
                        double gx = group.Average(s => s % 100), gy = group.Average(s => s / 100);
                        var near = new List<int>();
                        for (int y = (int)gy - 6; y <= (int)gy + 6; y++)
                            for (int x = (int)gx - 6; x <= (int)gx + 6; x++)
                                if (x >= 0 && y >= 0 && x < 100 && y < 100 && !exitSquares.Contains(y * 100 + x) && open(y * 100 + x)) near.Add(y * 100 + x);
                        if (near.Count < 4) continue;
                        var mouth = new CaveMouth { Source = srcName + (srcElev >= 0 ? " e" + e : ""), Dir = DirOf(near.Average(s => s % 100) - gx, near.Average(s => s / 100) - gy) };
                        int cx = (int)Math.Round(gx), cy = (int)Math.Round(gy);
                        // Exit strips side by side are one mouth.
                        if (mouths.Any(m => m.Source == mouth.Source && Math.Abs(m.At % 100 - cx) < 12 && Math.Abs(m.At / 100 - cy) < 12)) continue;
                        mouth.At = cy * 100 + cx;
                        var objectsOn = map.Objects[e].Where(o => o.Tile >= 0 && (PidUtil.IsExitGrid(o.Pid) || (CaveBrush.Copyable(db, art, o) && !System.IO.Path.GetFileName(art.ResolveObjectArt(o.Fid) ?? "").StartsWith("black", StringComparison.OrdinalIgnoreCase)))).GroupBy(o => CaveBrush.SquareOf(o.Tile)).ToDictionary(g => g.Key, g => g.ToList());
                        var span = new HashSet<int>();
                        foreach (int s in group)
                            for (int dy = -Reach; dy <= Reach; dy++)
                                for (int dx = -Reach; dx <= Reach; dx++)
                                {
                                    int x = s % 100 + dx, y = s / 100 + dy;
                                    if (x >= 0 && y >= 0 && x < 100 && y < 100) span.Add(y * 100 + x);
                                }
                        foreach (int s in span)
                        {
                            var objs = objectsOn.TryGetValue(s, out var list) ? list.Select(o => o.Clone()).ToList() : new List<MapObject>();
                            foreach (MapObject o in objs.Where(o => PidUtil.IsExitGrid(o.Pid) && o.Data.Length >= 5)) { o.Data[1] = -2; o.Data[2] = 0; o.Data[3] = 0; o.Data[4] = 0; }
                            // Objects keep their place on the square: their tile is made relative to the square's first hex.
                            foreach (MapObject o in objs) o.Tile = (o.Tile / 200 - 2 * (s / 100)) * 200 + o.Tile % 200 - 2 * (s % 100);
                            mouth.Squares.Add((s % 100 - cx, s / 100 - cy, (int)(tiles[s] & 0x0FFF), open(s) || exitSquares.Contains(s), objs));
                        }
                        mouth.Number = mouths.Count(m => m.Source == mouth.Source) + 1;
                        mouths.Add(mouth);
                    }
                }
            return mouths;
        }

        /// <summary>Groups of squares that touch (8 neighbours).</summary>
        private static IEnumerable<List<int>> Groups(HashSet<int> squares)
        {
            var seen = new HashSet<int>();
            foreach (int start in squares)
            {
                if (!seen.Add(start)) continue;
                var group = new List<int>();
                var queue = new Queue<int>();
                queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    int s = queue.Dequeue();
                    group.Add(s);
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int x = s % 100 + dx, y = s / 100 + dy, n = y * 100 + x;
                            if (x >= 0 && y >= 0 && x < 100 && y < 100 && squares.Contains(n) && seen.Add(n)) queue.Enqueue(n);
                        }
                }
                yield return group;
            }
        }
    }
}
