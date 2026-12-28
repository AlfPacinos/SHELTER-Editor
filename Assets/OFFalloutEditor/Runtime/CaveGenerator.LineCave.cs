using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>The whole cave with one cliff line: floor, cliffs, entrances, boulders and blockers.</summary>
    public static partial class CaveGenerator
    {
        /// <summary>The cliffs and boulders are those of kit. The ground and the rock tops are those of look, the style picked: often the same.</summary>
        private static string GenerateLine(FalloutMap map, int elevation, ProtoDatabase db, Kit kit, Kit look, CavePlan plan, int seed, out int start)
        {
            var random = new Random(seed);
            foreach (MapObject gone in map.Objects[elevation].Where(o => o.Tile >= 0 && (CaveBrush.Removable(db, o) || PidUtil.IsExitGrid(o.Pid))).ToList()) map.RemoveObject(gone);
            for (int s = 0; s < 10000; s++) FillRock(map, elevation, look, s, random);
            HashSet<int> inside = NaturalFloor(plan, random);
            // The opening of an entrance is never lost, not even at the edge of the map.
            foreach (CavePlan.Entrance e in plan.Entrances.Where(e => !e.Mouth.HasSand))
            {
                int x = Math.Max(14, Math.Min(HW - 15, HW - 1 - 2 * e.X)), y = Math.Max(14, Math.Min(HW - 15, 2 * e.Y));
                inside.UnionWith(Round(BuildingGeometry.Tile(x, y), 6));
            }
            HashSet<int> closed = ShapeMouths(inside, plan);
            JoinUp(inside, closed);
            DropSmallPockets(inside);
            List<WayOut> ways = WaysOut(inside, plan, true);
            foreach (WayOut w in ways) inside.UnionWith(w.Behind);
            var rows = new List<CaveLine.Step>();
            var boulders = new List<MapObject>();
            string report = DrawCliffs(map, elevation, db, kit, inside, random, out HashSet<int> floor, out HashSet<int> wall, rows, boulders);
            var plain = look.Style.Samples.Where(s => s.Key == 0 && look.Own.Contains(s.Source)).Select(s => s.Floor).ToList();
            // The Abbey cellar has an empty picture under most of its floor: nothing to stand on for a cave.
            var empty = new HashSet<int>(plain.Distinct().Where(t => look.Art != null && !Shows(look.Art.GetTileFrame(t))));
            plain.RemoveAll(empty.Contains);
            // The edge of the desert belongs at an entrance.
            plain.RemoveAll(t => CaveMouth.EdgeSide(db, t) != 0);
            // Rare tiles are parts of something bigger (a pool of blood) and look wrong alone.
            var common = plain.GroupBy(t => t).ToDictionary(g => g.Key, g => g.Count());
            if (common.Count > 0) { int most = common.Values.Max(); plain.RemoveAll(t => common[t] * 4 < most); }
            // A tile that is also rock top would be closed off as rock.
            var rockTiles = new HashSet<int>(look.RockTiles.Concat(kit.RockTiles));
            if (plain.Any(t => !rockTiles.Contains(t))) plain.RemoveAll(rockTiles.Contains);
            plain = OneGround(plain, look.Art);
            if (plain.Count == 0) plain.Add(empty.Contains(look.FloorTile) ? kit.FloorTile : look.FloorTile);
            var squares = new HashSet<int>(FloorSquares(kit, floor, rows));
            DropLoneSquares(squares);
            FillHoles(squares, floor);
            FillSlits(kit, squares, rows);
            DropScraps(kit, squares, floor, rows);
            // A boulder needs floor to stand on, not rock top.
            foreach (MapObject b in boulders.Where(b => !squares.Contains(CaveBrush.SquareOf(b.Tile))).ToList()) { map.RemoveObject(b); boulders.Remove(b); }
            foreach (int s in squares) map.Tiles[elevation][s] = ((uint)MapConstants.NoTile << 16) | (uint)plain[random.Next(plain.Count)];
            // The ground of an entrance comes along: sand that runs into the cave.
            foreach (CavePlan.Entrance e in plan.Entrances) LayMouthGround(map, elevation, e, squares, random);
            int grids = ExitGrids(map, elevation, db, plan, ways, floor, squares, boulders, out int mouths);
            foreach (WayOut w in ways) { grids += CutOutside(map, elevation, db, look.Art, w, floor, squares); mouths++; }
            boulders.RemoveAll(b => !map.Objects[elevation].Contains(b));
            DropMarksOnRock(map, elevation, kit, squares, rows);
            FreeTheWay(map, elevation, db, floor, boulders);
            int blockers = BlockRock(map, elevation, db, look, plan) + SealFloor(map, elevation, db, floor, plan);
            start = FindStart(map, elevation, db, squares, plan);
            grids -= DropFarGrids(map, elevation, db, start);
            if (start >= 0) { map.EnteringTile = start; map.EnteringElevation = elevation; DropFloorOutside(map, elevation, db, look, plan, squares, start); }
            return "Generated the cave: " + floor.Count + " hexes of floor, " + report + ", " + boulders.Count + " boulders, " + mouths + " cave mouth(s), " + grids + " exit grids, " + blockers + " blockers.";
        }

        /// <summary>Floor tiles behind the walls, where nobody gets. Under cliffs a little of it is needed: it shows through their feet.</summary>
        private static void DropFloorOutside(FalloutMap map, int elevation, ProtoDatabase db, Kit look, CavePlan plan, HashSet<int> squares, int start)
        {
            HashSet<int> keep = CaveBrush.Around(CaveCheck.Walk(start, CaveCheck.Blocked(map, elevation, db)).Select(CaveBrush.SquareOf).Distinct(), look.Style.Family == "temple" ? 1 : 3);
            keep.UnionWith(CaveBrush.Around(plan.Entrances.SelectMany(e => e.Footprint()).Where(f => f.x >= 0 && f.y >= 0 && f.x < 100 && f.y < 100).Select(f => f.y * 100 + f.x), 3));
            foreach (int s in squares.Where(s => !keep.Contains(s))) FillRock(map, elevation, look, s, null);
        }

        /// <summary>
        /// Only the tiles of the most used set, so grates and bricks do not lie mixed through the rock. Laid bricks do not
        /// match each other either: of those, only the most used one.
        /// </summary>
        private static List<int> OneGround(List<int> tiles, GameArt art)
        {
            if (art == null || tiles.Count == 0) return tiles;
            string Set(int t) { return new string((System.IO.Path.GetFileName(art.ResolveTileArt(t) ?? "")).ToLowerInvariant().TakeWhile(char.IsLetter).ToArray()); }
            var best = tiles.GroupBy(Set).OrderByDescending(g => g.Count()).First();
            return best.Key.Contains("bri") ? best.GroupBy(t => t).OrderByDescending(g => g.Count()).First().ToList() : best.ToList();
        }

        private static bool Shows(FrmFrame frame) { return frame != null && frame.Pixels != null && frame.Pixels.Any(p => p != 0); }

        /// <summary>
        /// Pieces of floor that do not touch, such as an entrance placed a little away from the tunnel, get a passage
        /// to the nearest other piece.
        /// </summary>
        private static void JoinUp(HashSet<int> inside, HashSet<int> closed)
        {
            for (int guard = 0; guard < 40; guard++)
            {
                List<HashSet<int>> pieces = Pieces(inside).OrderByDescending(p => p.Count).ToList();
                if (pieces.Count < 2) return;
                HashSet<int> last = pieces[pieces.Count - 1];
                // A few hexes left over at a corner of the plan are not worth a passage.
                if (last.Count < 60) { inside.ExceptWith(last); continue; }
                List<int> way = Passage(last, inside.Contains, closed);
                if (way == null && closed.Count > 0) { closed = new HashSet<int>(); way = Passage(last, inside.Contains, closed); }
                if (way == null) return;
                foreach (int h in Straight(way, closed)) inside.UnionWith(Round(h, 5).Where(n => !closed.Contains(n)));
            }
        }

        /// <summary>The shortest way from some hexes to a hex that is wanted, round the closed ones.</summary>
        private static List<int> Passage(IEnumerable<int> from, Func<int, bool> wanted, HashSet<int> closed)
        {
            var back = from.ToDictionary(h => h, h => -1);
            var queue = new Queue<int>(back.Keys.ToList());
            while (queue.Count > 0)
            {
                int h = queue.Dequeue();
                foreach (int n in HexLattice.Ring1(h))
                {
                    if (n < 0 || n >= MapConstants.HexCount || back.ContainsKey(n) || !InMiddle(n) || closed.Contains(n)) continue;
                    back[n] = h;
                    if (!wanted(n)) { queue.Enqueue(n); continue; }
                    var way = new List<int>();
                    for (int p = n; p >= 0; p = back[p]) way.Add(p);
                    return way;
                }
            }
            return null;
        }

        /// <summary>The straight line between the ends of a way, when nothing closed lies on it.</summary>
        private static List<int> Straight(List<int> way, HashSet<int> closed)
        {
            List<int> line = HexLattice.Line(way[way.Count - 1], way[0]).ToList();
            return line.Any(closed.Contains) ? way : line;
        }

        /// <summary>The hexes up to some steps round one, inside the map's edge.</summary>
        private static HashSet<int> Round(int hex, int steps)
        {
            var ring = new HashSet<int> { hex };
            for (int r = 0; r < steps; r++) foreach (int e in ring.ToList()) ring.UnionWith(HexLattice.Ring1(e).Where(n => n >= 0 && n < MapConstants.HexCount && InMiddle(n)));
            return ring;
        }

        /// <summary>Floor squares that hang loose behind or below the cliffs.</summary>
        private static void DropLoneSquares(HashSet<int> squares)
        {
            var left = new HashSet<int>(squares);
            while (left.Count > 0)
            {
                var piece = new List<int> { left.First() };
                left.Remove(piece[0]);
                for (int i = 0; i < piece.Count; i++)
                    foreach (int n in new[] { piece[i] % 100 > 0 ? piece[i] - 1 : -1, piece[i] % 100 < 99 ? piece[i] + 1 : -1, piece[i] - 100, piece[i] + 100 })
                        if (left.Remove(n)) piece.Add(n);
                if (piece.Count < 12) squares.ExceptWith(piece);
            }
        }

        /// <summary>Squares without a floor tile that lie wholly inside the floor.</summary>
        private static void FillHoles(HashSet<int> squares, HashSet<int> floor)
        {
            var left = new HashSet<int>(Enumerable.Range(0, 10000).Where(s => !squares.Contains(s)));
            while (left.Count > 0)
            {
                var piece = new List<int> { left.First() };
                left.Remove(piece[0]);
                for (int i = 0; i < piece.Count; i++)
                    foreach (int n in new[] { piece[i] % 100 > 0 ? piece[i] - 1 : -1, piece[i] % 100 < 99 ? piece[i] + 1 : -1, piece[i] - 100, piece[i] + 100 })
                        if (left.Remove(n)) piece.Add(n);
                if (piece.All(s => CaveBrush.HexesOfSquare(s).Count(floor.Contains) >= 2)) squares.UnionWith(piece);
            }
        }

        private static bool InMiddle(int hex)
        {
            int x = BuildingGeometry.Hx(hex), y = BuildingGeometry.Hy(hex);
            return x >= 6 && y >= 6 && x < HW - 6 && y < HW - 6;
        }

        /// <summary>The exit grids of every entrance, on the floor the cliffs enclose there.</summary>
        private static int ExitGrids(FalloutMap map, int elevation, ProtoDatabase db, CavePlan plan, List<WayOut> ways, HashSet<int> floor,
            HashSet<int> squares, List<MapObject> boulders, out int mouths)
        {
            mouths = 0;
            // Not on floor that the cliffs cut off, and not on rock top.
            floor = Pieces(floor).OrderByDescending(p => p.Count).FirstOrDefault() ?? floor;
            floor = new HashSet<int>(floor.Where(h => squares.Contains(CaveBrush.SquareOf(h))));
            int grids = 0;
            db.TryGet(MapConstants.ExitGridFirstPid, out ProtoInfo proto);
            foreach (CavePlan.Entrance e in plan.Entrances.Where(e => ways.All(w => w.Entrance != e)))
            {
                if (e.Mouth.Way != null)
                {
                    if (floor.Count == 0) continue;
                    // The ladder stands free: the nearest hex with floor all round it, and no boulder beside it.
                    int at = floor.OrderBy(h => HexLattice.Ring1(h).All(floor.Contains) ? 0 : 1).ThenBy(h => Math.Abs(h % 200 - 2 * e.X) + Math.Abs(h / 200 - 2 * e.Y)).First();
                    var near = new HashSet<int>(HexLattice.Ring1(at).Append(at));
                    foreach (MapObject b in boulders.Where(b => near.Contains(b.Tile)).ToList()) { map.RemoveObject(b); boulders.Remove(b); }
                    CaveMouth.LeadNowhere(PlaceAt(map, elevation, e.Mouth.Way, at), db, map.Version);
                    mouths++;
                    continue;
                }
                var spots = new Dictionary<int, MapObject>();
                foreach (var sq in e.Mouth.Squares)
                    foreach (MapObject o in sq.objects.Where(o => PidUtil.IsExitGrid(o.Pid)))
                    {
                        int column = 2 * (e.X + sq.dx) + o.Tile % 200, row = 2 * (e.Y + sq.dy) + o.Tile / 200;
                        if (column >= 0 && row >= 0 && column < 200 && row < 200 && floor.Contains(row * 200 + column)) spots[row * 200 + column] = o;
                    }
                // Nothing of the strip lies on the floor: the opening itself becomes the way out.
                if (spots.Count < 5 && proto != null)
                    foreach (int h in floor.OrderBy(h => Math.Abs(h % 200 - 2 * e.X) + Math.Abs(h / 200 - 2 * e.Y)).Take(12))
                        spots[h] = null;
                foreach (var spot in spots)
                {
                    foreach (MapObject b in boulders.Where(b => b.Tile == spot.Key).ToList()) { map.RemoveObject(b); boulders.Remove(b); }
                    if (spot.Value != null) PlaceAt(map, elevation, spot.Value, spot.Key);
                    else
                    {
                        MapObject o = MapObjectFactory.CreateFromProto(map, proto, spot.Key, elevation, 0, false);
                        if (o.Data.Length >= 5) { o.Data[1] = -2; o.Data[2] = 0; o.Data[3] = 0; o.Data[4] = 0; }
                        map.Objects[elevation].Add(o);
                    }
                }
                grids += spots.Count;
                if (spots.Count > 0) mouths++;
            }
            return grids;
        }

        /// <summary>Boulders that close a part of the floor off go.</summary>
        private static void FreeTheWay(FalloutMap map, int elevation, ProtoDatabase db, HashSet<int> floor, List<MapObject> boulders)
        {
            for (int round = 0; round < 20; round++)
            {
                HashSet<int> blocked = CaveCheck.Blocked(map, elevation, db);
                List<HashSet<int>> pieces = Pieces(new HashSet<int>(floor.Where(h => !blocked.Contains(h)))).OrderByDescending(p => p.Count).ToList();
                var beside = new HashSet<int>(pieces.Skip(1).Where(p => p.Count >= 6).SelectMany(p => p).SelectMany(HexLattice.Ring1));
                List<MapObject> close = boulders.Where(b => beside.Contains(b.Tile)).ToList();
                if (close.Count == 0) return;
                foreach (MapObject b in close) { map.RemoveObject(b); boulders.Remove(b); }
            }
        }

        /// <summary>Blockers just outside the floor, where a gap in the cliffs would let the player out.</summary>
        private static int SealFloor(FalloutMap map, int elevation, ProtoDatabase db, HashSet<int> floor, CavePlan plan)
        {
            ProtoInfo blocker = WallBlockers.FindBlockerProto(db);
            if (blocker == null) return 0;
            HashSet<int> walk = WalkFromExits(map, elevation, CaveCheck.Blocked(map, elevation, db), plan);
            List<int> open = walk.Where(h => !floor.Contains(h) && HexLattice.Ring1(h).Any(n => walk.Contains(n) && floor.Contains(n))).ToList();
            foreach (int h in open) map.Objects[elevation].Add(MapObjectFactory.CreateFromProto(map, blocker, h, elevation, 0, false));
            return open.Count;
        }
    }
}
