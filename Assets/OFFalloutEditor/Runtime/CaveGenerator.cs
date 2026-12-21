using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Builds a cave from a CavePlan (one cell per floor square) with the squares of one original cave style. Each square
    /// copies an original square whose surroundings (7 x 7 squares) look most like the plan there, and squares go on along
    /// the same original cave where they can, so cliffs stay whole. The whole elevation becomes rock; only the planned
    /// floor is open. Exits get a real cave mouth when one opens the same way.
    /// </summary>
    public static partial class CaveGenerator
    {
        internal sealed class Cell
        {
            public int Source, Square, Sample, Key;
            public ulong Mask;
        }

        /// <summary>The squares of one cave style, ready for Generate.</summary>
        public sealed class Kit
        {
            public CaveBrush.Style Style;
            internal readonly List<Cell> OpenCells = new List<Cell>(), RockCells = new List<Cell>();
            internal readonly Dictionary<int, List<Cell>> ByKey = new Dictionary<int, List<Cell>>();
            internal readonly Dictionary<(int, int), Cell> At = new Dictionary<(int, int), Cell>();
            internal int[] RockTiles = new int[0];
            public int OpenCellCount { get { return OpenCells.Count; } }
            public int RockCellCount { get { return RockCells.Count; } }
        }

        private const int R = 3;
        private static readonly ulong Center = Bit(0, 0), Ring1, Ring2, Ring3;
        private static ulong Bit(int dx, int dy) { return 1UL << ((dy + R) * 7 + dx + R); }

        static CaveGenerator()
        {
            for (int dy = -R; dy <= R; dy++)
                for (int dx = -R; dx <= R; dx++)
                {
                    int r = Math.Max(Math.Abs(dx), Math.Abs(dy));
                    if (r == 1) Ring1 |= Bit(dx, dy);
                    if (r == 2) Ring2 |= Bit(dx, dy);
                    if (r == 3) Ring3 |= Bit(dx, dy);
                }
        }

        /// <summary>The 3 x 3 pattern of a mask: the squares that must match before anything else.</summary>
        private static int Key3(ulong mask)
        {
            int k = 0, i = 0;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++, i++)
                    if ((mask & Bit(dx, dy)) != 0) k |= 1 << i;
            return k;
        }

        public static Kit Prepare(CaveBrush.Style style)
        {
            var kit = new Kit { Style = style };
            kit.RockTiles = style.Samples.Where(s => s.Key == 511).Select(s => s.Floor).Distinct().ToArray();
            foreach (var source in style.Samples.Select((s, i) => (s, i)).GroupBy(p => p.s.Source))
            {
                var open = new HashSet<int>(source.Where(p => (p.s.Key & 256) == 0).Select(p => p.s.Square));
                foreach (var (s, i) in source)
                {
                    var cell = new Cell { Source = s.Source, Square = s.Square, Sample = i };
                    int x = s.Square % 100, y = s.Square / 100;
                    for (int dy = -R; dy <= R; dy++)
                        for (int dx = -R; dx <= R; dx++)
                            if (x + dx >= 0 && x + dx < 100 && open.Contains((y + dy) * 100 + x + dx)) cell.Mask |= Bit(dx, dy);
                    cell.Key = Key3(cell.Mask);
                    kit.At[(cell.Source, cell.Square)] = cell;
                    ((cell.Mask & Center) != 0 ? kit.OpenCells : kit.RockCells).Add(cell);
                    if (!kit.ByKey.TryGetValue(cell.Key, out var list)) kit.ByKey[cell.Key] = list = new List<Cell>();
                    list.Add(cell);
                }
            }
            return kit;
        }

        private static int Bits(ulong v)
        {
            v -= (v >> 1) & 0x5555555555555555UL;
            v = (v & 0x3333333333333333UL) + ((v >> 2) & 0x3333333333333333UL);
            return (int)((((v + (v >> 4)) & 0x0F0F0F0F0F0F0F0FUL) * 0x0101010101010101UL) >> 56);
        }

        /// <summary>Rebuilds the elevation as a cave. Returns a short report; start gets the player start hex.</summary>
        public static string Generate(FalloutMap map, int elevation, ProtoDatabase db, Kit kit, CavePlan plan, int seed, IList<CaveMouth> mouths, out int start)
        {
            map.EnsureElevation(elevation);
            var random = new Random(seed);
            ulong Mask(int x, int y)
            {
                ulong m = 0;
                for (int dy = -R; dy <= R; dy++)
                    for (int dx = -R; dx <= R; dx++)
                        if (plan.IsOpen(x + dx, y + dy)) m |= Bit(dx, dy);
                return m;
            }
            // The whole elevation is redone: walls, rocks, blockers and exit grids go; critters, items and scripted objects stay.
            foreach (MapObject gone in map.Objects[elevation].Where(o => o.Tile >= 0 && (CaveBrush.Removable(db, o) || PidUtil.IsExitGrid(o.Pid))).ToList()) map.RemoveObject(gone);

            var chosen = new Dictionary<int, Cell>();
            var openSquares = new HashSet<int>();
            int walls = 0, followed = 0, region = 0;
            for (int y = 0; y < 100; y++)
                for (int x = 0; x < 100; x++)
                {
                    int target = y * 100 + x;
                    ulong mask = Mask(x, y);
                    if (mask == 0) { FillRock(map, elevation, kit, target, random); continue; }
                    region++;
                    Cell best = Choose(kit, mask, x, y, chosen, random, out bool natural);
                    if (best == null) { FillRock(map, elevation, kit, target, random); continue; }
                    if (natural) followed++;
                    chosen[target] = best;
                    walls += CopySquare(map, elevation, db, kit.Style.Samples[best.Sample], target, openSquares);
                }
            int mouthCount = AddMouths(map, elevation, db, plan, mouths, random, openSquares, out int grids);
            AddBlockers(map, elevation, db, openSquares);
            start = FindStart(map, elevation, db, openSquares);
            if (start >= 0) { map.EnteringTile = start; map.EnteringElevation = elevation; }
            return "Generated a cave in the style of " + kit.Style.Label + ": " + openSquares.Count + " walkable squares, " + walls + " cave wall pieces, "
                + mouthCount + " cave mouth(s), " + grids + " exit grids; " + (region == 0 ? 0 : followed * 100 / region) + "% of squares go on along the original cave.";
        }

        /// <summary>An original square for this one: the best match of the 7 x 7 surroundings, going on along the original cave of the neighbours when it can.</summary>
        private static Cell Choose(Kit kit, ulong mask, int x, int y, Dictionary<int, Cell> chosen, Random random, out bool natural)
        {
            var go = new List<Cell>();
            foreach (var (dx, dy) in new[] { (-1, 0), (-1, -1), (0, -1), (1, -1) })
            {
                if (x + dx < 0 || x + dx >= 100 || y + dy < 0) continue;
                if (chosen.TryGetValue((y + dy) * 100 + x + dx, out Cell n) && kit.At.TryGetValue((n.Source, n.Square - dy * 100 - dx), out Cell c)) go.Add(c);
            }
            bool open = (mask & Center) != 0;
            IEnumerable<Cell> pool = kit.ByKey.TryGetValue(Key3(mask), out var keyed) && keyed.Count >= 6 ? keyed : (open ? kit.OpenCells : kit.RockCells);
            Cell best = null;
            double bestScore = double.MaxValue;
            foreach (Cell c in pool.Concat(go))
            {
                if (((c.Mask & Center) != 0) != open) continue;
                ulong diff = c.Mask ^ mask;
                double score = 4 * Bits(diff & Ring1) + 2 * Bits(diff & Ring2) + Bits(diff & Ring3) - 7 * go.Count(n => n == c) + random.NextDouble() * 0.5;
                if (score < bestScore) { bestScore = score; best = c; }
            }
            natural = best != null && go.Contains(best);
            return best;
        }

        private static void FillRock(FalloutMap map, int elevation, Kit kit, int square, Random random)
        {
            int tile = kit.RockTiles.Length > 0 ? kit.RockTiles[random.Next(kit.RockTiles.Length)] : MapConstants.NoTile;
            map.Tiles[elevation][square] = ((uint)MapConstants.NoTile << 16) | (uint)tile;
        }

        /// <summary>Copies one original square (floor and objects) onto a square of the map.</summary>
        private static int CopySquare(FalloutMap map, int elevation, ProtoDatabase db, CaveBrush.SquareSample pick, int target, HashSet<int> openSquares)
        {
            map.Tiles[elevation][target] = ((uint)MapConstants.NoTile << 16) | (uint)pick.Floor;
            if ((pick.Key & 256) == 0) openSquares.Add(target);
            int bx = pick.Square % 100, by = pick.Square / 100, tx = target % 100, ty = target / 100, walls = 0;
            foreach (MapObject o in pick.Objects)
            {
                MapObject copy = Place(map, elevation, o, (o.Tile / 200 - 2 * by) * 200 + o.Tile % 200 - 2 * bx, tx, ty);
                if (copy.ObjectType == ObjectType.Wall && !BuildingTemplate.IsBlocker(db, copy.Pid)) walls++;
            }
            return walls;
        }

        /// <summary>Adds a copy of an object at a place on a square: rel is row * 200 + column inside the square.</summary>
        internal static MapObject Place(FalloutMap map, int elevation, MapObject o, int rel, int tx, int ty)
        {
            MapObject copy = o.Clone();
            copy.Tile = (2 * ty + rel / 200) * 200 + 2 * tx + rel % 200;
            copy.Elevation = elevation;
            copy.Id = map.AllocateObjectId();
            copy.Sid = -1;
            copy.ScriptIndex = -1;
            map.Objects[elevation].Add(copy);
            return copy;
        }
    }
}
