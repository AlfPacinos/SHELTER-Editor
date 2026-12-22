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
        /// the box is redrawn as a whole building with corners, floor and roof.
        /// </summary>
        public static BuildingEdit DrawWall(FalloutMap map, int elevation, ProtoDatabase db, BuildingTemplate t, int fromTile, int toTile)
        {
            var result = new BuildingEdit();
            map.EnsureElevation(elevation);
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
                if (step) t.PlaceWall(map, elevation, db, "", BuildingGeometry.Tile(x, y));
                result.Objects += t.PlaceWall(map, elevation, db, art, BuildingGeometry.Tile(x, step ? y + 1 : y));
            }
            result.Done = true;
            result.Message = "Drew a wall of " + (to - from + 1) + " hexes.";
            BuildingEdit closed = CloseBox(map, elevation, db, t, tiles);
            if (closed != null) { closed.Message = "The walls close a building. " + closed.Message; return closed; }
            return result;
        }

        /// <summary>When walls around the new wall enclose a box, draws the whole building over that box.</summary>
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
                BuildingTemplate.ClearCells(map, elevation, new HashSet<int>(box), db);
                return t.Stamp(map, elevation, db, x0, y0, x1, y1);
            }
            return null;
        }
    }
}
