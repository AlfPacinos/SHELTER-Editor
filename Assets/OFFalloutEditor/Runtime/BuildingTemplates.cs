using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Finds standalone houses in the game's own maps and keeps the best one per wall family as a template.</summary>
    public static partial class BuildingTemplates
    {
        public const int MaxSize = 70;
        /// <summary>Why candidate houses were skipped, for the self test.</summary>
        public static readonly Dictionary<string, int> Rejects = new Dictionary<string, int>();
        internal static void Reject(string why, string where = null)
        {
            Rejects[why] = Rejects.TryGetValue(why, out int c) ? c + 1 : 1;
        }

        public static List<BuildingTemplate> Learn(GameFileSystem vfs, ProtoDatabase db, GameArt art, int maxMaps = 1000, TentFinder tents = null)
        {
            Rejects.Clear();
            var found = new List<BuildingTemplate>();
            var prefixCache = new Dictionary<int, string>();
            var loose = new List<EdgeStamp>();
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
                    if (map.HasElevation(e))
                    {
                        FindHouses(map, e, name, db, art, prefixCache, found, loose);
                        tents?.Add(map, e, name, db, art);
                    }
            }
            var result = new List<BuildingTemplate>();
            foreach (var family in found.GroupBy(t => t.Family))
            {
                // The best house of a family: a middle size and few doors, so stretching gives long plain walls.
                // The best house of a family: every wall has plenty of plain wall to stretch, then a middle size.
                List<BuildingTemplate> members = family.ToList();
                foreach (BuildingTemplate t in members)
                {
                    t.FindFiller(members);
                    t.Doors.Clear();
                    t.Windows.Clear();
                    CutStamps(t, db);
                }
                BuildingTemplate best = members.OrderByDescending(t => Math.Min(t.PlainScore, 6)).ThenByDescending(t => Math.Min(t.W, 24) * Math.Min(t.H, 24) - 12 * t.Doorish).First();
                best.Uses = members.Count;
                foreach (BuildingTemplate t in family)
                {
                    if (t == best) continue;
                    // Doors and windows of other houses fit when the wall beside them is made of the same pieces.
                    AddUnique(best.Doors, t.Doors.Where(s => FitsWall(best, s)));
                    AddUnique(best.Windows, t.Windows.Where(s => !s.IsFeature && FitsWall(best, s)));
                }
                // Doors and windows from every other building with this style, cut to fit this house.
                foreach (EdgeStamp s in loose.Where(s => s.Family == best.Family).OrderBy(s => s.MinRadius))
                {
                    EdgeStamp fit = FitToWall(best, s);
                    if (fit != null) AddUnique(s.IsDoor ? best.Doors : best.Windows, new[] { fit });
                }
                // A window copy must not bring a door with it (some originals have a door right beside a window).
                best.Windows.RemoveAll(s => HasDoorway(s, db));
                // Walls with no real door get just the door and frame of another building, set into the wall;
                // when no building of the style has one on that side, the door of the opposite side, turned round.
                for (int edge = 0; edge < 4; edge++)
                {
                    if (!best.Doors.Any(d => d.Edge == edge && HasDoorPiece(d))) AddUnique(best.Doors, loose.Where(s => s.Family == best.Family && s.Edge == edge && HasDoorPiece(s)).OrderBy(s => s.MinRadius).Take(2).Select(CoreOf), true);
                    if (!best.Doors.Any(d => d.Edge == edge && HasDoorPiece(d))) AddUnique(best.Doors, loose.Where(s => s.Family == best.Family && s.Edge == (edge ^ 1) && HasDoorPiece(s)).OrderBy(s => s.MinRadius).Take(2).Select(s => Mirror(CoreOf(s))), true);
                    // Last resort: a door and frame from a building of another style, so every wall can have a door.
                    if (!best.Doors.Any(d => d.Edge == edge && HasDoorPiece(d))) AddUnique(best.Doors, loose.Where(s => s.Edge == edge && HasDoorPiece(s)).OrderBy(s => s.MinRadius).Take(1).Select(CoreOf), true);
                    if (!best.Windows.Any(d => d.Edge == edge)) AddUnique(best.Windows, loose.Where(s => s.Family == best.Family && s.Edge == edge && !s.IsDoor && !HasDoorway(s, db)).OrderBy(s => s.MinRadius).Take(2).Select(CoreOf));
                }
                best.Label = best.Family + " (" + best.SourceMap.Replace(".MAP", "").ToLowerInvariant() + ")";
                result.Add(best);
            }
            return result.OrderByDescending(t => t.Uses).ToList();
        }

        private static bool FitsWall(BuildingTemplate t, EdgeStamp s)
        {
            HashSet<string> wall = t.SigSet(s.Edge);
            return wall.Contains(BuildingTemplate.ParityKey(s.Edge, s.Parity - s.Radius) + ":" + StampColumn(s, -s.Radius, t.VisiblePids)) && wall.Contains(BuildingTemplate.ParityKey(s.Edge, s.Parity + s.Radius) + ":" + StampColumn(s, s.Radius, t.VisiblePids));
        }

        /// <summary>Signature of one column of a stamp, in the same form as a template column.</summary>
        internal static string StampColumn(EdgeStamp s, int k, HashSet<int> visible)
        {
            var parts = new List<string>();
            for (int d = 0; d < BuildingTemplate.Band; d++)
            {
                var seen = s.Cells.TryGetValue((k, d), out List<TemplatePiece> pieces) ? pieces.Where(p => visible.Contains(p.Pid)).Select(p => p.Pid).OrderBy(x => x).ToList() : new List<int>();
                parts.Add(seen.Count == 0 ? "-" : string.Join(",", seen));
            }
            return string.Join("|", parts);
        }

        private static void AddUnique(List<EdgeStamp> into, IEnumerable<EdgeStamp> from, bool always = false)
        {
            foreach (EdgeStamp s in from)
            {
                string sig = Signature(s);
                if ((always || into.Count(x => x.Edge == s.Edge) < 6) && !into.Any(x => Signature(x) == sig)) into.Add(s);
            }
        }

        private static string Signature(EdgeStamp s)
        {
            return s.Edge + ":" + string.Join(";", s.Cells.OrderBy(k => k.Key.Item1).ThenBy(k => k.Key.Item2).Select(k => k.Key + "=" + string.Join(",", k.Value.Select(p => p.Pid))));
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
            while (queue.Count > 0)
            {
                int t = queue.Dequeue();
                int hx = BuildingGeometry.Hx(t), hy = BuildingGeometry.Hy(t);
                foreach (var (x, y) in new[] { (hx + 1, hy), (hx - 1, hy), (hx, hy + 1), (hx, hy - 1) })
                {
                    if (!BuildingGeometry.Inside(x, y)) continue;
                    int n = BuildingGeometry.Tile(x, y);
                    if (blocked[n] || outside[n]) continue;
                    outside[n] = true;
                    queue.Enqueue(n);
                }
            }
            var inside = new bool[MapConstants.HexCount];
            for (int t = 0; t < MapConstants.HexCount; t++) inside[t] = !outside[t] && !blocked[t];
            return inside;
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
                var queue = new Queue<int>();
                queue.Enqueue(start);
                seen[start] = true;
                while (queue.Count > 0)
                {
                    int t = queue.Dequeue();
                    comp.Add(t);
                    int hx = BuildingGeometry.Hx(t), hy = BuildingGeometry.Hy(t);
                    foreach (var (x, y) in new[] { (hx + 1, hy), (hx - 1, hy), (hx, hy + 1), (hx, hy - 1) })
                    {
                        if (!BuildingGeometry.Inside(x, y)) continue;
                        int n = BuildingGeometry.Tile(x, y);
                        if (!inside[n] || seen[n]) continue;
                        seen[n] = true;
                        queue.Enqueue(n);
                    }
                }
                if (comp.Count >= minSize && comp.Count <= maxSize) result.Add(comp);
            }
            return result;
        }
    }
}
