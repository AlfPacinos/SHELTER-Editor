using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Builds a cave from a CavePlan with blocks of 4 x 4 squares copied whole from one original cave. Each plan cell takes
    /// the original block whose surroundings (5 x 5 cells) look most like the plan, whose edges line up with the blocks
    /// already placed, and that goes on along the same original cave where it can. Blocks keep their own floor edge and
    /// their cliffs whole, so the cave curves like the original instead of following the grid.
    /// </summary>
    public static partial class CaveGenerator
    {
        /// <summary>Blocks of 4 x 4 squares, used when a kit has no modules.</summary>
        private const int C = 4, G = 100 / C;

        internal sealed class Block
        {
            public int Source, X0, Y0, Key;
            public uint Mask;
            /// <summary>Open squares of the block and of the ring of squares around it, indexed (dy + 1) * 6 + dx + 1.</summary>
            public ulong Open;
        }

        /// <summary>The blocks of one cave style, ready for Generate.</summary>
        public sealed class Kit
        {
            public CaveBrush.Style Style;
            internal readonly Dictionary<int, List<Block>> ByKey = new Dictionary<int, List<Block>>();
            internal readonly List<Block> OpenBlocks = new List<Block>(), RockBlocks = new List<Block>();
            internal readonly Dictionary<(int, int, int), Block> At = new Dictionary<(int, int, int), Block>();
            internal readonly Dictionary<(int, int), int> Sample = new Dictionary<(int, int), int>();
            internal int[] RockTiles = new int[0];
            /// <summary>The rock top for each place in the 2 x 2 pattern of the original cave (row odd * 2 + column odd).</summary>
            internal int[] RockAt = new int[0];
            internal int FloorTile = MapConstants.NoTile;
            internal GameArt Art;
            /// <summary>The kit whose cliff line this cave borrows, when its own cliffs are too few.</summary>
            public Kit LineKit;
            /// <summary>Every rock top tile of the caves.</summary>
            internal HashSet<int> RockSet = new HashSet<int>();
            /// <summary>The cliffs of the originals as a line; null when there are too few, or for a cave built from modules.</summary>
            public CaveLine Line;
            /// <summary>Modules to build from; null builds from blocks.</summary>
            internal List<CaveModules.Module> Modules;
            /// <summary>The small blocks of the style itself, used when there are too few modules.</summary>
            internal Kit Small;
            /// <summary>Every module of the style, hidden ones too, for the module screen.</summary>
            public List<CaveModules.Module> AllModules = new List<CaveModules.Module>();
            /// <summary>Squares filled from modules of the user: the clean-up steps leave them as they were made.</summary>
            internal readonly HashSet<int> Keep = new HashSet<int>();
            /// <summary>The sources of the style picked; their modules come first.</summary>
            internal HashSet<int> Own = new HashSet<int>();
            /// <summary>The cliff pieces of the original caves, by source and hex.</summary>
            internal readonly Dictionary<(int, int), MapObject> WallAt = new Dictionary<(int, int), MapObject>();
            public bool UsesModules { get { return Modules != null; } }
            public bool IsOwn(CaveModules.Module m) { return Own.Contains(m.Source); }
            public int OpenCellCount { get { return OpenBlocks.Count; } }
            public int RockCellCount { get { return RockBlocks.Count; } }
        }

        private static uint CellBit(int dx, int dy) { return 1u << ((dy + 2) * 5 + dx + 2); }
        private static readonly uint Center = CellBit(0, 0), Ring1, Ring2;

        static CaveGenerator()
        {
            for (int dy = -2; dy <= 2; dy++)
                for (int dx = -2; dx <= 2; dx++)
                {
                    int r = Math.Max(Math.Abs(dx), Math.Abs(dy));
                    if (r == 1) Ring1 |= CellBit(dx, dy);
                    if (r == 2) Ring2 |= CellBit(dx, dy);
                }
        }

        private static int Key3(uint mask)
        {
            int k = 0, i = 0;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++, i++)
                    if ((mask & CellBit(dx, dy)) != 0) k |= 1 << i;
            return k;
        }

        /// <summary>rockTiles: the rock-top floor tiles of the game (CaveBrush.RockTiles); the far rock is filled with them.</summary>
        public static Kit Prepare(CaveBrush.Style style, ICollection<int> rockTiles = null)
        {
            var kit = new Kit { Style = style };
            var deep = style.Samples.Where(s => s.Key == 511).GroupBy(s => s.Floor).OrderByDescending(g => g.Count()).ToList();
            kit.RockTiles = deep.Where(g => rockTiles != null && rockTiles.Contains(g.Key)).Select(g => g.Key).ToArray();
            if (kit.RockTiles.Length == 0) kit.RockTiles = deep.Take(Math.Max(1, deep.Count / 5)).Select(g => g.Key).ToArray();
            kit.RockSet = new HashSet<int>(kit.RockTiles.Concat(rockTiles ?? new int[0]));
            if (kit.RockTiles.Length > 0)
                kit.RockAt = Enumerable.Range(0, 4).Select(p => style.Samples.Where(s => kit.RockTiles.Contains(s.Floor) && s.Square / 100 % 2 * 2 + s.Square % 2 == p)
                    .GroupBy(s => s.Floor).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault()).Select(t => t == 0 ? kit.RockTiles[0] : t).ToArray();
            kit.FloorTile = style.Samples.Where(s => (s.Key & 256) == 0).GroupBy(s => s.Floor).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();
            for (int i = 0; i < style.Samples.Count; i++) kit.Sample[(style.Samples[i].Source, style.Samples[i].Square)] = i;
            foreach (CaveBrush.SquareSample s in style.Samples)
                foreach (MapObject o in s.Objects.Where(o => o.ObjectType == ObjectType.Wall))
                    kit.WallAt[(s.Source, o.Tile)] = o;
            foreach (int source in style.Samples.Select(s => s.Source).Distinct())
            {
                var open = new bool[10000];
                foreach (var s in style.Samples.Where(s => s.Source == source && (s.Key & 256) == 0)) open[s.Square] = true;
                bool Open(int x, int y) { return x >= 0 && y >= 0 && x < 100 && y < 100 && open[y * 100 + x]; }
                bool CellOpen(int x0, int y0) { int n = 0; for (int y = 0; y < C; y++) for (int x = 0; x < C; x++) if (Open(x0 + x, y0 + y)) n++; return n * 2 >= C * C; }
                for (int y0 = 0; y0 + C <= 100; y0++)
                    for (int x0 = 0; x0 + C <= 100; x0++)
                    {
                        // Only blocks the original maps really have: every square of it has floor in the original.
                        bool whole = true;
                        for (int y = 0; y < C && whole; y++) for (int x = 0; x < C && whole; x++) whole = kit.Sample.ContainsKey((source, (y0 + y) * 100 + x0 + x));
                        if (!whole) continue;
                        var b = new Block { Source = source, X0 = x0, Y0 = y0 };
                        for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) if (CellOpen(x0 + dx * C, y0 + dy * C)) b.Mask |= CellBit(dx, dy);
                        if (b.Mask == 0) continue;
                        for (int y = -1; y <= C; y++) for (int x = -1; x <= C; x++) if (Open(x0 + x, y0 + y)) b.Open |= 1UL << ((y + 1) * 6 + x + 1);
                        b.Key = Key3(b.Mask);
                        kit.At[(source, x0, y0)] = b;
                        ((b.Mask & Center) != 0 ? kit.OpenBlocks : kit.RockBlocks).Add(b);
                        if (!kit.ByKey.TryGetValue(b.Key, out var list)) kit.ByKey[b.Key] = list = new List<Block>();
                        list.Add(b);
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
        public static string Generate(FalloutMap map, int elevation, ProtoDatabase db, Kit kit, CavePlan plan, int seed, IList<CaveMouth> mouths, out int start, GameArt art = null, bool modules = false)
        {
            map.EnsureElevation(elevation);
            Kit line = kit.Line != null ? kit : kit.LineKit;
            if (!modules && line != null) return GenerateLine(map, elevation, db, line, kit, plan, seed, out start);
            if (kit.Modules == null && kit.Small != null) kit = kit.Small;
            var random = new Random(seed);
            bool PlanCell(int gx, int gy)
            {
                if (gx < 0 || gy < 0 || gx >= G || gy >= G) return false;
                int n = 0;
                for (int y = 0; y < C; y++) for (int x = 0; x < C; x++) if (plan.IsOpen(gx * C + x, gy * C + y)) n++;
                return n * 2 >= C * C;
            }
            // The whole elevation is redone: walls, rocks, blockers and exit grids go; critters, items and scripted objects stay.
            foreach (MapObject gone in map.Objects[elevation].Where(o => o.Tile >= 0 && (CaveBrush.Removable(db, o) || PidUtil.IsExitGrid(o.Pid))).ToList()) map.RemoveObject(gone);
            for (int s = 0; s < 10000; s++) FillRock(map, elevation, kit, s, random);

            var placedOpen = new bool[10000];
            var chosen = new Block[G * G];
            var openSquares = new HashSet<int>();
            var dark = new List<(MapObject, int, int, int)>();
            var cliffs = new List<CliffCopy>();
            int walls = 0, followed = 0, region = 0;
            int exact = 0;
            if (kit.Modules != null) walls = PlaceModules(map, elevation, db, kit, plan, random, placedOpen, openSquares, dark, cliffs, out exact, out region);
            else
            for (int gy = 0; gy < G; gy++)
                for (int gx = 0; gx < G; gx++)
                {
                    uint mask = 0;
                    for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) if (PlanCell(gx + dx, gy + dy)) mask |= CellBit(dx, dy);
                    if (mask == 0) continue;
                    region++;
                    ulong shape = 0;
                    for (int y = -1; y <= C; y++) for (int x = -1; x <= C; x++) if (plan.IsOpen(gx * C + x, gy * C + y)) shape |= 1UL << ((y + 1) * 6 + x + 1);
                    Block best = Choose(kit, mask, gx, gy, chosen, placedOpen, random, out bool natural, shape);
                    if (best == null) continue;
                    if (natural) followed++;
                    chosen[gy * G + gx] = best;
                    walls += CopyBlock(map, elevation, db, kit, best, gx * C, gy * C, placedOpen, openSquares, dark, cliffs);
                }
            int mouthCount = AddMouths(map, elevation, db, plan, mouths, random, openSquares, out int grids);
            int islands = FillIslands(map, elevation, db, kit, openSquares);
            int finished = FinishCliffs(map, elevation, kit, cliffs, openSquares);
            // Modules meet at few seams and their walls are matched there: trimming would only widen a gap.
            int trimmed = kit.Modules != null ? 0 : TrimCutCliffs(map, elevation, kit, cliffs);
            int strays = RemoveStrayCliffs(map, elevation, db, kit, openSquares);
            CoverFarRock(map, elevation, kit, openSquares, random);
            strays += RemoveFarPieces(map, elevation, db, kit, openSquares);
            int darkRemoved = RemoveMisfitDark(map, kit, dark, openSquares);
            int sealedHexes = BlockRock(map, elevation, db, kit, plan);
            int carved = Connect(map, elevation, db, kit, plan, openSquares);
            // Clearing a path can leave a cliff piece standing alone.
            strays += RemoveStrayCliffs(map, elevation, db, kit, openSquares);
            sealedHexes += Seal(map, elevation, db, plan, kit.Modules != null ? M - 1 : 4) + BlockRock(map, elevation, db, kit, plan);
            int gaps = CountCliffGaps(map, elevation, kit, cliffs);
            start = FindStart(map, elevation, db, openSquares, plan);
            if (start >= 0) { map.EnteringTile = start; map.EnteringElevation = elevation; }
            return "Generated a cave in the style of " + kit.Style.Label + ": " + openSquares.Count + " walkable squares, " + walls + " cave wall pieces, "
                + mouthCount + " cave mouth(s), " + grids + " exit grids; " + (kit.Modules != null ? region + " modules, " + exact + " with exactly the openings wanted" : (region == 0 ? 0 : followed * 100 / region) + "% of blocks go on along the original cave")
                + (carved > 0 ? "; " + carved + " hexes cleared to join the cave up" : "") + (sealedHexes > 0 ? "; " + sealedHexes + " hexes sealed off from the rock" : "") + (finished > 0 ? "; " + finished + " cliff pieces added to finish cut cliffs" : "") + (islands > 0 ? "; " + islands + " rock island squares filled" : "") + (strays > 0 ? "; " + strays + " stray cliff pieces taken away" : "") + (trimmed > 0 ? "; " + trimmed + " cut cliff ends trimmed" : "") + "; cliff gaps " + gaps + (darkRemoved > 0 ? "; " + darkRemoved + " dark rock tops left out where the rock differs" : "") + ".";
        }

        /// <summary>The original block for one plan cell.</summary>
        private static Block Choose(Kit kit, uint mask, int gx, int gy, Block[] chosen, bool[] placedOpen, Random random, out bool natural, ulong shape)
        {
            var go = new List<Block>();
            foreach (var (dx, dy) in new[] { (-1, 0), (0, -1), (-1, -1), (1, -1) })
            {
                int nx = gx + dx, ny = gy + dy;
                if (nx < 0 || ny < 0 || nx >= G) continue;
                Block n = chosen[ny * G + nx];
                if (n != null && kit.At.TryGetValue((n.Source, n.X0 - dx * C, n.Y0 - dy * C), out Block c)) go.Add(c);
            }
            bool open = (mask & Center) != 0;
            IEnumerable<Block> pool = kit.ByKey.TryGetValue(Key3(mask), out var keyed) && keyed.Count >= 8 ? keyed : (open ? kit.OpenBlocks : kit.RockBlocks);
            int tx = gx * C, ty = gy * C;
            Block best = null;
            double bestScore = double.MaxValue;
            foreach (Block b in pool.Concat(go))
            {
                if (((b.Mask & Center) != 0) != open) continue;
                uint diff = b.Mask ^ mask;
                // The exact floor shape too, square by square: straight edges in the plan take blocks with straight edges.
                double score = 6 * Bits(diff & Ring1) + 2 * Bits(diff & Ring2) + 0.8 * Bits(b.Open ^ shape) - 10 * go.Count(n => n == b) + random.NextDouble();
                // Edges: the squares just left of and above the block should be open where the placed squares are open.
                for (int i = -1; i <= C; i++)
                {
                    if (ty > 0 && tx + i >= 0 && tx + i < 100 && placedOpen[(ty - 1) * 100 + tx + i] != ((b.Open >> (i + 1)) & 1) > 0) score += 1.5;
                    if (tx > 0 && i >= 0 && i < C && placedOpen[(ty + i) * 100 + tx - 1] != ((b.Open >> ((i + 1) * 6)) & 1) > 0) score += 1.5;
                }
                if (score < bestScore) { bestScore = score; best = b; }
            }
            natural = best != null && go.Contains(best);
            return best;
        }

        /// <summary>Rock more than two squares from any floor shows only the rock top, like the dark rock of the original caves.</summary>
        private static void CoverFarRock(FalloutMap map, int elevation, Kit kit, HashSet<int> open, Random random)
        {
            for (int s = 0; s < 10000; s++)
            {
                int x = s % 100, y = s / 100;
                bool near = false;
                for (int dy = -2; dy <= 2 && !near; dy++) for (int dx = -2; dx <= 2 && !near; dx++) near = x + dx >= 0 && x + dx < 100 && open.Contains(s + dy * 100 + dx);
                if (!near && !kit.Keep.Contains(s)) FillRock(map, elevation, kit, s, random);
            }
        }

        private static void FillRock(FalloutMap map, int elevation, Kit kit, int square, Random random)
        {
            int tile = kit.RockAt.Length > 0 ? kit.RockAt[square / 100 % 2 * 2 + square % 2] : MapConstants.NoTile;
            map.Tiles[elevation][square] = ((uint)MapConstants.NoTile << 16) | (uint)tile;
        }

        /// <summary>Copies one original block (floor and objects) onto the map, its top-left square at (tx, ty).</summary>
        private static int CopyBlock(FalloutMap map, int elevation, ProtoDatabase db, Kit kit, Block b, int tx, int ty, bool[] placedOpen, HashSet<int> openSquares, List<(MapObject, int, int, int)> dark, List<CliffCopy> cliffs)
        {
            int walls = 0;
            for (int y = 0; y < C; y++)
                for (int x = 0; x < C; x++)
                    if (tx + x < 100 && ty + y < 100)
                        walls += CopySquare(map, elevation, db, kit, b.Source, (b.Y0 + y) * 100 + b.X0 + x, (ty + y) * 100 + tx + x, placedOpen, openSquares, dark, cliffs);
            return walls;
        }

        /// <summary>Dark rock tops whose surroundings (5 x 5 squares) are not open in the same places as in the original would cover floor: they go.</summary>
        private static int RemoveMisfitDark(FalloutMap map, Kit kit, List<(MapObject o, int source, int from, int to)> dark, HashSet<int> open)
        {
            int removed = 0;
            foreach (var d in dark)
            {
                bool fits = true;
                for (int dy = -2; dy <= 2 && fits; dy++)
                    for (int dx = -2; dx <= 2 && fits; dx++)
                    {
                        int fx = d.from % 100 + dx, fy = d.from / 100 + dy, tx = d.to % 100 + dx, ty = d.to / 100 + dy;
                        if (tx < 0 || ty < 0 || tx >= 100 || ty >= 100) continue;
                        bool was = fx >= 0 && fy >= 0 && fx < 100 && fy < 100 && kit.Sample.TryGetValue((d.source, fy * 100 + fx), out int i) && (kit.Style.Samples[i].Key & 256) == 0;
                        fits = was == open.Contains(ty * 100 + tx);
                    }
                if (!fits) { map.RemoveObject(d.o); removed++; }
            }
            return removed;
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
