using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Cave mouths: the squares around a group of exit grids in an original cave, with their floor, cliffs and exit grids.
    /// The cave planner copies one onto each Exit it is given, picking a mouth that opens the same way (the side the
    /// walkable cave is on). Ladders and stairs are entrances too: a bit of floor with the ladder in the middle.
    /// </summary>
    public sealed partial class CaveMouth
    {
        /// <summary>Side the cave floor is on, seen from the exit: 0 = +x, 1 = -x, 2 = +y, 3 = -y (square coordinates).</summary>
        public int Dir;
        public string Source = "";
        /// <summary>Name for the entrance list: the place the mouth comes from.</summary>
        public string Label
        {
            get
            {
                if (Way != null) return Source;
                string map = Source.Split(' ')[0], place = Places.TryGetValue(map, out string known) ? known : map;
                return place + (Number > 1 ? " no. " + Number : "");
            }
        }
        public int Number = 1;
        /// <summary>The ladder or stairs of an entrance without exit grids; null for a strip of exit grids.</summary>
        public MapObject Way;

        private static readonly Dictionary<string, string> Places = new Dictionary<string, string>
        {
            ["V13ENT"] = "Vault 13 entrance", ["BROKEN2"] = "Broken Hills mine", ["TRIBE02"] = "Umbra cave", ["REDDTUN"] = "Redding mine",
            ["REDMTUN"] = "Redding tunnel", ["GSTCAV1"] = "Ghost Farm cave", ["ABBASEM"] = "Abbey cellar", ["KLATOXCV"] = "Toxic cave", ["KLARATCV"] = "Rat cave", ["CAVE1"] = "Cave 1", ["CAVE2"] = "Cave 2", ["CAVE3"] = "Cave 3",
            ["CAVE4"] = "Cave 4", ["CAVE5"] = "Cave 5", ["CAVE6"] = "Cave 6", ["CAVE7"] = "Cave 7"
        };
        /// <summary>The square of the exit group centre in the original map.</summary>
        public int At;
        /// <summary>Squares relative to the exit group centre: floor tile, open or not, and the objects standing there.</summary>
        public readonly List<(int dx, int dy, int floor, bool open, List<MapObject> objects)> Squares = new List<(int, int, int, bool, List<MapObject>)>();

        private const int Reach = 4, WidestGroup = 30;
        /// <summary>These come first in the list.</summary>
        private static readonly string[] First = { "BROKEN2", "TRIBE02", "V13ENT" };

        public static int DirOf(double vx, double vy) { return Math.Abs(vx) >= Math.Abs(vy) ? (vx >= 0 ? 0 : 1) : (vy >= 0 ? 2 : 3); }

        /// <summary>The mouths of the caves with these names (a map, or a map and " e" with its elevation), then one of each kind of ladder and stairs in them.</summary>
        public static List<CaveMouth> Learn(IEnumerable<(string, FalloutMap)> maps, ICollection<string> caves, ProtoDatabase db, GameArt art, HashSet<int> rockTiles)
        {
            var mouths = new List<CaveMouth>();
            var ladders = new Dictionary<int, CaveMouth>();
            HashSet<(int, int, bool)> pairs = SandPairs(maps.Select(m => m.Item2), db);
            foreach (var (srcName, map) in maps.OrderBy(m => Array.IndexOf(First, m.Item1) is int f && f >= 0 ? f : 9))
                for (int e = 0; e < 3; e++)
                {
                    int srcElev = e == map.EnteringElevation ? -1 : e;
                    if (!map.HasElevation(e) || !caves.Contains(srcElev < 0 ? srcName : srcName + " e" + e)) continue;
                    foreach (MapObject o in map.Objects[e].Where(o => o.Tile >= 0 && o.ObjectType == ObjectType.Scenery && !ladders.ContainsKey(o.Fid)))
                    {
                        CaveMouth way = Ladder(o, (int)(map.Tiles[e][CaveBrush.SquareOf(o.Tile)] & 0x0FFF), db, rockTiles);
                        if (way != null) ladders[o.Fid] = way;
                    }
                    // The doorways of the temple are cut in brick, and fit no cave wall.
                    if (srcName == "ARCAVES") continue;
                    uint[] tiles = map.Tiles[e];
                    Func<int, bool> open = s => (tiles[s] & 0x0FFF) > 1 && !rockTiles.Contains((int)(tiles[s] & 0x0FFF));
                    // Every strip that leads away, but not the vault door of Vault 13.
                    var exitSquares = new HashSet<int>(map.Objects[e].Where(o => o.Tile >= 0 && PidUtil.IsExitGrid(o.Pid) && o.Data.Length >= 5 && (o.Data[1] == -2 || srcName != "V13ENT")).Select(o => CaveBrush.SquareOf(o.Tile)));
                    foreach (List<int> group in Groups(exitSquares).Where(g => g.Count >= 2 && g.Count <= WidestGroup))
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
                        HashSet<int> core = mouth.LearnSand(map, e, group, db, pairs);
                        if (core != null) span = mouth.SandSpan(core);
                        foreach (int s in span)
                        {
                            var objs = objectsOn.TryGetValue(s, out var list) ? list.Select(o => o.Clone()).ToList() : new List<MapObject>();
                            foreach (MapObject o in objs.Where(o => PidUtil.IsExitGrid(o.Pid) && o.Data.Length >= 5)) { o.Data[1] = -2; o.Data[2] = 0; o.Data[3] = 0; o.Data[4] = 0; }
                            // Objects keep their place on the square: their tile is made relative to the square's first hex.
                            foreach (MapObject o in objs) o.Tile = (o.Tile / 200 - 2 * (s / 100)) * 200 + o.Tile % 200 - 2 * (s % 100);
                            mouth.Squares.Add((s % 100 - cx, s / 100 - cy, (int)(tiles[s] & 0x0FFF), core != null ? core.Contains(s) : open(s) || exitSquares.Contains(s), objs));
                        }
                        mouth.Number = mouths.Count(m => m.Source == mouth.Source) + 1;
                        mouths.Add(mouth);
                    }
                }
            mouths.AddRange(ladders.Values.OrderBy(l => l.Source, StringComparer.Ordinal));
            return mouths;
        }

        /// <summary>An entrance of 5 x 5 floor squares with a ladder or stairs in the middle, that lead nowhere yet. Null for other scenery.</summary>
        private static CaveMouth Ladder(MapObject o, int floor, ProtoDatabase db, HashSet<int> rockTiles)
        {
            if (!db.TryGet(o.Pid, out ProtoInfo p) || p.Subtype != 1 && p.Subtype != 3 && p.Subtype != 4 || floor <= 1 || rockTiles.Contains(floor)) return null;
            MapObject way = o.Clone();
            way.Tile = 0;
            way.Sid = -1;
            way.ScriptIndex = -1;

            var mouth = new CaveMouth { Source = p.Subtype == 1 ? "Stairs" : p.Subtype == 3 ? "Ladder up" : "Ladder down", Dir = -1, Way = way };
            for (int dy = -2; dy <= 2; dy++)
                for (int dx = -2; dx <= 2; dx++)
                    mouth.Squares.Add((dx, dy, floor, true, dx == 0 && dy == 0 ? new List<MapObject> { way } : new List<MapObject>()));
            return mouth;
        }

        /// <summary>Gives a ladder or stairs the data of the map's format, with place -1 on map 0: "not set yet" for the game.</summary>
        internal static void LeadNowhere(MapObject way, ProtoDatabase db, int version)
        {
            string[] labels = ObjectLayouts.Labels(way.Pid, db.SubtypeOf(way.Pid), version);
            int flags = way.Data != null && way.Data.Length > 0 ? way.Data[0] : 0;
            way.Data = new int[labels.Length];
            for (int i = 0; i < labels.Length; i++) way.Data[i] = i == 0 ? flags : labels[i] == "Destination built tile" ? -1 : 0;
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
