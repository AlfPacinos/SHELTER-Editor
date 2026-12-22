using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Merging with adobe walls. Their narrow front pieces stand one row further out and their corners cover several hexes, so the
    /// wall line is worked out first, and the pieces round every new corner are set together.
    /// </summary>
    public sealed partial class BuildingMerge
    {
        /// <summary>A corner of adobe: the place of its piece, and the hexes round it that only get a hidden wall.</summary>
        private sealed class Bend
        {
            public (int x, int y) Piece;
            public (int x, int y)[] Hidden;
            public Bend(int x, int y, params (int, int)[] hidden) { Piece = (x, y); Hidden = hidden; }
        }

        /// <summary>In the order of <see cref="BuildingKit.Corners"/>: corners that point out of the house, then those that point into it.</summary>
        private static readonly Bend[] Outer = { new Bend(0, 1, (0, 0), (0, 2)), new Bend(0, 0, (-1, 0)), new Bend(0, 0), new Bend(-1, 1, (0, 0), (0, -1), (-1, 0), (-2, 0)) };
        private static readonly Bend[] Into = { new Bend(0, 0, (0, 1)), new Bend(-1, 1, (0, 0), (-1, 0), (0, 1), (0, 2)), new Bend(0, 0, (0, -1)), new Bend(0, 0) };
        /// <summary>From a corner to the hex between its two walls.</summary>
        private static readonly (int x, int y)[] Between = { (1, 1), (-1, 1), (1, -1), (-1, -1) };

        private readonly List<BuildingKit> kits;
        /// <summary>The wall line: where walls stand, without tents, and with the stepped pieces of adobe moved back onto it.</summary>
        private readonly HashSet<(int, int)> line = new HashSet<(int, int)>();
        private readonly HashSet<(int, int)> adobe = new HashSet<(int, int)>();
        private readonly HashSet<(int, int)> drawn = new HashSet<(int, int)>();
        /// <summary>An adobe wall takes part in this merge.</summary>
        private bool stepped;

        private static string CornerArt(BuildingKit k, int corner, bool outer) { return outer ? k.Corners[corner] : k.InnerCorners?[corner]; }

        private void ReadLine()
        {
            List<BuildingKit> rounded = kits.Where(k => k.Adobe).ToList();
            foreach (var w in walls.At)
            {
                var (x, y) = w.Key;
                if (w.Value.All(tentPieces.Contains)) continue;
                BuildingKit k = rounded.FirstOrDefault(a => w.Value.Any(o => a.Owns(o.Pid)));
                if (k == null) { line.Add(w.Key); continue; }
                var on = (x & 1) == 0 && (y & 1) == 0 ? (x, y - 1) : (x, y);
                line.Add(on);
                adobe.Add(on);
                // Some maps of the game leave out the hidden walls round a corner.
                for (int c = 0; c < 4; c++)
                    foreach (bool outer in new[] { true, false })
                    {
                        string art = CornerArt(k, c, outer);
                        if (art == null || !k.Protos.TryGetValue(art, out ProtoInfo p) || w.Value.All(o => o.Pid != p.Pid)) continue;
                        Bend b = (outer ? Outer : Into)[c];
                        foreach (var (hx, hy) in b.Hidden) line.Add((x - b.Piece.x + hx, y - b.Piece.y + hy));
                    }
            }
        }

        /// <summary>A piece that belongs to a hex of the wall line, also when it stands one row further out.</summary>
        private bool Any(int x, int y, Func<int, bool> pid) { return walls.Any(x, y, pid) || (Steps(x, y) && walls.Any(x, y + 1, pid)); }
        private bool Steps(int x, int y) { return (x & 1) == 0 && (y & 1) == 1 && walls.Any(x, y + 1, p => kits.Any(k => k.Adobe && k.Owns(p))); }

        /// <summary>The style of a wall hex. A hidden wall belongs to the walls beside it.</summary>
        private BuildingKit KitNear(int x, int y)
        {
            BuildingKit k = KitAt(x, y);
            for (int d = 1; d <= 2 && k == null; d++)
                foreach (var (dx, dy) in new[] { (d, 0), (-d, 0), (0, d), (0, -d) })
                    if (k == null && Before(x + dx, y + dy)) k = KitAt(x + dx, y + dy);
            return k;
        }

        private bool Room(int x, int y) { return inside.Contains((x, y)) || otherRooms.Contains((x, y)); }

        /// <summary>Straight wall of adobe. In front the narrow piece goes one row out, with a hidden wall in its place.</summary>
        private void Straight(BuildingKit k, int x, int y, Action<int, int, string> put)
        {
            int arms = Arms(After, x, y);
            // A wall that two houses share keeps the face it had.
            bool old = beside && Before(x, y);
            bool In(int ax, int ay) { return Room(ax, ay) && !(old && newInside.Contains((ax, ay))); }
            if ((arms & 3) == 3 || ((arms & 12) != 12 && (arms & 3) != 0))
            {
                bool back = In(x, y + 1) || In(x - 1, y + 1) || In(x + 1, y + 1);
                if (back) { put(x, y, k.WallAt(BuildingKit.Back, x, X0)); return; }
                bool narrow = (x & 1) == 0;
                if (narrow) put(x, y, "");
                put(x, narrow ? y + 1 : y, k.WallAt(BuildingKit.Front, x, X0));
                return;
            }
            int side = In(x + 1, y) || In(x + 1, y - 1) || In(x + 1, y + 1) ? BuildingKit.Left : BuildingKit.Right;
            put(x, y, k.WallAt(side, y - Y0, StartOf(k, side)));
        }

        private int PutAlone(BuildingKit kit, int x, int y, string name)
        {
            int tile = BuildingGeometry.Tile(x, y);
            if (!BuildingGeometry.Inside(x, y)) return 0;
            BuildingTemplate.ClearCells(map, elevation, new[] { tile }, db);
            return new BuildingTemplate { Kit = kit }.PlaceWall(map, elevation, db, name, tile);
        }

        /// <summary>Draws every wall hex that is new or meets other walls than before, and sets the pieces round adobe corners.</summary>
        private void DrawStepped(BuildingEdit result, List<(int, int)> cut, IEnumerable<(int, int)> at)
        {
            var changed = new Dictionary<(int, int), BuildingKit>();
            foreach (var c in at.Distinct())
            {
                var (x, y) = c;
                bool was = Before(x, y);
                if (!After(x, y) || !BuildingGeometry.Inside(x, y) || (was && Arms(Before, x, y) == Arms(After, x, y))) continue;
                BuildingKit k = (!was || CornerOf(Arms(After, x, y)) >= 0 ? style.Kit : null) ?? KitNear(x, y) ?? style.Kit;
                if (k == null) continue;
                changed[c] = k;
                if (was) cut.Add(c);
            }
            // The corners cover up to three hexes, so the adobe beside a changed hex is set again.
            var redraw = new Dictionary<(int, int), BuildingKit>(changed);
            foreach (var (x, y) in changed.Keys)
                foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    for (int d = 1; d <= 3; d++)
                    {
                        var n = (x + dx * d, y + dy * d);
                        if (!After(n.Item1, n.Item2)) break;
                        if (redraw.ContainsKey(n)) continue;
                        BuildingKit k = KitNear(n.Item1, n.Item2);
                        if (k != null && k.Adobe && !Special(k, n.Item1, n.Item2)) redraw[n] = k;
                    }

            var plan = new Dictionary<(int, int), (BuildingKit kit, string name)>();
            foreach (var r in redraw)
            {
                var (x, y) = r.Key;
                BuildingKit k = r.Value;
                if (k.Adobe) Straight(k, x, y, (px, py, name) => plan[(px, py)] = (k, name));
                else plan[r.Key] = (k, PieceAt(k, x, y, false));
            }
            foreach (var c in line.Concat(ring).Distinct().Where(c => After(c.Item1, c.Item2)).ToList())
            {
                var (x, y) = c;
                int corner = CornerOf(Arms(After, x, y));
                if (corner < 0) continue;
                bool outer = Room(x + Between[corner].x, y + Between[corner].y);
                Bend b = (outer ? Outer : Into)[corner];
                if (!redraw.TryGetValue(c, out BuildingKit k))
                {
                    if (!plan.ContainsKey((x + b.Piece.x, y + b.Piece.y)) && !b.Hidden.Any(h => plan.ContainsKey((x + h.x, y + h.y)))) continue;
                    k = KitNear(x, y);
                }
                string art = k == null || !k.Adobe ? null : CornerArt(k, corner, outer);
                if (art == null || !k.Protos.ContainsKey(art)) continue;
                void Set(int px, int py, string name)
                {
                    plan[(px, py)] = (k, name);
                    if (Before(px, py)) cut.Add((px, py));
                }
                foreach (var (hx, hy) in b.Hidden) if (After(x + hx, y + hy)) Set(x + hx, y + hy, "");
                Set(x + b.Piece.x, y + b.Piece.y, art);
            }

            ClearLine(redraw.Keys.Concat(plan.Keys.Where(c => Before(c.Item1, c.Item2))));
            foreach (var p in plan)
            {
                drawn.Add(p.Key);
                result.Objects += PutAlone(p.Value.kit, p.Key.Item1, p.Key.Item2, p.Value.name);
            }
            foreach (var c in changed) if (!c.Value.Adobe) FixNeighbours(c.Value, c.Key.Item1, c.Key.Item2);
        }

        /// <summary>Takes away walls of the line, with the pieces that stand one row further out.</summary>
        private void ClearLine(IEnumerable<(int, int)> cells)
        {
            var tiles = new HashSet<int>();
            foreach (var (x, y) in cells)
            {
                if (BuildingGeometry.Inside(x, y)) tiles.Add(BuildingGeometry.Tile(x, y));
                if (Steps(x, y)) tiles.Add(BuildingGeometry.Tile(x, y + 1));
            }
            BuildingTemplate.ClearCells(map, elevation, tiles, db);
        }
    }
}
