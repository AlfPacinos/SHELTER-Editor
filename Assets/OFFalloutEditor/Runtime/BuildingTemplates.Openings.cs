using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Doors and windows: only pieces of the style the clicked wall is made of are ever used.</summary>
    public static partial class BuildingTemplates
    {
        /// <summary>How far from the click a door or window may move to fit between corners and other openings.</summary>
        private const int MaxShift = 8;
        private static readonly string[] SideNames = { "back", "front", "left", "right" };

        /// <summary>Styles with the same art front and back cannot tell the two apart by the wall.</summary>
        private static string SideName(BuildingKit kit, int side)
        {
            if (side < BuildingKit.Left) return kit.SameRows ? "front or back" : SideNames[side];
            return kit.SameColumns ? "left or right" : SideNames[side];
        }

        /// <summary>A hex of a wall: "along" the wall line, "out" rows or columns away from it.</summary>
        private static (int, int) WallCell(int side, int line, int along, int away) { return side < BuildingKit.Left ? (along, line + away) : (line + away, along); }

        /// <summary>True when the wall line has a plain wall piece of the style on this hex.</summary>
        private static bool PlainAt(WallMap walls, BuildingKit kit, int side, int line, int along)
        {
            var c = WallCell(side, line, along, 0);
            if (walls.Any(c.Item1, c.Item2, p => kit.IsWall(side, p) && !kit.IsOpening(p))) return true;
            if (!kit.Adobe || side != BuildingKit.Front || (along & 1) != 0) return false;
            var stepped = WallCell(side, line, along, 1);
            return walls.Any(stepped.Item1, stepped.Item2, p => kit.IsWall(side, p) && !kit.IsOpening(p));
        }

        /// <summary>The style, side and line of the wall under a clicked hex. False when no straight wall of a known style is there.</summary>
        internal static bool FindWall(WallMap walls, IEnumerable<BuildingTemplate> styles, int tile, out BuildingTemplate style, out int side, out int line)
        {
            style = null; side = -1; line = -1;
            int cx = BuildingGeometry.Hx(tile), cy = BuildingGeometry.Hy(tile);
            double best = 0;
            foreach (BuildingTemplate t in WithRooms(styles))
                for (int e = 0; e < 4; e++)
                    for (int off = -1; off <= 1; off++)
                    {
                        int at = (e < BuildingKit.Left ? cy : cx) + off, along = e < BuildingKit.Left ? cx : cy;
                        if ((at & 1) == 0) continue;
                        int plain = 0, drawn = 0;
                        for (int k = -4; k <= 4; k++)
                        {
                            if (!PlainAt(walls, t.Kit, e, at, along + k)) continue;
                            plain++;
                            var c = WallCell(e, at, along + k, 0);
                            if (walls.Any(c.Item1, c.Item2, t.Kit.Draws)) drawn++;
                        }
                        if (plain < 3) continue;
                        // Pieces the style draws itself count a bit more than pieces it only accepts; a direct hit beats the row beside it.
                        double score = plain + drawn * 0.1 - Math.Abs(off) * 0.5;
                        if (score > best) { best = score; style = t; side = e; line = at; }
                    }
            return style != null;
        }

        /// <summary>Adds a door with its frame, or a window, cut whole from an original building of the same style.</summary>
        public static BuildingEdit AddOpening(FalloutMap map, int elevation, ProtoDatabase db, IList<BuildingTemplate> styles, int tile, bool door)
        {
            var result = new BuildingEdit();
            var walls = new WallMap(map, elevation, db);
            string kind = door ? "door" : "window";
            if (!FindWall(walls, styles, tile, out BuildingTemplate t, out int side, out int line))
            {
                result.Message = "Click a straight part of a wall drawn with Draw building or Draw wall.";
                return result;
            }
            List<WallOpening> choices = (door ? t.Doors : t.Windows).Where(o => o.Side == side).ToList();
            if (choices.Count == 0)
            {
                List<string> others = Enumerable.Range(0, 4).Where(s => (door ? t.Doors : t.Windows).Any(o => o.Side == s)).Select(s => SideNames[s]).ToList();
                result.Message = (t.Kit.IsOwn ? "Your tileset has no " : "The game has no picture of a ") + kind + " for this wall (" + SideName(t.Kit, side) + ") of the style " + t.Label + ". "
                    + (others.Count == 0 ? "This style has no " + kind + "s at all." : "It has them for: " + string.Join(", ", others) + ".");
                return result;
            }
            int click = side < BuildingKit.Left ? BuildingGeometry.Hx(tile) : BuildingGeometry.Hy(tile);
            WallOpening pick = null;
            int at = 0;
            double best = double.MaxValue;
            for (int i = 0; i < choices.Count; i++)
                for (int step = -MaxShift; step <= MaxShift; step++)
                {
                    WallOpening o = choices[i];
                    int start = click - o.Length / 2 + step;
                    if ((o.Parity >= 0 && (start & 1) != o.Parity) || !Enumerable.Range(start - 1, o.Length + 2).All(a => PlainAt(walls, t.Kit, side, line, a))) continue;
                    // Close to the click, a common kind, and beside the wall pieces it stands beside in the game.
                    double cost = Math.Abs(step) + i * 3 + (EndsFit(walls, t.Kit, side, line, start, o) ? 0 : 12);
                    if (cost < best) { best = cost; pick = o; at = start; }
                }
            if (pick != null)
            {
                result.Objects = PlaceOpening(map, elevation, db, t, side, line, at, pick);
                result.Done = true;
                result.Message = "Added a " + kind + " to the " + SideName(t.Kit, side) + " wall (" + t.Label + "), copied from " + pick.Source + ".";
                return result;
            }
            result.Message = "No room for a " + kind + " here. It needs " + (choices.Min(o => o.Length) + 2) + " hexes of plain wall, away from corners, doors and windows.";
            return result;
        }

        private static bool EndsFit(WallMap walls, BuildingKit kit, int side, int line, int start, WallOpening o)
        {
            Func<int, int, bool> has = (along, pid) => pid == 0 || Enumerable.Range(0, 2).Any(d => { var c = WallCell(side, line, along, d); return walls.Any(c.Item1, c.Item2, p => p == pid); });
            return o.Ends.Any(e => has(start - 1, e.Item1) && has(start + o.Length, e.Item2));
        }

        private static int PlaceOpening(FalloutMap map, int elevation, ProtoDatabase db, BuildingTemplate t, int side, int line, int start, WallOpening o)
        {
            var clear = new HashSet<int>();
            bool stepped = t.Kit.Adobe && side == BuildingKit.Front;
            for (int k = 0; k < o.Length; k++)
                for (int d = -1; d <= 1; d++)
                {
                    var (x, y) = WallCell(side, line, start + k, d);
                    if (BuildingGeometry.Inside(x, y) && (d == 0 || (d == 1 && stepped) || o.Cells.ContainsKey((k, d)))) clear.Add(BuildingGeometry.Tile(x, y));
                }
            BuildingTemplate.ClearCells(map, elevation, clear, db);
            int placed = 0;
            foreach (var cell in o.Cells)
            {
                var (x, y) = WallCell(side, line, start + cell.Key.Item1, cell.Key.Item2);
                if (BuildingGeometry.Inside(x, y)) placed += BuildingTemplate.Place(map, elevation, db, cell.Value, BuildingGeometry.Tile(x, y));
            }
            return placed;
        }
    }
}
