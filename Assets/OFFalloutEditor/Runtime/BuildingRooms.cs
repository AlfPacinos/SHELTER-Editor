using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Walls that meet standing ones: a wall or a room inside a building, or a building that shares a wall with the next one.
    /// The standing walls stay, and get the game's own joint pieces where the new ones end on them.
    /// </summary>
    public sealed class BuildingRooms
    {
        private readonly FalloutMap map;
        private readonly int elevation;
        private readonly ProtoDatabase db;
        private readonly BuildingTemplate style;
        private readonly List<BuildingKit> kits;
        private readonly IList<BuildingTemplate> styles;
        /// <summary>Adobe walls join in their own way.</summary>
        private BuildingMerge beside;
        private readonly BuildingTemplates.WallMap walls;
        /// <summary>Hexes a person can stand on inside a building, those under furniture included.</summary>
        private readonly HashSet<(int, int)> inside = new HashSet<(int, int)>();
        /// <summary>Every hex with a wall, a door or a blocker.</summary>
        private readonly HashSet<int> solid = new HashSet<int>();
        /// <summary>Hexes of a door that hold only a blocker.</summary>
        private readonly HashSet<(int, int)> doorways = new HashSet<(int, int)>();
        /// <summary>The new wall hexes, and the outer piece for each when the wall is one of a new building.</summary>
        private readonly Dictionary<(int, int), string> cells = new Dictionary<(int, int), string>();
        private bool annex;
        private int x0, y0, w, h, startX, startY;

        private BuildingRooms(FalloutMap map, int elevation, ProtoDatabase db, IList<BuildingTemplate> styles, BuildingTemplate style)
        {
            this.map = map; this.elevation = elevation; this.db = db; this.style = style; this.styles = styles;
            kits = BuildingAreas.Kits(styles, style);
            walls = new BuildingTemplates.WallMap(map, elevation, db);
            solid.UnionWith(walls.At.Keys.Select(c => BuildingGeometry.Tile(c.Item1, c.Item2)));
            if (solid.Count == 0) return;
            solid.UnionWith(map.Objects[elevation].Where(o => o != null && o.Tile >= 0 && BuildingTemplate.IsBlocker(db, o.Pid)).Select(o => o.Tile));
            foreach (List<int> room in BuildingTemplates.Components(BuildingTemplates.InsideMask(map, elevation, solid), 4, 6000).Where(a => BuildingAreas.IsBuilding(a, walls, kits, db)))
                foreach (int t in room) inside.Add((BuildingGeometry.Hx(t), BuildingGeometry.Hy(t)));
            foreach (int t in solid)
            {
                var c = (BuildingGeometry.Hx(t), BuildingGeometry.Hy(t));
                if (walls.At.ContainsKey(c)) continue;
                if (InDoorway(c)) doorways.Add(c);
                else if (Around(c).Count(inside.Contains) >= 2) inside.Add(c);
            }
        }

        /// <summary>A blocker or hidden wall in line with the frame of a door.</summary>
        private bool InDoorway((int x, int y) c)
        {
            bool Solid(int x, int y) { return BuildingGeometry.Inside(x, y) && solid.Contains(BuildingGeometry.Tile(x, y)); }
            bool Frame(int x, int y) { return walls.Any(x, y, p => kits.Any(k => k.IsOpening(p) || k.IsDoorOrWindow(p))); }
            return (Solid(c.x - 1, c.y) && Solid(c.x + 1, c.y) && (Frame(c.x - 1, c.y) || Frame(c.x + 1, c.y)))
                || (Solid(c.x, c.y - 1) && Solid(c.x, c.y + 1) && (Frame(c.x, c.y - 1) || Frame(c.x, c.y + 1)));
        }

        private static (int, int)[] Around((int x, int y) c) { return new[] { (c.x + 1, c.y), (c.x - 1, c.y), (c.x, c.y + 1), (c.x, c.y - 1) }; }
        private static bool Usable(FalloutMap map, int elevation, BuildingTemplate style) { return !style.IsTent && style.Kit != null && map.HasElevation(elevation); }

        /// <summary>A wall inside a building. Null when the line runs through no room. Its ends reach for a wall up to two hexes away.</summary>
        public static BuildingRooms Line(FalloutMap map, int elevation, ProtoDatabase db, IList<BuildingTemplate> styles, BuildingTemplate style, bool row, int line, int from, int to)
        {
            if (!Usable(map, elevation, style)) return null;
            var r = new BuildingRooms(map, elevation, db, styles, style);
            (int, int) At(int a) { return row ? (a, line) : (line, a); }
            for (int a = from; a <= to; a++)
            {
                if (!r.inside.Contains(At(a))) continue;
                int first = a, last = a;
                while (r.inside.Contains(At(first - 1))) first--;
                while (r.inside.Contains(At(last + 1))) last++;
                a = last;
                int start = Math.Max(first, from), end = Math.Min(last, to);
                if (start - first <= 2) start = first;
                if (last - end <= 2) end = last;
                if (end - start < 1) continue;
                for (int i = start; i <= end; i++) r.cells[At(i)] = null;
            }
            r.startX = from; r.startY = r.cells.Count == 0 ? from : r.cells.Keys.Min(c => c.Item2);
            return r.cells.Count == 0 ? null : r;
        }

        /// <summary>A box drawn inside a building (a room), or one that shares a wall with a building beside it. Null when it is neither.</summary>
        public static BuildingRooms Box(FalloutMap map, int elevation, ProtoDatabase db, IList<BuildingTemplate> styles, BuildingTemplate style, int ax, int ay, int bx, int by)
        {
            if (!Usable(map, elevation, style)) return null;
            var r = new BuildingRooms(map, elevation, db, styles, style);
            if (r.inside.Count == 0) return null;
            style.Snap(ax, ay, bx, by, out int x0, out int y0, out int w, out int h);
            int x1 = x0 + w - 1, y1 = y0 + h - 1;
            r.Snap(ref x0, ref x1, true, y0, y1);
            r.Snap(ref y0, ref y1, false, x0, x1);
            r.x0 = r.startX = x0; r.y0 = r.startY = y0; r.w = x1 - x0 + 1; r.h = y1 - y0 + 1;
            return r.PlanBox() ? r : null;
        }

        private bool PlanBox()
        {
            int x1 = x0 + w - 1, y1 = y0 + h - 1, shared = 0, foreign = 0, within = 0, floor = 0;
            for (int y = y0 + 1; y < y1; y++)
                for (int x = x0 + 1; x < x1; x++) { floor++; if (inside.Contains((x, y)) || (walls.At.ContainsKey((x, y)) && !(y == y0 + 1 && (x & 1) == 0 && KitAt((x, y))?.Adobe == true))) within++; }
            annex = within == 0;
            if (!annex && within < floor) return false;
            Dictionary<(int, int), string> outer = annex ? style.Layout(x0, y0, w, h) : null;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    if (x != x0 && x != x1 && y != y0 && y != y1) continue;
                    if (walls.At.ContainsKey((x, y))) { shared++; if (KitAt((x, y)) == null && !walls.Any(x, y, BuildingTemplate.IsHiddenWall)) foreign++; continue; }
                    if (!annex && !inside.Contains((x, y))) return false;
                    cells[(x, y)] = annex ? outer[(x - x0, y - y0)] : null;
                }
            if (cells.Count == 0 || (annex && (shared < 5 || foreign * 2 > shared))) return false;
            if (annex && (style.Kit.Adobe || cells.Keys.SelectMany(c => Around(c)).Any(c => KitAt(c)?.Adobe == true)))
            {
                beside = BuildingMerge.Beside(map, elevation, db, styles, style, x0, y0, w, h);
                return beside != null;
            }
            if (annex) for (int y = y0 + 1; y < y1; y++) for (int x = x0 + 1; x < x1; x++) inside.Add((x, y));
            return true;
        }

        /// <summary>Moves a side of the box onto a wall two hexes beside it.</summary>
        private void Snap(ref int from, ref int to, bool columns, int across0, int across1)
        {
            int On(int line)
            {
                int n = 0;
                for (int a = across0; a <= across1; a++) if (walls.At.ContainsKey(columns ? (line, a) : (a, line))) n++;
                return n;
            }
            if (On(from) < 5) foreach (int d in new[] { -2, 2 }) if (On(from + d) >= 5 && to - from - d + 1 >= BuildingTemplate.MinSize) { from += d; break; }
            if (On(to) < 5) foreach (int d in new[] { 2, -2 }) if (On(to + d) >= 5 && to + d - from + 1 >= BuildingTemplate.MinSize) { to += d; break; }
        }

        /// <summary>The hexes that get a wall, for the preview.</summary>
        public List<int> Outline() { return beside != null ? beside.Outline() : cells.Keys.Where(c => BuildingGeometry.Inside(c.Item1, c.Item2)).Select(c => BuildingGeometry.Tile(c.Item1, c.Item2)).ToList(); }

        private bool Wall(int x, int y) { return walls.At.ContainsKey((x, y)) || cells.ContainsKey((x, y)); }
        private static int Arms(Func<int, int, bool> wall, int x, int y)
        {
            return (wall(x + 1, y) ? BuildingJoints.East : 0) | (wall(x - 1, y) ? BuildingJoints.West : 0) | (wall(x, y + 1) ? BuildingJoints.South : 0) | (wall(x, y - 1) ? BuildingJoints.North : 0);
        }
        private static bool Straight(int arms) { return (arms & (BuildingJoints.East | BuildingJoints.West)) == 0 || (arms & (BuildingJoints.South | BuildingJoints.North)) == 0; }
        private BuildingKit KitAt((int, int) c) { return kits.FirstOrDefault(k => walls.Any(c.Item1, c.Item2, k.Draws)) ?? kits.FirstOrDefault(k => walls.Any(c.Item1, c.Item2, k.Owns)); }

        /// <summary>A door or window, or a hidden wall that is part of one.</summary>
        private bool InOpening((int, int) c)
        {
            if (walls.Any(c.Item1, c.Item2, p => kits.Any(k => k.IsOpening(p) || k.IsDoorOrWindow(p)) || BuildingTemplate.IsDoor(db, p) || BuildingTemplate.IsWindowDecor(db, p))) return true;
            bool hidden = walls.At.TryGetValue(c, out List<MapObject> here) && here.All(o => BuildingTemplate.IsHiddenWall(o.Pid));
            if (hidden && InDoorway(c)) return true;
            // Under a corner or a joint a hidden wall is normal. The stepped front of adobe has one on every other hex.
            return hidden && Straight(Arms((x, y) => walls.At.ContainsKey((x, y)), c.Item1, c.Item2 - 1)) && !walls.At.ContainsKey((c.Item1, c.Item2 + 1));
        }

        /// <summary>Draws the walls, the joints, and for a new building its floor and roof.</summary>
        public BuildingEdit Draw()
        {
            if (beside != null) return beside.Draw();
            var result = new BuildingEdit { X0 = x0, Y0 = y0, W = w, H = h };
            List<(int, int)> joined = cells.Keys.SelectMany(c => Around(c)).Where(c => walls.At.ContainsKey(c) && !cells.ContainsKey(c)).Distinct().ToList();
            joined.RemoveAll(c => Straight(Arms(Wall, c.Item1, c.Item2)));
            if (joined.Any(InOpening) || cells.Keys.Any(c => Around(c).Any(doorways.Contains)))
            {
                result.Message = "A wall would end at a door or window there. Move it a few hexes to the side.";
                return result;
            }
            List<(int, int)> hidden = PutJoints(joined);

            BuildingTemplate.ClearCells(map, elevation, new HashSet<int>(cells.Keys.Select(c => BuildingGeometry.Tile(c.Item1, c.Item2))), db);
            foreach (var c in cells)
            {
                var (x, y) = c.Key;
                BuildingTemplate by = c.Value == null ? style.Inner : style;
                string joint = c.Value != null && Convex(x, y) ? null : JointName(by.Kit, x, y, c.Value == null);
                if (joint != null && Covers(by.Kit, x, y)) hidden.Add((x, y + 1));
                result.Objects += by.PlaceWall(map, elevation, db, joint ?? c.Value ?? Plain(by.Kit, x, y), BuildingGeometry.Tile(x, y));
            }
            Hide(hidden);
            if (annex) result.Squares = style.PaintSquares(map, elevation, x0, y0, w, h, (x, y) => inside.Contains((x, y)));
            result.Done = true;
            result.Message = annex ? "Built a " + w + " x " + h + " hex building that shares a wall with the one beside it (" + style.Label + ")."
                : w > 0 ? "Drew a room of " + w + " x " + h + " hexes. Use Add door to open it." : "Drew an inner wall of " + cells.Count + " hexes. Use Add door to open it.";
            return result;
        }

        /// <summary>Puts the right piece where standing walls meet. Returns the hexes those pieces cover.</summary>
        private List<(int, int)> PutJoints(IEnumerable<(int, int)> at)
        {
            var hidden = new List<(int, int)>();
            foreach (var c in at)
            {
                BuildingKit kit = KitAt(c);
                string name = kit?.JointAt(Arms(Wall, c.Item1, c.Item2), inside.Contains((c.Item1 - 1, c.Item2 + 1)));
                if (name == null) continue;
                BuildingTemplate.ClearCells(map, elevation, new[] { BuildingGeometry.Tile(c.Item1, c.Item2) }, db);
                new BuildingTemplate { Kit = kit }.PlaceWall(map, elevation, db, name, BuildingGeometry.Tile(c.Item1, c.Item2));
                if (Covers(kit, c.Item1, c.Item2) && !InOpening((c.Item1, c.Item2 + 1))) hidden.Add((c.Item1, c.Item2 + 1));
            }
            return hidden;
        }

        private void Hide(List<(int, int)> hidden)
        {
            foreach (var c in hidden)
            {
                BuildingTemplate.ClearCells(map, elevation, new[] { BuildingGeometry.Tile(c.Item1, c.Item2) }, db);
                style.PlaceWall(map, elevation, db, "", BuildingGeometry.Tile(c.Item1, c.Item2));
            }
        }

        /// <summary>Gives a wall that was just drawn outdoors its corners and joints with the walls it touches.</summary>
        internal static void Join(FalloutMap map, int elevation, ProtoDatabase db, IList<BuildingTemplate> styles, BuildingTemplate style, List<int> tiles)
        {
            if (!Usable(map, elevation, style)) return;
            var r = new BuildingRooms(map, elevation, db, styles, style);
            r.Hide(r.PutJoints(tiles.Select(t => (BuildingGeometry.Hx(t), BuildingGeometry.Hy(t))).SelectMany(c => new[] { c }.Concat(Around(c))).Distinct()
                .Where(c => r.walls.At.ContainsKey(c) && !Straight(Arms(r.Wall, c.Item1, c.Item2)) && !r.InOpening(c)).ToList()));
        }

        /// <summary>The picture of a corner or joint reaches over the hex below it, so that hex gets no picture of its own.</summary>
        private bool Covers(BuildingKit kit, int x, int y) { return Wall(x, y + 1) && (inside.Contains((x - 1, y + 1)) ? kit.RightStart : kit.LeftStart) > 1; }

        /// <summary>A corner of the new building that touches nothing keeps the corner of the style.</summary>
        private bool Convex(int x, int y) { return Straight(Arms(Wall, x, y)) || (Arms(Wall, x, y) == Arms((a, b) => (a == x0 || a == x0 + w - 1 || b == y0 || b == y0 + h - 1) && a >= x0 && b >= y0 && a < x0 + w && b < y0 + h, x, y)); }

        private string JointName(BuildingKit kit, int x, int y, bool room)
        {
            int arms = Arms(Wall, x, y);
            return Straight(arms) ? null : kit.JointAt(arms, room || inside.Contains((x - 1, y + 1)));
        }

        private string Plain(BuildingKit kit, int x, int y)
        {
            int arms = Arms(Wall, x, y);
            bool row = (arms & (BuildingJoints.East | BuildingJoints.West)) != 0;
            if (kit.ToRight != null && row && walls.At.ContainsKey((x + 1, y)) && !walls.Any(x + 1, y, kit.Owns)) return kit.ToRight;
            if (kit.FromAbove != null && !row && walls.At.ContainsKey((x, y - 1)) && !walls.Any(x, y - 1, kit.Owns)) return kit.FromAbove;
            return row ? kit.WallAt(BuildingKit.Back, x, startX) : kit.WallAt(BuildingKit.Right, y, startY + kit.RightStart);
        }
    }
}
