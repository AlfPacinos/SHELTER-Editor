using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// A new building drawn over standing ones: the walls inside the shared area go, and what is left is one outline. In the
    /// game's maps a corner sprite depends only on the two ways its walls run, so an inner corner uses the same four pieces.
    /// </summary>
    public sealed partial class BuildingMerge
    {
        private readonly FalloutMap map;
        private readonly int elevation;
        private readonly ProtoDatabase db;
        private readonly BuildingTemplate style;
        private readonly BuildingTemplates.WallMap walls;
        /// <summary>Every building style, to know the doors and windows of the standing walls.</summary>
        private readonly IList<BuildingTemplate> Styles;
        /// <summary>Hexes inside the new box, inside the standing buildings it overlaps, and both together.</summary>
        private readonly HashSet<(int, int)> newInside = new HashSet<(int, int)>(), oldInside = new HashSet<(int, int)>(), inside = new HashSet<(int, int)>();
        private Dictionary<(int, int), string> ring;
        /// <summary>Closed areas the new box does not touch, such as other rooms of the same house.</summary>
        private List<List<(int, int)>> others;
        public int X0 { get; private set; }
        public int Y0 { get; private set; }
        public int W { get; private set; }
        public int H { get; private set; }

        private BuildingMerge(FalloutMap map, int elevation, ProtoDatabase db, IList<BuildingTemplate> styles, BuildingTemplate style)
        {
            this.map = map; this.elevation = elevation; this.db = db; this.style = style; Styles = styles;
            walls = new BuildingTemplates.WallMap(map, elevation, db);
        }

        /// <summary>How the box would merge with the buildings standing there. Null when it overlaps none, or lies whole inside one (a room).</summary>
        public static BuildingMerge Find(FalloutMap map, int elevation, ProtoDatabase db, IList<BuildingTemplate> styles, BuildingTemplate style, int ax, int ay, int bx, int by)
        {
            if (style.IsTent || style.Kit == null || style.Kit.Adobe || !map.HasElevation(elevation)) return null;
            var m = new BuildingMerge(map, elevation, db, styles, style);
            style.Snap(ax, ay, bx, by, out int x0, out int y0, out int w, out int h);
            return m.Plan(x0, y0, x0 + w - 1, y0 + h - 1) ? m : null;
        }

        private bool Plan(int x0, int y0, int x1, int y1)
        {
            var solid = new HashSet<int>(walls.At.Keys.Select(c => BuildingGeometry.Tile(c.Item1, c.Item2)));
            if (solid.Count == 0) return false;
            solid.UnionWith(map.Objects[elevation].Where(o => o != null && o.Tile >= 0 && BuildingTemplate.IsBlocker(db, o.Pid)).Select(o => o.Tile));
            others = BuildingTemplates.Components(BuildingTemplates.InsideMask(map, elevation, solid), 9, 6000)
                .Select(c => c.Select(t => (BuildingGeometry.Hx(t), BuildingGeometry.Hy(t))).ToList()).ToList();
            var hit = others.Where(c => c.Any(p => p.Item1 > x0 && p.Item1 < x1 && p.Item2 > y0 && p.Item2 < y1)).ToList();
            // Adobe walls step in and out of their line, so they do not join with straight ones.
            hit.RemoveAll(c => c.Any(p => Styles.Any(s => s.Kit != null && s.Kit.Adobe && walls.Any(p.Item1, p.Item2 + 1, s.Kit.Owns))));
            if (hit.Count == 0) return false;
            // Neither do the walls of a cave or a cliff.
            List<BuildingKit> kits = BuildingAreas.Kits(Styles, style);
            hit.RemoveAll(c => !BuildingAreas.IsBuilding(c.Select(p => BuildingGeometry.Tile(p.Item1, p.Item2)), walls, kits, db));
            if (hit.Count == 0) return false;
            others.RemoveAll(hit.Contains);
            foreach (var c in hit) oldInside.UnionWith(c);
            TakeFurniture(solid);
            SnapToWalls(ref x0, ref x1, true, y0, y1);
            SnapToWalls(ref y0, ref y1, false, x0, x1);
            X0 = x0; Y0 = y0; W = x1 - x0 + 1; H = y1 - y0 + 1;
            for (int y = y0 + 1; y < y1; y++) for (int x = x0 + 1; x < x1; x++) newInside.Add((x, y));
            ring = style.Layout(x0, y0, W, H).ToDictionary(c => (x0 + c.Key.Item1, y0 + c.Key.Item2), c => c.Value);
            if (ring.Keys.All(oldInside.Contains)) return false;
            inside.UnionWith(oldInside);
            inside.UnionWith(newInside);
            return true;
        }

        /// <summary>Hexes blocked by furniture belong to the room. A blocker that closes a gap in the walls touches the ground outside, and does not.</summary>
        private void TakeFurniture(HashSet<int> solid)
        {
            var loose = solid.Select(t => (x: BuildingGeometry.Hx(t), y: BuildingGeometry.Hy(t))).Where(c => !walls.At.ContainsKey(c)).ToList();
            (int, int)[] Around((int x, int y) c) { return new[] { (c.x + 1, c.y), (c.x - 1, c.y), (c.x, c.y + 1), (c.x, c.y - 1) }; }
            bool Foreign((int x, int y) n) { return !oldInside.Contains(n) && !(BuildingGeometry.Inside(n.x, n.y) && solid.Contains(BuildingGeometry.Tile(n.x, n.y))); }
            while (true)
            {
                var more = loose.Where(c => Around(c).Any(oldInside.Contains) && !Around(c).Any(Foreign)).ToList();
                if (more.Count == 0) return;
                oldInside.UnionWith(more);
                loose.RemoveAll(oldInside.Contains);
            }
        }

        /// <summary>A wall drawn one step beside a standing one is moved onto it, so no slits are left between them.</summary>
        private void SnapToWalls(ref int from, ref int to, bool columns, int across0, int across1)
        {
            var lines = new HashSet<int>(walls.At.Keys.Where(c => oldInside.Contains((c.Item1 + 1, c.Item2)) || oldInside.Contains((c.Item1 - 1, c.Item2)) || oldInside.Contains((c.Item1, c.Item2 + 1)) || oldInside.Contains((c.Item1, c.Item2 - 1)))
                .GroupBy(c => columns ? c.Item1 : c.Item2).Where(g => (g.Key & 1) == 1 && g.Count() >= 5).Select(g => g.Key));
            int f = from, t = to;
            bool Overlaps(int a, int b) { return oldInside.Any(p => { int v = columns ? p.Item1 : p.Item2, u = columns ? p.Item2 : p.Item1; return v > a && v < b && u > across0 && u < across1; }); }
            foreach (int d in new[] { -2, 2 })
            {
                if (!lines.Contains(from) && lines.Contains(from + d) && t - (from + d) + 1 >= BuildingTemplate.MinSize && Overlaps(from + d, t)) f = from + d;
                if (!lines.Contains(to) && lines.Contains(to + d) && to + d - f + 1 >= BuildingTemplate.MinSize && Overlaps(f, to + d)) t = to + d;
            }
            from = f; to = t;
        }

        /// <summary>The walls the merged building gains, for the drag preview.</summary>
        public List<int> Outline() { return ring.Keys.Where(c => !inside.Contains(c) && BuildingGeometry.Inside(c.Item1, c.Item2)).Select(c => BuildingGeometry.Tile(c.Item1, c.Item2)).ToList(); }

        private bool Before(int x, int y) { return walls.At.ContainsKey((x, y)); }
        private bool After(int x, int y) { return !inside.Contains((x, y)) && (Before(x, y) || ring.ContainsKey((x, y))); }

        /// <summary>Which of the 4 neighbours are walls: 1 = right, 2 = left, 4 = down, 8 = up.</summary>
        private static int Arms(Func<int, int, bool> wall, int x, int y) { return (wall(x + 1, y) ? 1 : 0) | (wall(x - 1, y) ? 2 : 0) | (wall(x, y + 1) ? 4 : 0) | (wall(x, y - 1) ? 8 : 0); }

        /// <summary>The corner piece for two walls that meet, or -1: right + down is the back left corner, and so on.</summary>
        private static int CornerOf(int arms) { return arms == 5 ? 0 : arms == 6 ? 1 : arms == 9 ? 2 : arms == 10 ? 3 : -1; }

        /// <summary>Draws the box and joins it to the standing buildings.</summary>
        public BuildingEdit Draw()
        {
            var result = new BuildingEdit { X0 = X0, Y0 = Y0, W = W, H = H };
            BuildingKit kit = style.Kit;
            var gone = walls.At.Keys.Where(newInside.Contains).ToList();
            var cut = new List<(int, int)>(gone);
            BuildingTemplate.ClearCells(map, elevation, new HashSet<int>(gone.SelectMany(c => new[] { (c.Item1, c.Item2), (c.Item1, c.Item2 - 1), (c.Item1, c.Item2 + 1) }).Where(newInside.Contains).Select(c => BuildingGeometry.Tile(c.Item1, c.Item2))), db);
            var changed = new List<(int, int)>();
            foreach (var c in ring.Keys)
            {
                var (x, y) = c;
                if (inside.Contains(c) || !BuildingGeometry.Inside(x, y)) continue;
                if (Before(x, y) && Arms(Before, x, y) == Arms(After, x, y)) continue;
                if (Before(x, y)) { changed.Add(c); cut.Add(c); }
                result.Objects += Put(kit, x, y);
            }
            foreach (var (x, y) in changed) FixNeighbours(kit, x, y);
            foreach (var c in cut) CloseHalfOpenings(c);
            result.Squares = PaintFloor() + PaintRoof();
            result.Done = true;
            result.Message = "Merged with the building it overlaps: " + result.Objects + " wall pieces added, the walls between them removed.";
            return result;
        }

        private int Put(BuildingKit kit, int x, int y, bool plain = false)
        {
            int tile = BuildingGeometry.Tile(x, y);
            BuildingTemplate.ClearCells(map, elevation, new[] { tile }, db);
            string name = PieceAt(kit, x, y, plain);
            if (kit == style.Kit) return style.PlaceWall(map, elevation, db, name, tile);
            return new BuildingTemplate { Kit = kit }.PlaceWall(map, elevation, db, name, tile);
        }

        /// <summary>The wall sprite the finished outline needs on a hex; "" is the invisible wall under a tall corner.</summary>
        private string PieceAt(BuildingKit kit, int x, int y, bool plain)
        {
            int arms = Arms(After, x, y), corner = CornerOf(arms);
            // The piece shows the side that faces the lower left: a room for an inner corner, the street for an outer one.
            if (corner >= 0 && !plain) return kit.JointAt(arms, inside.Contains((x - 1, y + 1))) ?? kit.Corners[corner];
            bool row = (arms & 3) == 3 || ((arms & 12) != 12 && (arms & 3) != 0);
            if (row)
            {
                int side = inside.Contains((x, y + 1)) ? BuildingKit.Back : BuildingKit.Front;
                if (side == BuildingKit.Front && kit.FrontFirst != null && !plain && CornerOf(Arms(After, x - 1, y)) == 2) return kit.FrontFirst;
                return kit.WallAt(side, x, X0);
            }
            int column = inside.Contains((x + 1, y)) ? BuildingKit.Left : BuildingKit.Right, start = StartOf(kit, column);
            return !plain && start > 1 && UnderCorner(x, y) ? "" : kit.WallAt(column, y - Y0, start);
        }

        private static int StartOf(BuildingKit kit, int side) { return side == BuildingKit.Left ? kit.LeftStart : kit.RightStart; }
        private bool UnderCorner(int x, int y) { int above = CornerOf(Arms(After, x, y - 1)); return After(x, y - 1) && (above == 0 || above == 1); }

        /// <summary>A corner that came or went changes the piece below it and the first piece of a front wall.</summary>
        private void FixNeighbours(BuildingKit kit, int x, int y)
        {
            if (After(x, y + 1) && !ring.ContainsKey((x, y + 1)) && IsPlain(x, y + 1) && (Arms(After, x, y + 1) & 12) == 12) Put(KitAt(x, y + 1) ?? kit, x, y + 1);
            if (After(x + 1, y) && !ring.ContainsKey((x + 1, y)) && kit.FrontFirst != null && walls.Any(x + 1, y, p => p == kit.Protos[kit.FrontFirst].Pid)) Put(kit, x + 1, y);
        }

        private BuildingKit KitAt(int x, int y) { return Styles.Where(s => !s.IsTent && s.Kit != null).Select(s => s.Kit).FirstOrDefault(k => !k.Adobe && walls.Any(x, y, k.Owns)); }
        private bool IsPlain(int x, int y) { BuildingKit k = KitAt(x, y); return k == null ? walls.Any(x, y, BuildingTemplate.IsHiddenWall) : !Special(k, x, y); }
        private bool Special(BuildingKit k, int x, int y) { return walls.Any(x, y, p => k.IsOpening(p) || k.IsDoorOrWindow(p)); }

        /// <summary>A door or window cut in two by the new building becomes plain wall again.</summary>
        private void CloseHalfOpenings((int, int) from)
        {
            BuildingKit kit = KitAt(from.Item1, from.Item2);
            if (kit == null || !Special(kit, from.Item1, from.Item2)) return;
            foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                for (int d = 1; d < 8; d++)
                {
                    int x = from.Item1 + dx * d, y = from.Item2 + dy * d;
                    if (!After(x, y) || !Before(x, y) || KitAt(x, y) != kit || !Special(kit, x, y)) break;
                    if (CornerOf(Arms(After, x, y)) < 0) Put(kit, x, y, true);
                }
        }
    }
}
