using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Caves with one unbroken cliff round the floor: the outline of the plan, drawn with the wall pieces in the order the originals use.</summary>
    public static partial class CaveGenerator
    {
        private const int HW = MapConstants.HexWidth;

        /// <summary>The hexes the player will walk on: the plan with round corners and uneven sides.</summary>
        internal static HashSet<int> NaturalFloor(CavePlan plan, Random random)
        {
            const int R = 3, Cell = 11, Edge = 6;
            var sum = new int[HW + 1, HW + 1];
            for (int y = 0; y < HW; y++)
                for (int x = 0; x < HW; x++)
                    sum[x + 1, y + 1] = sum[x, y + 1] + sum[x + 1, y] - sum[x, y] + (plan.Cells[BuildingGeometry.SquareOf(x, y)] != CavePlan.Rock ? 1 : 0);
            var knots = new double[HW / Cell + 2, HW / Cell + 2];
            for (int y = 0; y < knots.GetLength(1); y++) for (int x = 0; x < knots.GetLength(0); x++) knots[x, y] = random.NextDouble() - 0.5;
            var inside = new HashSet<int>();
            for (int y = Edge; y < HW - Edge; y++)
                for (int x = Edge; x < HW - Edge; x++)
                {
                    int n = sum[x + R + 1, y + R + 1] - sum[x - R, y + R + 1] - sum[x + R + 1, y - R] + sum[x - R, y - R];
                    double fx = x % Cell / (double)Cell, fy = y % Cell / (double)Cell;
                    double noise = (knots[x / Cell, y / Cell] * (1 - fx) + knots[x / Cell + 1, y / Cell] * fx) * (1 - fy) + (knots[x / Cell, y / Cell + 1] * (1 - fx) + knots[x / Cell + 1, y / Cell + 1] * fx) * fy;
                    if (n / 49.0 + noise * 0.9 > 0.5) inside.Add(BuildingGeometry.Tile(x, y));
                }
            return inside;
        }

        private static IEnumerable<HashSet<int>> Pieces(HashSet<int> hexes)
        {
            var left = new HashSet<int>(hexes);
            while (left.Count > 0)
            {
                var piece = new HashSet<int>();
                var queue = new Queue<int>();
                int first = left.First();
                left.Remove(first); piece.Add(first); queue.Enqueue(first);
                while (queue.Count > 0) foreach (int n in HexLattice.Ring1(queue.Dequeue())) if (left.Remove(n)) { piece.Add(n); queue.Enqueue(n); }
                yield return piece;
            }
        }

        /// <summary>Small pockets, of rock in the floor or of floor in the rock, have no room for a cliff round them: they go.</summary>
        private static void DropSmallPockets(HashSet<int> inside)
        {
            foreach (var p in Pieces(inside).Where(p => p.Count < 60).ToList()) inside.ExceptWith(p);
            var rock = new HashSet<int>(Enumerable.Range(0, MapConstants.HexCount).Where(h => !inside.Contains(h)));
            foreach (var p in Pieces(rock).Where(p => p.Count < 90).ToList()) inside.UnionWith(p);
        }

        /// <summary>The hexes from one to another in a straight line, both ends left out.</summary>
        internal static IEnumerable<int> Between(int a, int b)
        {
            MapScenePainter.HexCenter(b, out float bx, out float by);
            for (int guard = 0; a != b && guard < 20; guard++)
            {
                a = HexLattice.Ring1(a).OrderBy(n => { MapScenePainter.HexCenter(n, out float x, out float y); return (x - bx) * (x - bx) + (y - by) * (y - by) * 1.78f; }).First();
                if (a != b) yield return a;
            }
        }

        private static string DrawCliffs(FalloutMap map, int elevation, ProtoDatabase db, Kit kit, HashSet<int> inside, Random random, out HashSet<int> floor, out HashSet<int> cliff, List<CaveLine.Step> rows, List<MapObject> boulders)
        {
            int drawn = 0, failed = 0, pieces = 0;
            cliff = new HashSet<int>();
            var hidden = new HashSet<int>();
            var rocks = new List<(MapObject rock, int tile)>();
            foreach (List<int> loop in CaveLine.Outlines(inside))
            {
                List<CaveLine.Step> row = null;
                // A cave with few joins of its own needs a wider search: later goes keep dearer pieces too.
                for (int go = 0; go < 9 && row == null; go++) row = kit.Line.Draw(loop, 2 + go % 3, random, 16f * (1 + go / 3 * 2));
                if (row == null) { failed++; hidden.UnionWith(loop); continue; }
                drawn++;
                rows.AddRange(row);
                rocks.AddRange(kit.Line.RocksAlong(row, kit.Own, random));
                for (int i = 0; i < row.Count; i++)
                {
                    if (cliff.Add(row[i].Tile)) { PlaceAt(map, elevation, kit.Line.Pieces[row[i].Kind], row[i].Tile); pieces++; }
                    hidden.UnionWith(Between(row[i].Tile, row[(i + 1) % row.Count].Tile));
                }
            }
            hidden.ExceptWith(cliff);
            var wall = new HashSet<int>(cliff.Concat(hidden));
            if (kit.Line.Hidden != null) foreach (int h in hidden) PlaceAt(map, elevation, kit.Line.Hidden, h);
            // What the line closes in: from the middle of the wanted floor up to the cliffs.
            floor = new HashSet<int>();
            foreach (var p in Pieces(new HashSet<int>(inside.Where(h => !wall.Contains(h)))))
            {
                if (p.Count < 30) continue;
                var queue = new Queue<int>(p);
                floor.UnionWith(p);
                while (queue.Count > 0 && floor.Count < 30000) foreach (int n in HexLattice.Ring1(queue.Dequeue())) if (!wall.Contains(n) && floor.Add(n)) queue.Enqueue(n);
            }
            cliff = wall;
            // Rocks only where there is floor for them, and never so that they close a way.
            foreach (var r in rocks) if (floor.Contains(r.tile) && !BehindCliff(r.tile, wall)) boulders.Add(PlaceAt(map, elevation, r.rock, r.tile));
            return drawn + (drawn == 1 ? " cliff line of " : " cliff lines of ") + pieces + " pieces" + (failed > 0 ? ", " + failed + " could not be drawn" : "");
        }

        /// <summary>A cliff stands right in front of the hex: it hides a rock there, but for a bit that shows below the cliff.</summary>
        private static bool BehindCliff(int hex, HashSet<int> wall)
        {
            MapScenePainter.HexCenter(hex, out float x, out float y);
            return HexLattice.Ring1(hex).SelectMany(HexLattice.Ring1).Where(wall.Contains).Any(w =>
            {
                MapScenePainter.HexCenter(w, out float wx, out float wy);
                return Math.Abs(wx - x) <= 16f && wy > y;
            });
        }

        /// <summary>The squares that get cave floor: beside a cliff as in the originals, and everywhere further in.</summary>
        private static List<int> FloorSquares(Kit kit, HashSet<int> floor, List<CaveLine.Step> rows)
        {
            Dictionary<int, bool> beside = kit.Line.Ground(rows);
            var line = new HashSet<int>(rows.Select(r => CaveBrush.SquareOf(r.Tile)));
            bool Near(int s)
            {
                for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) if (s % 100 + dx >= 0 && s % 100 + dx < 100 && line.Contains(s + dy * 100 + dx)) return true;
                return false;
            }
            var squares = new HashSet<int>(floor.Select(CaveBrush.SquareOf).Where(s => !Near(s)));
            foreach (var b in beside.Where(b => b.Value && Near(b.Key))) squares.Add(b.Key);
            // Floor the player walks on is never rock top, unless the cliffs hide it.
            squares.UnionWith(floor.GroupBy(CaveBrush.SquareOf).Where(g => g.Count() == 4).Select(g => g.Key));
            squares.ExceptWith(Slivers(kit, squares, rows));
            return squares.ToList();
        }

        private static MapObject PlaceAt(FalloutMap map, int elevation, MapObject o, int tile)
        {
            MapObject copy = o.Clone();
            copy.Tile = tile;
            copy.Elevation = elevation;
            copy.Id = map.AllocateObjectId();
            copy.Sid = -1;
            copy.ScriptIndex = -1;
            map.Objects[elevation].Add(copy);
            return copy;
        }
    }
}
