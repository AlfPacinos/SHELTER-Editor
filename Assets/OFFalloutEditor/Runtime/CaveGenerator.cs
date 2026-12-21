using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Builds a cave from a CavePlan with the squares of one original cave style. The plan is read in cells of 2 x 2
    /// squares. Each cell copies an original cell whose surroundings (5 x 5 cells) look most like the plan there, and
    /// cells go on along the same original cave where they can, so cliffs stay whole. Outside the cave is darkness.
    /// </summary>
    public static class CaveGenerator
    {
        internal sealed class Cell
        {
            public int Source, Ox, Oy, Mask, Open;
        }

        /// <summary>The cells of one cave style, ready for Generate.</summary>
        public sealed class Kit
        {
            public CaveBrush.Style Style;
            internal readonly List<Cell> OpenCells = new List<Cell>(), RockCells = new List<Cell>();
            internal readonly Dictionary<(int, int, int), Cell> At = new Dictionary<(int, int, int), Cell>();
            public int OpenCellCount { get { return OpenCells.Count; } }
            public int RockCellCount { get { return RockCells.Count; } }
        }

        private const int Center = 1 << 12;
        private static readonly int Ring1, Ring2;

        static CaveGenerator()
        {
            for (int dy = -2; dy <= 2; dy++)
                for (int dx = -2; dx <= 2; dx++)
                {
                    int bit = 1 << ((dy + 2) * 5 + dx + 2), r = Math.Max(Math.Abs(dx), Math.Abs(dy));
                    if (r == 1) Ring1 |= bit;
                    if (r == 2) Ring2 |= bit;
                }
        }

        public static Kit Prepare(CaveBrush.Style style)
        {
            var kit = new Kit { Style = style };
            foreach (var source in style.Samples.GroupBy(s => s.Source))
            {
                var open = new HashSet<int>(source.Where(s => (s.Key & 256) == 0).Select(s => s.Square));
                var sampled = new HashSet<int>(source.Select(s => s.Square));
                Func<int, int, int> openCount = (x, y) => (open.Contains(y * 100 + x) ? 1 : 0) + (open.Contains(y * 100 + x + 1) ? 1 : 0)
                    + (open.Contains((y + 1) * 100 + x) ? 1 : 0) + (open.Contains((y + 1) * 100 + x + 1) ? 1 : 0);
                var origins = new HashSet<(int, int)>();
                foreach (int sq in sampled)
                    for (int j = 0; j <= 1; j++)
                        for (int i = 0; i <= 1; i++) origins.Add((sq % 100 - i, sq / 100 - j));
                foreach (var (ox, oy) in origins)
                {
                    if (ox < 0 || oy < 0 || ox > 98 || oy > 98) continue;
                    var cell = new Cell { Source = source.Key, Ox = ox, Oy = oy, Open = openCount(ox, oy) };
                    for (int dy = -2; dy <= 2; dy++)
                        for (int dx = -2; dx <= 2; dx++)
                            if (openCount(ox + 2 * dx, oy + 2 * dy) >= 2) cell.Mask |= 1 << ((dy + 2) * 5 + dx + 2);
                    kit.At[(cell.Source, ox, oy)] = cell;
                    ((cell.Mask & Center) != 0 ? kit.OpenCells : kit.RockCells).Add(cell);
                }
            }
            return kit;
        }

        private static int Bits(int v) { int c = 0; while (v != 0) { c++; v &= v - 1; } return c; }

        /// <summary>Rebuilds the planned area of an elevation as a cave. Returns a short report; start gets the player start hex.</summary>
        public static string Generate(FalloutMap map, int elevation, ProtoDatabase db, Kit kit, CavePlan plan, int seed, out int start)
        {
            start = -1;
            map.EnsureElevation(elevation);
            var random = new Random(seed);
            int Mask(int cx, int cy)
            {
                int m = 0;
                for (int dy = -2; dy <= 2; dy++)
                    for (int dx = -2; dx <= 2; dx++)
                        if (plan.IsOpen(cx + dx, cy + dy)) m |= 1 << ((dy + 2) * 5 + dx + 2);
                return m;
            }
            // The area that changes: every cell within 2 of the planned cave.
            var region = new List<(int, int)>();
            for (int cy = 0; cy < CavePlan.Size; cy++)
                for (int cx = 0; cx < CavePlan.Size; cx++)
                    if (Mask(cx, cy) != 0) region.Add((cx, cy));
            var squares = new HashSet<int>(region.SelectMany(c => SquaresOf(c.Item1, c.Item2)));
            var hexes = new HashSet<int>(squares.SelectMany(CaveBrush.HexesOfSquare));
            foreach (MapObject gone in map.Objects[elevation].Where(o => hexes.Contains(o.Tile) && (CaveBrush.Removable(db, o) || PidUtil.IsExitGrid(o.Pid))).ToList()) map.RemoveObject(gone);

            var chosen = new Dictionary<(int, int), Cell>();
            var openSquares = new HashSet<int>();
            int walls = 0, followed = 0;
            int[] rockTiles = kit.Style.Samples.Where(s => s.Key == 511).Select(s => s.Floor).Distinct().ToArray();
            foreach (var (cx, cy) in region)
            {
                int mask = Mask(cx, cy);
                List<Cell> pool = (mask & Center) != 0 ? kit.OpenCells : kit.RockCells;
                // Original cells the neighbours already placed would go on with.
                var natural = new List<Cell>();
                foreach (var (dx, dy) in new[] { (-1, 0), (-1, -1), (0, -1), (1, -1) })
                    if (chosen.TryGetValue((cx + dx, cy + dy), out Cell n) && kit.At.TryGetValue((n.Source, n.Ox - 2 * dx, n.Oy - 2 * dy), out Cell go)) natural.Add(go);
                Cell best = null;
                double bestScore = double.MaxValue;
                foreach (Cell c in pool)
                {
                    int diff = c.Mask ^ mask;
                    double score = 3 * Bits(diff & Ring1) + Bits(diff & Ring2) + Math.Abs(((mask & Center) != 0 ? 4 : 0) - c.Open) * 0.5
                        - 9 * natural.Count(n => n == c) + random.NextDouble() * 0.5;
                    if (score < bestScore) { bestScore = score; best = c; }
                }
                if (best == null) continue;
                chosen[(cx, cy)] = best;
                if (natural.Contains(best)) followed++;
                walls += Copy(map, elevation, db, kit.Style, best, cx, cy, openSquares, rockTiles, random);
            }
            AddBlockers(map, elevation, db, hexes, openSquares);
            int grids = AddExits(map, elevation, db, plan);
            start = FindStart(map, elevation, db, plan, openSquares);
            if (start >= 0) { map.EnteringTile = start; map.EnteringElevation = elevation; }
            return "Generated a cave in the style of " + kit.Style.Label + ": " + openSquares.Count + " walkable squares, " + walls + " cave wall pieces, " + grids + " exit grids; " + (region.Count == 0 ? 0 : followed * 100 / region.Count) + "% of cells go on along the original cave.";
        }

        private static IEnumerable<int> SquaresOf(int cx, int cy)
        {
            for (int j = 0; j <= 1; j++)
                for (int i = 0; i <= 1; i++) yield return (2 * cy + j) * 100 + 2 * cx + i;
        }

        /// <summary>Copies one original cell (4 squares: floor and objects) onto plan cell cx, cy. Squares the original has no sample for stay dark.</summary>
        private static int Copy(FalloutMap map, int elevation, ProtoDatabase db, CaveBrush.Style style, Cell cell, int cx, int cy, HashSet<int> openSquares, int[] rockTiles, Random random)
        {
            int walls = 0;
            for (int j = 0; j <= 1; j++)
                for (int i = 0; i <= 1; i++)
                {
                    int tx = 2 * cx + i, ty = 2 * cy + j, target = ty * 100 + tx;
                    map.Tiles[elevation][target] = ((uint)MapConstants.NoTile << 16) | (uint)MapConstants.NoTile;
                    // Deep rock the original has no sample for gets the style's plain rock top, so there are no holes.
                    if (!style.At.TryGetValue((cell.Source, (cell.Oy + j) * 100 + cell.Ox + i), out int idx))
                    {
                        if (rockTiles.Length > 0) map.SetTileArtId(elevation, target, false, rockTiles[random.Next(rockTiles.Length)], 0, true);
                        continue;
                    }
                    CaveBrush.SquareSample pick = style.Samples[idx];
                    map.SetTileArtId(elevation, target, false, pick.Floor, 0, true);
                    if ((pick.Key & 256) == 0) openSquares.Add(target);
                    int bx = pick.Square % 100, by = pick.Square / 100;
                    foreach (MapObject o in pick.Objects)
                    {
                        MapObject copy = o.Clone();
                        copy.Tile = (2 * ty + o.Tile / 200 - 2 * by) * 200 + 2 * tx + o.Tile % 200 - 2 * bx;
                        copy.Elevation = elevation;
                        copy.Id = map.AllocateObjectId();
                        copy.Sid = -1;
                        copy.ScriptIndex = -1;
                        map.Objects[elevation].Add(copy);
                        if (copy.ObjectType == ObjectType.Wall && !BuildingTemplate.IsBlocker(db, copy.Pid)) walls++;
                    }
                }
            return walls;
        }

        /// <summary>Rock hexes beside walkable ones always block, so nobody walks into the rock.</summary>
        private static void AddBlockers(FalloutMap map, int elevation, ProtoDatabase db, HashSet<int> hexes, HashSet<int> open)
        {
            ProtoInfo blocker = WallBlockers.FindBlockerProto(db);
            if (blocker == null) return;
            var taken = new HashSet<int>(map.Objects[elevation].Where(o => o.ObjectType == ObjectType.Wall || BuildingTemplate.IsBlocker(db, o.Pid)).Select(o => o.Tile));
            foreach (int t in hexes.Where(t => !open.Contains(CaveBrush.SquareOf(t)) && !taken.Contains(t) && HexLattice.Ring1(t).Any(n => open.Contains(CaveBrush.SquareOf(n)))))
                map.Objects[elevation].Add(MapObjectFactory.CreateFromProto(map, blocker, t, elevation, 0, false));
        }

        /// <summary>Exit grids to the world map on every hex of the Exit cells.</summary>
        private static int AddExits(FalloutMap map, int elevation, ProtoDatabase db, CavePlan plan)
        {
            if (!db.TryGet(MapConstants.ExitGridFirstPid, out ProtoInfo grid)) return 0;
            int placed = 0;
            for (int cy = 0; cy < CavePlan.Size; cy++)
                for (int cx = 0; cx < CavePlan.Size; cx++)
                {
                    if (plan.Get(cx, cy) != CavePlan.Exit) continue;
                    foreach (int t in SquaresOf(cx, cy).SelectMany(CaveBrush.HexesOfSquare))
                    {
                        MapObject o = MapObjectFactory.CreateFromProto(map, grid, t, elevation, 0, false);
                        if (o.Data.Length >= 5) { o.Data[1] = -2; o.Data[2] = 0; o.Data[3] = 0; o.Data[4] = 0; }
                        map.Objects[elevation].Add(o);
                        placed++;
                    }
                }
            return placed;
        }

        /// <summary>A free walkable hex on a floor cell next to an exit, else any free walkable hex.</summary>
        private static int FindStart(FalloutMap map, int elevation, ProtoDatabase db, CavePlan plan, HashSet<int> open)
        {
            var busy = new HashSet<int>(map.Objects[elevation].Where(o => o.Tile >= 0 && (o.ObjectType == ObjectType.Wall || BuildingTemplate.IsBlocker(db, o.Pid) || PidUtil.IsExitGrid(o.Pid) || o.ObjectType == ObjectType.Scenery)).Select(o => o.Tile));
            var exits = new HashSet<int>(map.Objects[elevation].Where(o => o.Tile >= 0 && PidUtil.IsExitGrid(o.Pid)).Select(o => o.Tile));
            // Not on an exit grid, and not right beside one, so the player does not leave at once.
            Func<int, bool> free = t => open.Contains(CaveBrush.SquareOf(t)) && !busy.Contains(t) && HexLattice.Ring1(t).All(n => !exits.Contains(n));
            for (int cy = 0; cy < CavePlan.Size; cy++)
                for (int cx = 0; cx < CavePlan.Size; cx++)
                {
                    if (plan.Get(cx, cy) != CavePlan.Floor) continue;
                    if (plan.Get(cx - 1, cy) != CavePlan.Exit && plan.Get(cx + 1, cy) != CavePlan.Exit && plan.Get(cx, cy - 1) != CavePlan.Exit && plan.Get(cx, cy + 1) != CavePlan.Exit) continue;
                    foreach (int t in SquaresOf(cx, cy).SelectMany(CaveBrush.HexesOfSquare)) if (free(t)) return t;
                }
            foreach (int s in open) foreach (int t in CaveBrush.HexesOfSquare(s)) if (!busy.Contains(t)) return t;
            return -1;
        }
    }
}
