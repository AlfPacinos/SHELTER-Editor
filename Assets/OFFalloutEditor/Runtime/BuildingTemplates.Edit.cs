using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    public static partial class BuildingTemplates
    {
        /// <summary>Absolute hex of a cell along an edge whose outer line is at "outer".</summary>
        private static (int, int) AbsoluteEdgeCell(int edge, int outer, int along, int depth)
        {
            switch (edge)
            {
                case 0: return (along, outer + depth);
                case 1: return (along, outer - depth);
                case 2: return (outer + depth, along);
                default: return (outer - depth, along);
            }
        }

        private static int Mod(int a, int m) { return ((a % m) + m) % m; }

        private static string PidsOf(IEnumerable<TemplatePiece> pieces) { return pieces == null ? "" : string.Join(",", pieces.Select(p => p.Pid).OrderBy(p => p)); }

        /// <summary>The visible wall pieces of a template on a hex; "" when there are none, "#" when a door is there.</summary>
        private static string PiecesAt(Dictionary<int, List<MapObject>> byTile, ProtoDatabase db, BuildingTemplate t, int x, int y)
        {
            if (!BuildingGeometry.Inside(x, y)) return "";
            if (!byTile.TryGetValue(BuildingGeometry.Tile(x, y), out List<MapObject> here)) return "";
            if (here.Any(o => BuildingTemplate.IsDoor(db, o.Pid))) return "#";
            return string.Join(",", here.Where(o => t.VisiblePids.Contains(o.Pid)).Select(o => o.Pid).OrderBy(p => p));
        }

        /// <summary>
        /// Finds the house wall under a clicked hex: the template edge whose wall columns best match the columns
        /// around the click. Gives the edge and its outer line. False when nothing matches well.
        /// </summary>
        public static bool FindEdge(FalloutMap map, int elevation, ProtoDatabase db, IList<BuildingTemplate> templates, int tile,
            out BuildingTemplate template, out int edge, out int outer)
        {
            template = null; edge = -1; outer = -1;
            int cx = BuildingGeometry.Hx(tile), cy = BuildingGeometry.Hy(tile);
            double best = 0;
            var cache = new Dictionary<(BuildingTemplate, int, int), string>();
            // Index the objects once; the loops below look up many hexes per template and edge.
            var byTile = new Dictionary<int, List<MapObject>>();
            var wallTiles = new HashSet<int>();
            foreach (MapObject obj in map.Objects[elevation])
            {
                if (obj == null) continue;
                if (!byTile.TryGetValue(obj.Tile, out List<MapObject> list)) byTile[obj.Tile] = list = new List<MapObject>();
                list.Add(obj);
                if (obj.ObjectType == ObjectType.Wall) wallTiles.Add(obj.Tile);
            }
            foreach (BuildingTemplate t in templates.Where(b => !b.IsTent))
                for (int e = 0; e < 4; e++)
                {
                    HashSet<string> wall = t.SigSet(e);
                    int along = e < 2 ? cx : cy;
                    for (int d0 = 0; d0 < BuildingTemplate.Band; d0++)
                    {
                        int o = e == 0 ? cy - d0 : e == 1 ? cy + d0 : e == 2 ? cx - d0 : cx + d0;
                        int match = 0, total = 0;
                        for (int k = -4; k <= 4; k++)
                        {
                            var parts = new List<string>();
                            for (int d = 0; d < BuildingTemplate.Band; d++)
                            {
                                var (x, y) = AbsoluteEdgeCell(e, o, along + k, d);
                                if (!cache.TryGetValue((t, x, y), out string have)) cache[(t, x, y)] = have = PiecesAt(byTile, db, t, x, y);
                                parts.Add(have.Length == 0 ? "-" : have);
                            }
                            string column = string.Join("|", parts);
                            if (column == "-|-") continue;
                            total++;
                            if (wall.Contains(BuildingTemplate.ParityKey(e, along + k) + ":" + column)) match++;
                        }
                        double score = total < 4 ? 0 : (double)match / 9;
                        // The wall on the far side of the house must be inward from this one.
                        if (score > 0 && HasWallInward(wallTiles, e, o, along)) score += 0.5;
                        if (score > best) { best = score; template = t; edge = e; outer = o; }
                    }
                }
            return best >= 1.0;
        }

        private static bool HasWallInward(HashSet<int> tiles, int edge, int outer, int along)
        {
            for (int depth = BuildingTemplate.Band + 2; depth < BuildingTemplates.MaxSize; depth++)
            {
                var (x, y) = AbsoluteEdgeCell(edge, outer, along, depth);
                if (!BuildingGeometry.Inside(x, y)) return false;
                if (tiles.Contains(BuildingGeometry.Tile(x, y))) return true;
            }
            return false;
        }

        /// <summary>Adds a door with its doorframe, or a window, copied from an original house of the same family.</summary>
        public static BuildingEdit AddOpening(FalloutMap map, int elevation, ProtoDatabase db, IList<BuildingTemplate> templates, int tile, bool door)
        {
            var result = new BuildingEdit();
            if (!FindEdge(map, elevation, db, templates, tile, out BuildingTemplate t, out int edge, out int outer))
            {
                result.Message = "Click a straight part of a wall drawn with Draw building or Draw wall.";
                return result;
            }
            // A real door beats an open doorway.
            List<EdgeStamp> stamps = (door ? t.Doors : t.Windows).Where(s => s.Edge == edge).OrderBy(s => door && !HasDoorPiece(s) ? 1 : 0).ToList();
            if (stamps.Count == 0)
            {
                string[] names = { "back", "front", "left", "right" };
                result.Message = "The original " + t.Family + " houses have no " + (door ? "door" : "window") + " in the " + names[edge] + " wall. Try another wall.";
                return result;
            }
            EdgeStamp stamp = null;
            int along = 0;
            List<int> tiles = null;
            // A window never replaces a door: take the first window copy whose span holds no door, narrow ones first.
            foreach (EdgeStamp s in door ? stamps.Take(1) : stamps.OrderBy(s => s.Radius))
            {
                // The opening centre sits on a hex of the same parity as in the original, so the sprites line up.
                int a = edge < 2 ? BuildingGeometry.Hx(tile) : BuildingGeometry.Hy(tile);
                if ((a & 1) != s.Parity) a++;
                List<int> span = SpanTiles(edge, outer, a, s.Radius);
                if (!door && span.Any(h => HasDoorAt(map, elevation, db, h))) continue;
                stamp = s; along = a; tiles = span;
                break;
            }
            if (stamp == null)
            {
                result.Message = "A window here would cover a door. Click further from the door.";
                return result;
            }
            BuildingTemplate.ClearCells(map, elevation, tiles, db);
            foreach (var cell in stamp.Cells)
            {
                var (x, y) = AbsoluteEdgeCell(edge, outer, along + cell.Key.Item1, cell.Key.Item2);
                if (BuildingGeometry.Inside(x, y)) result.Objects += BuildingTemplate.Place(map, elevation, db, cell.Value, BuildingGeometry.Tile(x, y));
            }
            result.Done = true;
            result.Message = "Added a " + (door ? "door with its doorframe" : "window") + ", copied from " + stamp.Source + ".";
            return result;
        }

        /// <summary>The hexes of a straight wall from one hex to another, along a row or a column.</summary>
        public static List<int> WallHexes(int fromTile, int toTile, BuildingTemplate t = null)
        {
            int ax = BuildingGeometry.Hx(fromTile), ay = BuildingGeometry.Hy(fromTile), bx = BuildingGeometry.Hx(toTile), by = BuildingGeometry.Hy(toTile);
            bool row = Math.Abs(bx - ax) >= Math.Abs(by - ay);
            if (!row && t != null) ax = ColumnOuter(t, ax);
            var hexes = new List<int>();
            int from = row ? Math.Min(ax, bx) : Math.Min(ay, by), to = row ? Math.Max(ax, bx) : Math.Max(ay, by);
            for (int a = from; a <= to; a++)
                for (int d = 0; d < BuildingTemplate.Band; d++)
                {
                    int x = row ? a : ax + d, y = row ? ay - d : a;
                    if (BuildingGeometry.Inside(x, y)) hexes.Add(BuildingGeometry.Tile(x, y));
                }
            return hexes;
        }

        /// <summary>Wall sprites line up only on hex columns of the same parity as in the original house.</summary>
        private static int ColumnOuter(BuildingTemplate t, int ax) { return ((ax - t.X0) & 1) == 0 ? ax : ax - 1; }

        /// <summary>
        /// Draws one straight wall with the template's front or left wall, the sides seen from outside. When the walls close a box, the box
        /// is redrawn as a whole house with proper corners, floor and roof.
        /// </summary>
        public static BuildingEdit DrawWall(FalloutMap map, int elevation, ProtoDatabase db, BuildingTemplate t, int fromTile, int toTile)
        {
            var result = new BuildingEdit();
            map.EnsureElevation(elevation);
            int ax = BuildingGeometry.Hx(fromTile), ay = BuildingGeometry.Hy(fromTile), bx = BuildingGeometry.Hx(toTile), by = BuildingGeometry.Hy(toTile);
            bool row = Math.Abs(bx - ax) >= Math.Abs(by - ay);
            // The front (bottom) and left walls are the ones seen from outside, so a single wall uses them.
            int edge = row ? 1 : 2;
            int outer = row ? ay : ColumnOuter(t, ax);
            int from = row ? Math.Min(ax, bx) : Math.Min(ay, by), to = row ? Math.Max(ax, bx) : Math.Max(ay, by);
            List<int> tiles = WallHexes(fromTile, toTile, t);
            BuildingTemplate.ClearCells(map, elevation, tiles, db);
            // Each step along the wall must stand on a hex of the same parity as in the original; skip one if needed.
            int[] path = t.EdgePath(edge, to - from + 2, true);
            int start = row ? t.X0 : t.Y0;
            int shift = ((start + path[0]) & 1) != (from & 1) ? 1 : 0;
            for (int a = from; a <= to; a++)
                for (int d = 0; d < BuildingTemplate.Band; d++)
                {
                    if (!t.Cells.TryGetValue(EdgeCell(t.W, t.H, edge, path[a - from + shift], d), out List<TemplatePiece> pieces)) continue;
                    var (x, y) = AbsoluteEdgeCell(edge, outer, a, d);
                    if (BuildingGeometry.Inside(x, y)) result.Objects += BuildingTemplate.Place(map, elevation, db, pieces, BuildingGeometry.Tile(x, y));
                }
            result.Done = true;
            result.Message = "Drew a wall of " + (to - from + 1) + " hexes.";
            BuildingEdit closed = CloseBox(map, elevation, db, t, tiles);
            if (closed != null) { closed.Message = "The walls close a house. " + closed.Message; return closed; }
            return result;
        }

        /// <summary>When walls around the new wall enclose a box, draws the whole house over that box.</summary>
        private static BuildingEdit CloseBox(FalloutMap map, int elevation, ProtoDatabase db, BuildingTemplate t, List<int> newTiles)
        {
            // Walls are thickened by one hex, so small gaps where hand-drawn walls meet still close the box.
            var walls = new HashSet<int>(map.Objects[elevation].Where(o => o != null && o.Tile >= 0 && (o.ObjectType == ObjectType.Wall || BuildingTemplate.IsDoor(db, o.Pid))).Select(o => o.Tile));
            var blocked = new HashSet<int>(walls);
            foreach (int w in walls)
                foreach (var (x, y) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int nx = BuildingGeometry.Hx(w) + x, ny = BuildingGeometry.Hy(w) + y;
                    if (BuildingGeometry.Inside(nx, ny)) blocked.Add(BuildingGeometry.Tile(nx, ny));
                }
            bool[] inside = InsideMask(map, elevation, blocked);
            var near = new HashSet<int>();
            foreach (int n in newTiles)
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int x = BuildingGeometry.Hx(n) + dx, y = BuildingGeometry.Hy(n) + dy;
                        if (BuildingGeometry.Inside(x, y)) near.Add(BuildingGeometry.Tile(x, y));
                    }
            foreach (List<int> comp in Components(inside, 4, 6000))
            {
                // The box: the walls right around the enclosed area.
                var around = new HashSet<int>();
                foreach (int hex in comp)
                    for (int dy = -3; dy <= 3; dy++)
                        for (int dx = -3; dx <= 3; dx++)
                        {
                            int x = BuildingGeometry.Hx(hex) + dx, y = BuildingGeometry.Hy(hex) + dy;
                            if (BuildingGeometry.Inside(x, y) && walls.Contains(BuildingGeometry.Tile(x, y))) around.Add(BuildingGeometry.Tile(x, y));
                        }
                if (!around.Any(near.Contains)) continue;
                int x0 = around.Min(BuildingGeometry.Hx), x1 = around.Max(BuildingGeometry.Hx);
                int y0 = around.Min(BuildingGeometry.Hy), y1 = around.Max(BuildingGeometry.Hy);
                // Remove the hand-drawn walls first, so the house replaces them instead of doubling them.
                var box = new List<int>();
                for (int y = y0 - 1; y <= y1 + 1; y++)
                    for (int x = x0 - 1; x <= x1 + 1; x++)
                        if (BuildingGeometry.Inside(x, y)) box.Add(BuildingGeometry.Tile(x, y));
                BuildingTemplate.ClearCells(map, elevation, new HashSet<int>(box), db);
                return t.Stamp(map, elevation, db, x0, y0, x1, y1);
            }
            return null;
        }
    }
}
