using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Doors and windows cut from every building in the game's maps, not only the clean houses used as templates,
    /// so each style has openings for its front, back, left and right walls.
    /// </summary>
    public static partial class BuildingTemplates
    {
        private const int LooseExtra = 5;

        private static bool IsOpeningObject(ProtoDatabase db, MapObject o)
        {
            if (BuildingTemplate.IsDoor(db, o.Pid) || BuildingTemplate.IsWindowDecor(db, o.Pid)) return true;
            // Doorframes and doorways belong to the opening, so a copied door keeps its frame.
            if (o.ObjectType != ObjectType.Wall || !db.TryGet(o.Pid, out ProtoInfo p)) return false;
            string name = (p.Name ?? "").ToLowerInvariant();
            return BuildingGeometry.SuffixOf(p.Name) == "/Window" || name.Contains("door") || name.Contains("frame");
        }

        private static bool HasRoof(FalloutMap map, int e, int x, int y)
        {
            return BuildingGeometry.Inside(x, y) && ((map.Tiles[e][BuildingGeometry.SquareOf(x, y)] >> 16) & 0x0FFF) > 1;
        }

        /// <summary>Cuts each door and window of an elevation with the wall around it, oriented by where its roof is.</summary>
        private static void CutLooseOpenings(FalloutMap map, int e, string mapName, ProtoDatabase db, GameArt art,
            Dictionary<int, string> prefixCache, Dictionary<int, List<MapObject>> objectsAt, List<EdgeStamp> loose)
        {
            var done = new HashSet<int>();
            Func<int, int, bool> wallAt = (x, y) => BuildingGeometry.Inside(x, y) && objectsAt.TryGetValue(BuildingGeometry.Tile(x, y), out var l) && l.Any(o => o.ObjectType == ObjectType.Wall);
            foreach (var kv in objectsAt)
            {
                if (done.Contains(kv.Key) || !kv.Value.Any(o => IsOpeningObject(db, o))) continue;
                int hx = BuildingGeometry.Hx(kv.Key), hy = BuildingGeometry.Hy(kv.Key);
                int rowWalls = 0, colWalls = 0;
                for (int k = -4; k <= 4; k++)
                    for (int s = -1; s <= 1; s++)
                    {
                        if (k == 0) continue;
                        if (wallAt(hx + k, hy + s)) rowWalls++;
                        if (wallAt(hx + s, hy + k)) colWalls++;
                    }
                bool row = rowWalls >= colWalls;
                // The roofed side is the inside.
                int before = 0, after = 0;
                for (int k = -2; k <= 2; k++)
                {
                    if (row) { if (HasRoof(map, e, hx + k, hy - 3)) before++; if (HasRoof(map, e, hx + k, hy + 3)) after++; }
                    else { if (HasRoof(map, e, hx - 3, hy + k)) before++; if (HasRoof(map, e, hx + 3, hy + k)) after++; }
                }
                if (before == after) continue;
                int edge = row ? (before > after ? 1 : 0) : (after > before ? 2 : 3);
                // The band is this line and the neighbour line with more walls.
                int n1 = 0, n2 = 0;
                for (int k = -5; k <= 5; k++)
                {
                    if (row) { if (wallAt(hx + k, hy - 1)) n1++; if (wallAt(hx + k, hy + 1)) n2++; }
                    else { if (wallAt(hx - 1, hy + k)) n1++; if (wallAt(hx + 1, hy + k)) n2++; }
                }
                int line = row ? hy : hx, other = n1 >= n2 ? line - 1 : line + 1;
                int outer = edge == 0 || edge == 2 ? Math.Min(line, other) : Math.Max(line, other);
                int along = row ? hx : hy;

                Func<int, bool> openingColumn = a =>
                {
                    for (int d = 0; d < BuildingTemplate.Band; d++)
                    {
                        var (x, y) = AbsoluteEdgeCell(edge, outer, a, d);
                        if (BuildingGeometry.Inside(x, y) && objectsAt.TryGetValue(BuildingGeometry.Tile(x, y), out var l) && l.Any(o => IsOpeningObject(db, o))) return true;
                    }
                    return false;
                };
                int first = along, last = along;
                while (first - along > -6 && openingColumn(first - 1)) first--;
                while (last - along < 6 && openingColumn(last + 1)) last++;
                int centre = (first + last) / 2;
                int minRadius = Math.Max(centre - first, last - centre) + 1;
                var stamp = new EdgeStamp
                {
                    Edge = edge, Parity = centre & 1, Radius = minRadius + LooseExtra, MinRadius = minRadius, Source = mapName
                };
                var votes = new Dictionary<string, int>();
                bool hasDoor = false;
                for (int k = -stamp.Radius; k <= stamp.Radius; k++)
                    for (int d = 0; d < BuildingTemplate.Band; d++)
                    {
                        var (x, y) = AbsoluteEdgeCell(edge, outer, centre + k, d);
                        if (!BuildingGeometry.Inside(x, y) || !objectsAt.TryGetValue(BuildingGeometry.Tile(x, y), out var objs)) continue;
                        if (Math.Abs(k) < minRadius) done.Add(BuildingGeometry.Tile(x, y));
                        stamp.Cells[(k, d)] = objs.Select(o => new TemplatePiece { Pid = o.Pid, Rotation = o.Rotation, Flags = o.Flags, IsDoor = BuildingTemplate.IsDoor(db, o.Pid) }).ToList();
                        foreach (MapObject o in objs)
                        {
                            if (Math.Abs(k) < minRadius && (BuildingTemplate.IsDoor(db, o.Pid) || (o.ObjectType == ObjectType.Wall && db.TryGet(o.Pid, out ProtoInfo wp) && (wp.Name ?? "").ToLowerInvariant().Contains("door")))) hasDoor = true;
                            string p = Prefix(o.Pid, db, art, prefixCache);
                            if (p != null) votes[p] = votes.TryGetValue(p, out int c) ? c + 1 : 1;
                        }
                    }
                if (votes.Count == 0) continue;
                stamp.Family = votes.OrderByDescending(v => v.Value).First().Key;
                stamp.IsDoor = hasDoor;
                loose.Add(stamp);
            }
        }

        /// <summary>
        /// The stamp cut down to the smallest width whose two end columns are plain wall of this house's style,
        /// so it joins the wall it is placed in. Null when no width fits.
        /// </summary>
        private static EdgeStamp FitToWall(BuildingTemplate t, EdgeStamp s)
        {
            HashSet<string> wall = t.SigSet(s.Edge);
            for (int r = Math.Max(1, s.MinRadius); r <= s.Radius; r++)
            {
                string left = BuildingTemplate.ParityKey(s.Edge, s.Parity - r) + ":" + StampColumn(s, -r, t.VisiblePids);
                string right = BuildingTemplate.ParityKey(s.Edge, s.Parity + r) + ":" + StampColumn(s, r, t.VisiblePids);
                if (!wall.Contains(left) || !wall.Contains(right)) continue;
                var fit = new EdgeStamp { Edge = s.Edge, Parity = s.Parity, Radius = r, MinRadius = r, Source = s.Source, Family = s.Family, IsDoor = s.IsDoor, IsFeature = s.IsFeature };
                foreach (var c in s.Cells) if (Math.Abs(c.Key.Item1) <= r) fit.Cells[c.Key] = c.Value;
                return fit;
            }
            return null;
        }

        /// <summary>Only the opening itself (door or window with its frame), set into the wall that is already there.</summary>
        private static EdgeStamp CoreOf(EdgeStamp s)
        {
            // Wide enough for the opening columns and for the door itself, which may sit one column off centre.
            int r = Math.Max(0, s.MinRadius - 1);
            foreach (var c in s.Cells) if (c.Value.Any(p => p.IsDoor)) r = Math.Max(r, Math.Abs(c.Key.Item1));
            var core = new EdgeStamp { Edge = s.Edge, Parity = s.Parity, Radius = r, MinRadius = r, Source = s.Source, Family = s.Family, IsDoor = s.IsDoor, Core = true };
            foreach (var c in s.Cells) if (Math.Abs(c.Key.Item1) <= r) core.Cells[c.Key] = c.Value;
            return core;
        }

        internal static bool HasDoorPiece(EdgeStamp s) { return s.Cells.Values.Any(l => l.Any(p => p.IsDoor)); }

        /// <summary>True when the stamp holds a door, or a wall piece of a doorway or door frame.</summary>
        public static bool HasDoorway(EdgeStamp s, ProtoDatabase db)
        {
            return s.Cells.Values.Any(l => l.Any(p => p.IsDoor || (db.TryGet(p.Pid, out ProtoInfo i) && (i.Name ?? "").ToLowerInvariant().Contains("door"))));
        }

        /// <summary>The hexes an opening of this radius covers, centred on a hex along the edge.</summary>
        private static List<int> SpanTiles(int edge, int outer, int along, int radius)
        {
            var tiles = new List<int>();
            for (int k = -radius; k <= radius; k++)
                for (int d = 0; d < BuildingTemplate.Band; d++)
                {
                    var (x, y) = AbsoluteEdgeCell(edge, outer, along + k, d);
                    if (BuildingGeometry.Inside(x, y)) tiles.Add(BuildingGeometry.Tile(x, y));
                }
            return tiles;
        }

        /// <summary>True when the hex holds a door, or a doorway or door frame wall piece.</summary>
        private static bool HasDoorAt(FalloutMap map, int elevation, ProtoDatabase db, int tile)
        {
            return map.Objects[elevation].Any(o => o != null && o.Tile == tile && (BuildingTemplate.IsDoor(db, o.Pid) || (db.TryGet(o.Pid, out ProtoInfo i) && (i.Name ?? "").ToLowerInvariant().Contains("door"))));
        }

        /// <summary>The opening moved to the opposite wall: back to front or left to right, depth turned round.</summary>
        private static EdgeStamp Mirror(EdgeStamp s)
        {
            var m = new EdgeStamp { Edge = s.Edge ^ 1, Parity = s.Parity, Radius = s.Radius, MinRadius = s.MinRadius, Source = s.Source, Family = s.Family, IsDoor = s.IsDoor, Core = true };
            foreach (var c in s.Cells) m.Cells[(c.Key.Item1, BuildingTemplate.Band - 1 - c.Key.Item2)] = c.Value;
            return m;
        }
    }
}
