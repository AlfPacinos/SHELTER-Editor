using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    public static partial class BuildingTemplates
    {
        /// <summary>Adds every clean standalone house of an elevation: a closed box of walls with nothing inside its bands.</summary>
        private static void FindHouses(FalloutMap map, int e, string mapName, ProtoDatabase db, GameArt art, Dictionary<int, string> prefixCache, List<BuildingTemplate> found, List<EdgeStamp> loose)
        {
            var objectsAt = new Dictionary<int, List<MapObject>>();
            foreach (MapObject o in map.Objects[e])
            {
                if (o == null || o.Tile < 0) continue;
                if (o.ObjectType != ObjectType.Wall && !BuildingTemplate.IsDoor(db, o.Pid) && !BuildingTemplate.IsBlocker(db, o.Pid) && !BuildingTemplate.IsWallDecor(db, o.Pid)) continue;
                if (!objectsAt.TryGetValue(o.Tile, out List<MapObject> list)) objectsAt[o.Tile] = list = new List<MapObject>();
                list.Add(o);
            }
            CutLooseOpenings(map, e, mapName, db, art, prefixCache, objectsAt, loose);
            if (objectsAt.Count < 20) return;
            bool[] inside = InsideMask(map, e, objectsAt.Where(kv => kv.Value.Any(o => !BuildingTemplate.IsWallDecor(db, o.Pid))).Select(kv => kv.Key).ToList());
            // Big enclosed areas are fenced outdoors, not rooms.
            List<List<int>> all = Components(inside, 1, int.MaxValue);
            var areaSize = new int[MapConstants.HexCount];
            // Areas mostly under a roof are rooms; others are outdoor pockets between buildings.
            foreach (List<int> c in all)
            {
                int roofed = c.Count(hex => ((map.Tiles[e][BuildingGeometry.SquareOf(BuildingGeometry.Hx(hex), BuildingGeometry.Hy(hex))] >> 16) & 0x0FFF) > 1);
                bool room = c.Count <= 4000 && roofed * 2 > c.Count;
                foreach (int hex in c) areaSize[hex] = room ? c.Count : 0;
            }
            foreach (List<int> comp in all.Where(c => c.Count >= 16 && c.Count <= 4000 && areaSize[c[0]] > 0))
            {
                // The house: the walls and doors next to the inside area.
                var cells = new HashSet<int>();
                foreach (int hex in comp)
                {
                    int hx = BuildingGeometry.Hx(hex), hy = BuildingGeometry.Hy(hex);
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            if (!BuildingGeometry.Inside(hx + dx, hy + dy)) continue;
                            int n = BuildingGeometry.Tile(hx + dx, hy + dy);
                            if (objectsAt.ContainsKey(n)) cells.Add(n);
                        }
                }
                if (cells.Count < 12) { Reject("few walls"); continue; }
                int x0 = cells.Min(BuildingGeometry.Hx), x1 = cells.Max(BuildingGeometry.Hx), y0 = cells.Min(BuildingGeometry.Hy), y1 = cells.Max(BuildingGeometry.Hy);
                int w = x1 - x0 + 1, h = y1 - y0 + 1;
                if (w < BuildingTemplate.MinSize + 1 || h < BuildingTemplate.MinSize + 1 || w > MaxSize || h > MaxSize) { Reject("size", mapName + " " + w + "x" + h); continue; }
                string why = CleanBoxProblem(comp, objectsAt, db, areaSize, x0, y0, w, h);
                if (why != null) { Reject(why, mapName + " e" + e + " hx " + x0 + "-" + (x0 + w - 1) + " hy " + y0 + "-" + (y0 + h - 1) + " inside " + comp.Count); continue; }
                BuildingTemplate t = MakeTemplate(map, e, mapName, db, art, prefixCache, objectsAt, comp, x0, y0, w, h);
                if (t != null) found.Add(t); else Reject("no plain wall to repeat", mapName + " e" + e + " hx " + x0 + "-" + (x0 + w - 1) + " hy " + y0 + "-" + (y0 + h - 1));
            }
        }

        /// <summary>A standalone box: no walls in the middle, no other inside area around it, inside fills the box.</summary>
        private static string CleanBoxProblem(List<int> comp, Dictionary<int, List<MapObject>> objectsAt, ProtoDatabase db, int[] areaSize, int x0, int y0, int w, int h)
        {
            int innerWalls = 0;
            for (int y = y0 - 1; y <= y0 + h; y++)
                for (int x = x0 - 1; x <= x0 + w; x++)
                {
                    if (!BuildingGeometry.Inside(x, y)) return "map edge";
                    int t = BuildingGeometry.Tile(x, y);
                    int rx = x - x0, ry = y - y0;
                    bool ring = rx < 0 || ry < 0 || rx >= w || ry >= h;
                    if (ring && areaSize[t] > 0 && areaSize[t] <= 4000) return "joined to another room";
                    if (!ring && !BuildingTemplate.InBand(rx, ry, w, h) && objectsAt.TryGetValue(t, out List<MapObject> inner) && inner.Any(o => o.ObjectType == ObjectType.Wall)) innerWalls++;
                }
            int core = (w - 2 * BuildingTemplate.Band) * (h - 2 * BuildingTemplate.Band);
            if (innerWalls > 6) return "inner walls";
            return comp.Count >= core * 0.7 ? null : "not a box";
        }

        private static BuildingTemplate MakeTemplate(FalloutMap map, int e, string mapName, ProtoDatabase db, GameArt art, Dictionary<int, string> prefixCache,
            Dictionary<int, List<MapObject>> objectsAt, List<int> comp, int x0, int y0, int w, int h)
        {
            var t = new BuildingTemplate { SourceMap = mapName, X0 = x0, Y0 = y0, W = w, H = h, Elevation = e };
            var votes = new Dictionary<string, int>();
            var pidVotes = new Dictionary<int, int>();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (!BuildingTemplate.InBand(x, y, w, h) || !objectsAt.TryGetValue(BuildingGeometry.Tile(x0 + x, y0 + y), out List<MapObject> objs)) continue;
                    t.Cells[(x, y)] = objs.Select(o => new TemplatePiece { Pid = o.Pid, Rotation = o.Rotation, Flags = o.Flags, IsDoor = BuildingTemplate.IsDoor(db, o.Pid) }).ToList();
                    foreach (MapObject o in objs)
                    {
                        string p = Prefix(o.Pid, db, art, prefixCache);
                        if (p == null) continue;
                        t.VisiblePids.Add(o.Pid);
                        votes[p] = votes.TryGetValue(p, out int c) ? c + 1 : 1;
                        if (y >= h - BuildingTemplate.Band) pidVotes[o.Pid] = pidVotes.TryGetValue(o.Pid, out int pc) ? pc + 1 : 1;
                    }
                }
            if (votes.Count == 0) return null;
            t.Family = votes.OrderByDescending(k => k.Value).First().Key;
            if (pidVotes.Count > 0 && db.TryGet(pidVotes.OrderByDescending(k => k.Value).First().Key, out ProtoInfo sample)) t.SampleFid = sample.Fid;
            if (!FillSignatures(t, db)) return null;
            var insideSet = new HashSet<int>(comp);
            for (int y = -2; y < h + 2; y++)
                for (int x = -2; x < w + 2; x++)
                {
                    int hx = x0 + x, hy = y0 + y;
                    if ((hx & 1) != 0 || (hy & 1) != 0 || !BuildingGeometry.Inside(hx, hy)) continue;
                    int sq = BuildingGeometry.SquareOf(hx, hy);
                    uint value = map.Tiles[e][sq];
                    bool isInside = BuildingGeometry.HexesOf(sq).Any(insideSet.Contains);
                    if (isInside) t.InsideSquares.Add(sq);
                    if (isInside || ((value >> 16) & 0x0FFF) > 1) t.Squares[sq] = value;
                }
            CutStamps(t, db);
            return t;
        }

        /// <summary>Pieces of a cell column across the band; null when it holds a door, doorway or window.</summary>
        internal static string ColumnSignature(BuildingTemplate t, int edge, int along, ProtoDatabase db)
        {
            var parts = new List<string>();
            bool visible = false;
            for (int d = 0; d < BuildingTemplate.Band; d++)
            {
                if (!t.Cells.TryGetValue(EdgeCell(t.W, t.H, edge, along, d), out List<TemplatePiece> pieces)) { parts.Add("-"); continue; }
                foreach (TemplatePiece p in pieces)
                    if (p.IsDoor || BuildingTemplate.IsWindowDecor(db, p.Pid) || (db.TryGet(p.Pid, out ProtoInfo info) && BuildingGeometry.SuffixOf(info.Name) != "")) return null;
                var seen = pieces.Where(p => t.VisiblePids.Contains(p.Pid)).Select(p => p.Pid).OrderBy(x => x).ToList();
                parts.Add(seen.Count == 0 ? "-" : string.Join(",", seen));
                if (seen.Count > 0) visible = true;
            }
            // "~" marks a hole: no wall you can see in the column.
            return (visible ? "" : "~") + string.Join("|", parts);
        }

        /// <summary>Template cell at a position along an edge (0 top, 1 bottom, 2 left, 3 right) and a depth from the outer side.</summary>
        public static (int, int) EdgeCell(int w, int h, int edge, int along, int depth)
        {
            switch (edge)
            {
                case 0: return (along, depth);
                case 1: return (along, h - 1 - depth);
                case 2: return (depth, along);
                default: return (w - 1 - depth, along);
            }
        }

        /// <summary>Reads the band columns of each edge. False when an edge has too few plain columns to stretch.</summary>
        private static bool FillSignatures(BuildingTemplate t, ProtoDatabase db)
        {
            for (int edge = 0; edge < 4; edge++)
            {
                int length = edge < 2 ? t.W : t.H;
                t.Sig[edge] = new string[length];
                for (int a = 0; a < length; a++) t.Sig[edge][a] = ColumnSignature(t, edge, a, db);
                int plain = Enumerable.Range(BuildingTemplate.Corner, Math.Max(0, length - 2 * BuildingTemplate.Corner)).Count(a => BuildingTemplate.Plain(t.Sig[edge][a]));
                if (plain < 2) return false;
                int holes = t.Sig[edge].Count(s => s != null && !BuildingTemplate.Plain(s));
                if (holes > length / 3) { Reject("open walls", t.SourceMap + " edge " + edge + " holes " + holes + "/" + length); return false; }
                t.Doorish += t.Sig[edge].Count(s => s == null);
            }
            t.FindFiller();
            t.MidX = BuildingTemplate.Corner + 2 * ((t.W / 2 - BuildingTemplate.Corner) / 2);
            t.MidY = BuildingTemplate.Corner + 2 * ((t.H / 2 - BuildingTemplate.Corner) / 2);
            return true;
        }

        /// <summary>
        /// Windows built from wall pieces (like adobe arches): short runs of non-filler columns between filler columns.
        /// They become window stamps, so Add window places them whole.
        /// </summary>
        internal static void AddFeatureStamps(BuildingTemplate t, int edge)
        {
            string[] sig = t.Sig[edge];
            int lo = t.Lo[edge], hi = t.Hi[edge];
            for (int a = lo; a < hi; a++)
            {
                if (!BuildingTemplate.Plain(sig[a]) || t.Filler[edge].Contains(sig[a])) continue;
                int first = a, last = a;
                while (last + 1 < hi && BuildingTemplate.Plain(sig[last + 1]) && !t.Filler[edge].Contains(sig[last + 1])) last++;
                a = last;
                if (first - 1 < lo || last + 1 >= hi || !t.Filler[edge].Contains(sig[first - 1]) || !t.Filler[edge].Contains(sig[last + 1])) continue;
                if (last - first + 1 < 2 || last - first + 1 > 6) continue;
                int centre = (first + last) / 2;
                int radius = Math.Max(centre - first, last - centre) + 1;
                var stamp = new EdgeStamp { Edge = edge, Radius = radius, Source = t.SourceMap, IsFeature = true, Parity = ((edge < 2 ? t.X0 : t.Y0) + centre) & 1 };
                for (int k = -radius; k <= radius; k++)
                    for (int d = 0; d < BuildingTemplate.Band; d++)
                        if (t.Cells.TryGetValue(EdgeCell(t.W, t.H, edge, centre + k, d), out List<TemplatePiece> pieces)) stamp.Cells[(k, d)] = pieces;
                t.Windows.Add(stamp);
            }
        }

        /// <summary>Cuts each door and window of the house with the cells around it, frames and blocking hexes included.</summary>
        internal static void CutStamps(BuildingTemplate t, ProtoDatabase db)
        {
            for (int edge = 0; edge < 4; edge++)
            {
                int length = edge < 2 ? t.W : t.H;
                for (int along = 1; along < length - 1; along++)
                {
                    bool door = false, window = false;
                    for (int d = 0; d < BuildingTemplate.Band; d++)
                    {
                        if (!t.Cells.TryGetValue(EdgeCell(t.W, t.H, edge, along, d), out List<TemplatePiece> pieces)) continue;
                        foreach (TemplatePiece p in pieces)
                        {
                            if (p.IsDoor) door = true;
                            else if (BuildingTemplate.IsWindowDecor(db, p.Pid) || (db.TryGet(p.Pid, out ProtoInfo info) && BuildingGeometry.SuffixOf(info.Name) == "/Window")) window = true;
                        }
                    }
                    if (!door && !window) continue;
                    // Take the whole opening: every cell from the first to the last non-plain column, plus one plain column each side.
                    int first = along, last = along;
                    while (last + 1 < length - 1 && !BuildingTemplate.Plain(t.Sig[edge][last + 1]) && (t.Sig[edge][last + 1] == null || (last + 2 < length && t.Sig[edge][last + 2] == null))) last++;
                    int centre = (first + last) / 2;
                    int radius = Math.Max(centre - first, last - centre) + 1;
                    along = last;
                    // Widen until both ends are plain filler wall, so nothing is cut in half.
                    Func<int, bool> plain = a => a >= 0 && a < length && t.Filler[edge] != null && t.Filler[edge].Contains(t.Sig[edge][a] ?? "");
                    while (radius < 8 && centre - radius - 1 >= 0 && centre + radius + 1 < length && (!plain(centre - radius) || !plain(centre + radius))) radius++;
                    if (!plain(centre - radius) || !plain(centre + radius)) continue;
                    var stamp = new EdgeStamp { Edge = edge, Radius = radius, Source = t.SourceMap, Parity = ((edge < 2 ? t.X0 : t.Y0) + centre) & 1 };
                    for (int k = -radius; k <= radius; k++)
                        for (int d = 0; d < BuildingTemplate.Band; d++)
                            if (t.Cells.TryGetValue(EdgeCell(t.W, t.H, edge, centre + k, d), out List<TemplatePiece> pieces)) stamp.Cells[(k, d)] = pieces;
                    (door ? t.Doors : t.Windows).Add(stamp);
                }
                AddFeatureStamps(t, edge);
            }
        }
    }
}
