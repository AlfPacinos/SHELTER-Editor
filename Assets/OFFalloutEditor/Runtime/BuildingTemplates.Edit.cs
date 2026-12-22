using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Drawing single walls, and closing them into a building.</summary>
    public static partial class BuildingTemplates
    {
        /// <summary>The hexes of a straight wall from one hex to another. Wall lines stand on odd rows and odd columns.</summary>
        public static List<int> WallHexes(int fromTile, int toTile, BuildingTemplate t = null)
        {
            Line(fromTile, toTile, out bool row, out int line, out int from, out int to);
            return Enumerable.Range(from, to - from + 1).Select(a => row ? (a, line) : (line, a)).Where(c => BuildingGeometry.Inside(c.Item1, c.Item2))
                .Select(c => BuildingGeometry.Tile(c.Item1, c.Item2)).ToList();
        }

        private static void Line(int fromTile, int toTile, out bool row, out int line, out int from, out int to)
        {
            int ax = BuildingGeometry.Hx(fromTile), ay = BuildingGeometry.Hy(fromTile), bx = BuildingGeometry.Hx(toTile), by = BuildingGeometry.Hy(toTile);
            row = Math.Abs(bx - ax) >= Math.Abs(by - ay);
            line = row ? ay : ax;
            if ((line & 1) == 0) line--;
            line = Math.Max(1, line);
            from = row ? Math.Min(ax, bx) : Math.Min(ay, by);
            to = row ? Math.Max(ax, bx) : Math.Max(ay, by);
        }

        /// <summary>
        /// Draws one straight wall with the front or left wall of the style, the sides seen from outside. When the walls close a box,
        /// the box is redrawn as a whole building with corners, floor and roof. Inside a building it draws a wall between two rooms.
        /// </summary>
        public static BuildingEdit DrawWall(FalloutMap map, int elevation, ProtoDatabase db, BuildingTemplate t, int fromTile, int toTile, IList<BuildingTemplate> styles = null)
        {
            var result = new BuildingEdit();
            map.EnsureElevation(elevation);
            BuildingRooms inner = InnerWall(map, elevation, db, t, fromTile, toTile, styles);
            if (inner != null) return inner.Draw();
            Line(fromTile, toTile, out bool row, out int line, out int from, out int to);
            int side = row ? BuildingKit.Front : BuildingKit.Left;
            List<int> tiles = WallHexes(fromTile, toTile, t);
            BuildingTemplate.ClearCells(map, elevation, tiles, db);
            for (int a = from; a <= to; a++)
            {
                int x = row ? a : line, y = row ? line : a;
                if (!BuildingGeometry.Inside(x, y)) continue;
                string art = t.Kit.WallAt(side, a, from);
                // The narrow front pieces of adobe stand one row further out.
                bool step = row && t.Kit.Adobe && (a & 1) == 0 && BuildingGeometry.Inside(x, y + 1);
                if (step) { t.PlaceWall(map, elevation, db, "", BuildingGeometry.Tile(x, y)); tiles.Add(BuildingGeometry.Tile(x, y + 1)); }
                result.Objects += t.PlaceWall(map, elevation, db, art, BuildingGeometry.Tile(x, step ? y + 1 : y));
            }
            result.Done = true;
            result.Message = "Drew a wall of " + (to - from + 1) + " hexes.";
            BuildingEdit closed = CloseBox(map, elevation, db, t, tiles, styles);
            if (closed != null && closed.Done) { closed.Message = "The walls close a building. " + closed.Message; return closed; }
            if (closed != null) result.Message += " " + closed.Message;
            BuildingRooms.Join(map, elevation, db, styles, t, tiles);
            return result;
        }

        /// <summary>The wall as one between two rooms, or null when it does not run inside a building.</summary>
        public static BuildingRooms InnerWall(FalloutMap map, int elevation, ProtoDatabase db, BuildingTemplate t, int fromTile, int toTile, IList<BuildingTemplate> styles)
        {
            Line(fromTile, toTile, out bool row, out int line, out int from, out int to);
            return BuildingRooms.Line(map, elevation, db, styles, t, row, line, from, to);
        }

        /// <summary>The walls and the hexes right beside them.</summary>
        private static HashSet<int> Thick(IEnumerable<int> walls)
        {
            var all = new HashSet<int>();
            foreach (int w in walls)
                foreach (var (x, y) in new[] { (0, 0), (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int nx = BuildingGeometry.Hx(w) + x, ny = BuildingGeometry.Hy(w) + y;
                    if (BuildingGeometry.Inside(nx, ny)) all.Add(BuildingGeometry.Tile(nx, ny));
                }
            return all;
        }

        /// <summary>The walls of the box that a building beside it stands on too. They must stay, with their doors.</summary>
        private static HashSet<int> SharedWalls(FalloutMap map, int elevation, Func<List<int>, bool> building, List<int> box, HashSet<int> walls, int x0, int y0, int x1, int y1)
        {
            bool Outside(int h) { int x = BuildingGeometry.Hx(h), y = BuildingGeometry.Hy(h); return x < x0 || x > x1 || y < y0 || y > y1; }
            var rooms = new HashSet<int>(Components(InsideMask(map, elevation, walls), 9, 6000).Where(c => c.All(Outside) && building(c)).SelectMany(c => c));
            if (rooms.Count == 0) return new HashSet<int>();
            return new HashSet<int>(box.Where(h => walls.Contains(h) && Enumerable.Range(0, 9).Any(i =>
            {
                int x = BuildingGeometry.Hx(h) + i % 3 - 1, y = BuildingGeometry.Hy(h) + i / 3 - 1;
                return BuildingGeometry.Inside(x, y) && rooms.Contains(BuildingGeometry.Tile(x, y));
            })));
        }

        /// <summary>When walls around the new wall enclose a box, draws the whole building over that box.</summary>
        private static BuildingEdit CloseBox(FalloutMap map, int elevation, ProtoDatabase db, BuildingTemplate t, List<int> newTiles, IList<BuildingTemplate> styles)
        {
            // Walls are thickened by one hex, so small gaps where hand-drawn walls meet still close the box.
            var walls = new HashSet<int>(map.Objects[elevation].Where(o => o != null && o.Tile >= 0 && (o.ObjectType == ObjectType.Wall || BuildingTemplate.IsDoor(db, o.Pid))).Select(o => o.Tile));
            bool[] inside = InsideMask(map, elevation, Thick(walls));
            // A building that stood there before this wall is not closed by it.
            bool[] before = InsideMask(map, elevation, Thick(walls.Except(newTiles)));
            var wallMap = new WallMap(map, elevation, db);
            List<BuildingKit> kits = BuildingAreas.Kits(styles, t);
            bool building(List<int> c) { return BuildingAreas.IsBuilding(c, wallMap, kits, db); }
            var houses = new HashSet<int>(Components(before, 4, 6000).Where(building).SelectMany(c => c));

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
                // In a cave the ground was closed before, but not by a building.
                if (comp.Any(houses.Contains) || (comp.Any(h => before[h]) && !building(comp))) continue;
                // The box: the walls right around the enclosed area.
                var around = new HashSet<int>();
                foreach (int hex in comp)
                    for (int dy = -3; dy <= 3; dy++)
                        for (int dx = -3; dx <= 3; dx++)
                        {
                            if (dx != 0 && dy != 0) continue;
                            int x = BuildingGeometry.Hx(hex) + dx, y = BuildingGeometry.Hy(hex) + dy;
                            if (BuildingGeometry.Inside(x, y) && walls.Contains(BuildingGeometry.Tile(x, y))) around.Add(BuildingGeometry.Tile(x, y));
                        }
                if (!around.Any(near.Contains)) continue;
                int x0 = around.Min(BuildingGeometry.Hx), x1 = around.Max(BuildingGeometry.Hx);
                int y0 = around.Min(BuildingGeometry.Hy), y1 = around.Max(BuildingGeometry.Hy);
                // The front pieces of adobe reach one row past the wall line.
                if (t.Kit.Adobe && (y1 & 1) == 0) y1--;
                // Remove the hand-drawn walls first, so the building replaces them instead of doubling them.
                var box = new List<int>();
                for (int y = y0 - 1; y <= y1 + 1; y++)
                    for (int x = x0 - 1; x <= x1 + 1; x++)
                        if (BuildingGeometry.Inside(x, y)) box.Add(BuildingGeometry.Tile(x, y));
                // Furniture that stands in the box keeps its blockers.
                var kept = new HashSet<int>(map.Objects[elevation].Where(o => o != null && o.Tile >= 0 && o.Pid == SceneryBlockers.SeeThroughPid && !walls.Contains(o.Tile)).Select(o => o.Tile));
                box.RemoveAll(h => kept.Contains(h) && BuildingGeometry.Hx(h) > x0 && BuildingGeometry.Hx(h) < x1 && BuildingGeometry.Hy(h) > y0 && BuildingGeometry.Hy(h) < y1);
                HashSet<int> shared = SharedWalls(map, elevation, building, box, walls, x0, y0, x1, y1);
                if (shared.Count >= 5 && t.Kit.Adobe) return new BuildingEdit { Message = BuildingRooms.AdobeAlone };
                box.RemoveAll(shared.Contains);
                BuildingTemplate.ClearCells(map, elevation, new HashSet<int>(box), db);
                BuildingRooms beside = shared.Count < 5 ? null : BuildingRooms.Box(map, elevation, db, styles, t, x0, y0, x1, y1);
                return beside != null ? beside.Draw() : t.Stamp(map, elevation, db, x0, y0, x1, y1);
            }
            return null;
        }
    }
}
