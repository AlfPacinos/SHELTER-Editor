using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Caves built from modules: whole rooms, corridors, bends and junctions of 10 x 10 squares cut from the original caves.</summary>
    public static partial class CaveGenerator
    {
        /// <summary>
        /// A kit of modules for a style. One original cave has too few pieces for every shape, so all caves drawn with the
        /// same art (the style's family) give modules; the style's own caves are picked first. The user's modules from the
        /// library take the place of the pieces they were made from, or are added.
        /// </summary>
        public static Kit PrepareModules(CaveBrush brush, CaveBrush.Style style, ProtoDatabase db, CaveModuleLibrary library = null)
        {
            var family = new CaveBrush.Style { Family = style.Family, Title = style.Title };
            var names = new Dictionary<int, string>();
            foreach (CaveBrush.Style s in brush.Styles.Concat(brush.Relatives).Where(s => s.Family == style.Family))
            {
                family.Samples.AddRange(s.Samples);
                foreach (string m in s.Maps) family.Maps.Add(m);
                family.DarkPids.UnionWith(s.DarkPids);
                family.CliffPids.UnionWith(s.CliffPids);
                foreach (int source in s.Samples.Select(x => x.Source).Distinct()) names[source] = s.Maps.First();
            }
            if (!brush.FamilyCuts.TryGetValue(style.Family, out List<CaveModules.Module> cuts))
            {
                cuts = CaveModules.Cut(family);
                // A wall can split the floor inside a piece: only pieces that open as they should when walked are kept.
                    Kit cutKit = Prepare(family, brush.RockTiles);
                    cuts.RemoveAll(m =>
                    {
                        CaveModules.Module back = CaveModuleLibrary.Read(CaveModuleLibrary.ToMap(cutKit, m, db), db, brush.RockTiles, -1, null, out _);
                        return back == null || back.Sides != m.Sides || back.Corners != m.Corners;
                    });
                brush.FamilyCuts[style.Family] = cuts;
                foreach (CaveModules.Module m in cuts) m.Origin = names[m.Source] + " " + m.X0 + "," + m.Y0;
            }
            var ownSources = new HashSet<int>(style.Samples.Select(s => s.Source));
            var all = new List<CaveModules.Module>();
            foreach (CaveModules.Module m in cuts)
            {
                CaveModuleLibrary.Entry e = library == null ? null : library.ForOrigin(m.Origin);
                m.Hidden = e != null && e.Hidden;
                if (e == null || e.Map == null) all.Add(m);
            }
            int next = -1;
            if (library != null)
                foreach (CaveModuleLibrary.Entry e in library.Entries.Where(e => e.Map != null && e.Family == style.Family))
                {
                    int source = next--;
                    CaveModules.Module m = CaveModuleLibrary.Read(e.Map, db, brush.RockTiles, source, family, out _);
                    if (m == null || m == Interior) continue;
                    m.Origin = e.Origin;
                    m.Entry = e;
                    m.Hidden = e.Hidden;
                    all.Add(m);
                    // New modules, and edits of this cave's own pieces, are picked as if they were from this cave.
                    if (e.Origin.Length == 0 || style.Maps.Contains(e.Origin.Substring(0, e.Origin.LastIndexOf(' ')))) ownSources.Add(source);
                }
            Kit own = Prepare(style, brush.RockTiles);
            Kit kit = Prepare(family, brush.RockTiles);
            kit.RockTiles = own.RockTiles;
            kit.RockAt = own.RockAt;
            kit.FloorTile = own.FloorTile;
            kit.Own = ownSources;
            kit.Art = brush.Art;
            kit.Line = CaveLine.Learn(kit, db);
            if (kit.Line == null) kit.LineKit = SameCliffs(brush, style, db);
            kit.AllModules = all;
            kit.Modules = all.Where(m => !m.Hidden).ToList();
            // A family with too few shapes (the Vault 13 entrance has seven pieces) is built from small blocks instead.
            if (kit.Modules.Select(m => m.Sides).Distinct().Count() < 13) { kit.Modules = null; kit.Small = own; }
            return kit;
        }

        /// <summary>Puts a module in every module cell of the plan that has floor, matching the open sides to the cells around.</summary>
        /// <summary>
        /// The Vault 13 entrance has too few cliffs to learn their order from, but they are the sprites of other caves:
        /// the kit of the cave that shares the most of them. Null when there is none.
        /// </summary>
        private static Kit SameCliffs(CaveBrush brush, CaveBrush.Style style, ProtoDatabase db)
        {
            var walls = new HashSet<int>(style.Samples.SelectMany(s => s.Objects).Where(o => o.ObjectType == ObjectType.Wall).Select(o => o.Pid));
            CaveBrush.Style best = brush.Styles.Where(s => s.Family != style.Family && !s.Mine).OrderByDescending(s => s.CliffPids.Count(walls.Contains)).FirstOrDefault();
            if (best == null || best.CliffPids.Count(walls.Contains) < (style.Mine ? 30 : 1)) return null;
            Kit kit = PrepareModules(brush, best, db);
            return kit.Line == null ? null : kit;
        }

        private static int PlaceModules(FalloutMap map, int elevation, ProtoDatabase db, Kit kit, CavePlan plan, Random random, bool[] placedOpen, HashSet<int> openSquares, List<(MapObject, int, int, int)> dark, List<CliffCopy> cliffs, out int exact, out int cells)
        {
            var on = new bool[MG, MG];
            // A mouth with sand brings its whole passage: no module under it, or a second tunnel would stick out behind the way out.
            var passage = new HashSet<int>(plan.Entrances.Where(e => e.Mouth.HasSand).SelectMany(e => e.Footprint().Where(s => s.open && (s.x - e.X - e.Mouth.Seam) * e.Mouth.Outward >= 0)).Select(s => s.y * 100 + s.x));
            for (int gy = 0; gy < MG; gy++)
                for (int gx = 0; gx < MG; gx++)
                    for (int y = 0; y < M && !on[gx, gy]; y++)
                        for (int x = 0; x < M && !on[gx, gy]; x++)
                            on[gx, gy] = plan.Get(gx * M + x, gy * M + y) != CavePlan.Rock && !passage.Contains((gy * M + y) * 100 + gx * M + x);
            bool On(int x, int y) { return x >= 0 && y >= 0 && x < MG && y < MG && on[x, y]; }
            CaveModules.Module[,] placed = ChooseModules(kit, On, random, out exact);
            List<CaveBrush.SquareSample> plain = kit.Style.Samples.Where(s => s.Key == 0 && kit.Own.Contains(s.Source) && s.Source > 0 && s.Objects.All(o => o.ObjectType != ObjectType.Wall && !BuildingTemplate.IsBlocker(db, o.Pid))).ToList();
            // Rare tiles are parts of something bigger (a pool of blood) and look wrong alone.
            var common = plain.GroupBy(s => s.Floor).ToDictionary(g => g.Key, g => g.Count());
            if (common.Count > 0) { int most = common.Values.Max(); plain.RemoveAll(s => common[s.Floor] * 4 < most); }
            kit.Keep.Clear();
            int walls = 0;
            cells = 0;
            for (int gy = 0; gy < MG; gy++)
                for (int gx = 0; gx < MG; gx++)
                {
                    CaveModules.Module best = placed[gx, gy];
                    if (best == null) continue;
                    cells++;
                    if (best == Interior)
                    {
                        for (int y = 0; y < M; y++) for (int x = 0; x < M; x++) LayFloor(map, elevation, db, kit, plain, (gy * M + y) * 100 + gx * M + x, random, openSquares);
                        continue;
                    }
                    if (best.Entry != null) for (int y = 0; y < M; y++) for (int x = 0; x < M; x++) kit.Keep.Add((gy * M + y) * 100 + gx * M + x);
                    for (int y = 0; y < M; y++)
                        for (int x = 0; x < M; x++)
                            walls += CopySquare(map, elevation, db, kit, best.Source, (best.Y0 + y) * 100 + best.X0 + x, (gy * M + y) * 100 + gx * M + x, placedOpen, openSquares, dark, cliffs);
                }
            // Where four cells of a room meet there is only floor: rock a module without an open corner left there goes.
            for (int gy = 1; gy < MG; gy++)
                for (int gx = 1; gx < MG; gx++)
                {
                    if (!On(gx, gy) || !On(gx - 1, gy) || !On(gx, gy - 1) || !On(gx - 1, gy - 1)) continue;
                    for (int y = -CornerReach; y < CornerReach; y++)
                        for (int x = -CornerReach; x < CornerReach; x++)
                        {
                            int s = (gy * M + y) * 100 + gx * M + x;
                            if (!openSquares.Contains(s) && !kit.Keep.Contains(s)) LayFloor(map, elevation, db, kit, plain, s, random, openSquares);
                        }
                }
            // The cliffs along a module's outer edge stand on the rock just outside it: the rock ring around each module is copied
            // too, where it falls in rock and not in another module.
            var ringDone = new HashSet<int>();
            for (int gy = 0; gy < MG; gy++)
                for (int gx = 0; gx < MG; gx++)
                {
                    CaveModules.Module m = placed[gx, gy];
                    if (m == null) continue;
                    for (int y = -2; y < M + 2; y++)
                        for (int x = -2; x < M + 2; x++)
                        {
                            if (x >= 0 && y >= 0 && x < M && y < M) continue;
                            int tx = gx * M + x, ty = gy * M + y, sx = m.X0 + x, sy = m.Y0 + y;
                            if (tx < 0 || ty < 0 || tx >= 100 || ty >= 100 || sx < 0 || sy < 0 || sx >= 100 || sy >= 100) continue;
                            if (On(tx / M, ty / M) || !ringDone.Add(ty * 100 + tx)) continue;
                            if (!kit.Sample.TryGetValue((m.Source, sy * 100 + sx), out int i) || (kit.Style.Samples[i].Key & 256) == 0) continue;
                            walls += CopySquare(map, elevation, db, kit, m.Source, sy * 100 + sx, ty * 100 + tx, placedOpen, openSquares, dark, cliffs);
                        }
                }
            return walls;
        }

        private const int CornerReach = 3;

        /// <summary>The middle of a big room: floor all over. No original window has to match; plain floor squares are laid.</summary>
        private static readonly CaveModules.Module Interior = MakeInterior();

        private static CaveModules.Module MakeInterior()
        {
            var m = new CaveModules.Module { Sides = 15, Corners = 15, Fill = 1f };
            for (int i = 0; i < 4; i++) m.To[i] = CaveModules.Size - 1;
            return m;
        }

        /// <summary>One square of open floor, copied from a random square of the original cave with floor all round it.</summary>
        private static void LayFloor(FalloutMap map, int elevation, ProtoDatabase db, Kit kit, List<CaveBrush.SquareSample> plain, int square, Random random, HashSet<int> open)
        {
            OpenSquareFloor(map, elevation, db, kit, square);
            open.Add(square);
            if (plain.Count == 0) return;
            CaveBrush.SquareSample s = plain[random.Next(plain.Count)];
            map.Tiles[elevation][square] = ((uint)MapConstants.NoTile << 16) | (uint)s.Floor;
            int bx = s.Square % 100, by = s.Square / 100;
            foreach (MapObject o in s.Objects) Place(map, elevation, o, (o.Tile / 200 - 2 * by) * 200 + o.Tile % 200 - 2 * bx, square % 100, square / 100);
        }

        /// <summary>Copies one original square: its floor tile and what stands on it. Returns the cliff pieces placed.</summary>
        private static int CopySquare(FalloutMap map, int elevation, ProtoDatabase db, Kit kit, int source, int from, int target, bool[] placedOpen, HashSet<int> openSquares, List<(MapObject, int, int, int)> dark, List<CliffCopy> cliffs)
        {
            // Squares deep in the rock were never learned: they stay rock.
            if (!kit.Sample.TryGetValue((source, from), out int index)) return 0;
            CaveBrush.SquareSample pick = kit.Style.Samples[index];
            // Rock tops make one picture over the whole map, so a piece that moved takes the tile of its new place. The user's own modules stay as made.
            int floor = source > 0 && kit.RockAt.Length > 0 && kit.RockTiles.Contains(pick.Floor) ? kit.RockAt[target / 100 % 2 * 2 + target % 2] : pick.Floor;
            map.Tiles[elevation][target] = ((uint)MapConstants.NoTile << 16) | (uint)floor;
            bool isOpen = (pick.Key & 256) == 0;
            placedOpen[target] = isOpen;
            if (isOpen) openSquares.Add(target);
            int bx = pick.Square % 100, by = pick.Square / 100, walls = 0;
            foreach (MapObject o in pick.Objects)
            {
                MapObject copy = Place(map, elevation, o, (o.Tile / 200 - 2 * by) * 200 + o.Tile % 200 - 2 * bx, target % 100, target / 100);
                if (kit.Style.DarkPids.Contains(copy.Pid)) dark.Add((copy, source, pick.Square, target));
                if (copy.ObjectType != ObjectType.Wall || BuildingTemplate.IsBlocker(db, copy.Pid)) continue;
                cliffs.Add(new CliffCopy { Source = source, From = o.Tile, Delta = copy.Tile - o.Tile });
                walls++;
            }
            return walls;
        }
    }
}
