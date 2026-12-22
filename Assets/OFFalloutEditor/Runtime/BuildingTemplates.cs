using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Builds the list of building styles: sprites from BuildingKits, the rest from the game's own maps.</summary>
    public static partial class BuildingTemplates
    {
        public const int MaxSize = 70;
        private const int MaxKinds = 6;

        internal static int Mod(int a, int m) { return ((a % m) + m) % m; }

        /// <summary>The walls, doors and hidden walls of one elevation, by hex.</summary>
        internal sealed class WallMap
        {
            public readonly Dictionary<(int, int), List<MapObject>> At = new Dictionary<(int, int), List<MapObject>>();
            public WallMap(FalloutMap map, int e, ProtoDatabase db)
            {
                foreach (MapObject o in map.Objects[e])
                {
                    if (o == null || o.Tile < 0) continue;
                    if (o.ObjectType != ObjectType.Wall && !BuildingTemplate.IsDoor(db, o.Pid) && !BuildingTemplate.IsWindowDecor(db, o.Pid)) continue;
                    var key = (BuildingGeometry.Hx(o.Tile), BuildingGeometry.Hy(o.Tile));
                    if (!At.TryGetValue(key, out List<MapObject> list)) At[key] = list = new List<MapObject>();
                    list.Add(o);
                }
            }

            public bool Any(int x, int y, Func<int, bool> pid) { return At.TryGetValue((x, y), out List<MapObject> l) && l.Any(o => pid(o.Pid)); }
        }

        /// <summary>Every building style whose sprites the game has, most used first within the order of the table.</summary>
        public static List<BuildingTemplate> Learn(GameFileSystem vfs, ProtoDatabase db, GameArt art, int maxMaps = 1000, TentFinder tents = null)
        {
            Dictionary<string, ProtoInfo> byArt = BuildingKit.IndexArt(db, art);
            List<BuildingTemplate> styles = BuildingKits.All().Where(k => k.Resolve(byArt)).Select(k => new BuildingTemplate { Kit = k, Family = k.Key, Label = k.Label }).ToList();
            foreach (BuildingTemplate s in styles)
            {
                BuildingKit rooms = BuildingKits.Rooms(s.Kit.Key);
                if (rooms != null && rooms.Resolve(byArt)) s.Rooms = new BuildingTemplate { Kit = rooms, Family = s.Family, Label = s.Label };
            }
            List<BuildingTemplate> all = WithRooms(styles).ToList();
            var samples = all.ToDictionary(s => s, s => new StyleSamples(db, art));
            foreach (string name in vfs.ListMapNames().Take(maxMaps))
            {
                FalloutMap map;
                try
                {
                    byte[] data = vfs.ReadMapForEdit(name);
                    if (data == null) continue;
                    map = FalloutMapIO.ReadBytes(data, db.SubtypeOf);
                }
                catch (Exception) { continue; }
                for (int e = 0; e < MapConstants.ElevationCount; e++)
                {
                    if (!map.HasElevation(e)) continue;
                    tents?.Add(map, e, name, db, art);
                    var walls = new WallMap(map, e, db);
                    if (walls.At.Count < 12) continue;
                    foreach (BuildingTemplate s in all) samples[s].Read(s.Kit, map, e, name, walls);
                }
            }
            foreach (BuildingTemplate s in all) samples[s].Finish(s, MaxKinds);
            return styles;
        }

        /// <summary>The styles, and the ones that draw their inner walls.</summary>
        internal static IEnumerable<BuildingTemplate> WithRooms(IEnumerable<BuildingTemplate> styles)
        {
            return styles.Where(s => !s.IsTent && s.Kit != null).SelectMany(s => s.Rooms == null ? new[] { s } : new[] { s, s.Rooms });
        }

        /// <summary>Hexes no path from the map edge reaches without crossing a wall or a door.</summary>
        public static bool[] InsideMask(FalloutMap map, int e, ICollection<int> blockedTiles)
        {
            var blocked = new bool[MapConstants.HexCount];
            foreach (int t in blockedTiles) blocked[t] = true;
            var outside = new bool[MapConstants.HexCount];
            var queue = new Queue<int>();
            for (int i = 0; i < MapConstants.HexWidth; i++)
                foreach (int t in new[] { BuildingGeometry.Tile(i, 0), BuildingGeometry.Tile(i, MapConstants.HexHeight - 1), BuildingGeometry.Tile(0, i), BuildingGeometry.Tile(MapConstants.HexWidth - 1, i) })
                    if (!blocked[t] && !outside[t]) { outside[t] = true; queue.Enqueue(t); }
            Flood(queue, outside, n => !blocked[n], null);
            var inside = new bool[MapConstants.HexCount];
            for (int t = 0; t < MapConstants.HexCount; t++) inside[t] = !outside[t] && !blocked[t];
            return inside;
        }

        private static void Flood(Queue<int> queue, bool[] seen, Func<int, bool> open, List<int> into)
        {
            while (queue.Count > 0)
            {
                int t = queue.Dequeue();
                into?.Add(t);
                int hx = BuildingGeometry.Hx(t), hy = BuildingGeometry.Hy(t);
                foreach (var (x, y) in new[] { (hx + 1, hy), (hx - 1, hy), (hx, hy + 1), (hx, hy - 1) })
                {
                    if (!BuildingGeometry.Inside(x, y)) continue;
                    int n = BuildingGeometry.Tile(x, y);
                    if (seen[n] || !open(n)) continue;
                    seen[n] = true;
                    queue.Enqueue(n);
                }
            }
        }

        /// <summary>Connected inside areas (4-neighbour) of a mask.</summary>
        public static List<List<int>> Components(bool[] inside, int minSize, int maxSize)
        {
            var seen = new bool[MapConstants.HexCount];
            var result = new List<List<int>>();
            for (int start = 0; start < MapConstants.HexCount; start++)
            {
                if (!inside[start] || seen[start]) continue;
                var comp = new List<int>();
                seen[start] = true;
                Flood(new Queue<int>(new[] { start }), seen, n => inside[n], comp);
                if (comp.Count >= minSize && comp.Count <= maxSize) result.Add(comp);
            }
            return result;
        }

        internal static string Prefix(int pid, ProtoDatabase db, GameArt art, Dictionary<int, string> cache)
        {
            if (cache.TryGetValue(pid, out string s)) return s;
            s = null;
            if (db.TryGet(pid, out ProtoInfo p) && PidUtil.TypeOf(pid) == (int)ObjectType.Wall && !(p.Name ?? "").Contains("s.t."))
            {
                s = BuildingGeometry.StylePrefix(art.ResolveObjectArt(p.Fid));
                if (s == "block") s = null;
            }
            cache[pid] = s;
            return s;
        }
    }
}
