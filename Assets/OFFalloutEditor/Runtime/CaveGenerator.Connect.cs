using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Makes the cave walkable as planned: every painted cell reachable from an entrance, and no way out into the rock.</summary>
    public static partial class CaveGenerator
    {
        /// <summary>Where the player may go: the painted cells, the entrances, and up to one cell beyond, where the cave's own edge lies.</summary>
        internal static HashSet<int> Allowed(CavePlan plan) { return CaveCheck.Allowed(plan); }

        /// <summary>The ladders and stairs that are entrances of the plan. Others, of the map itself, do not count.</summary>
        private static List<MapObject> Ladders(FalloutMap map, int elevation, CavePlan plan)
        {
            var pids = new HashSet<int>(plan.Entrances.Where(e => e.Mouth.Way != null).Select(e => e.Mouth.Way.Pid));
            return pids.Count == 0 ? new List<MapObject>() : map.Objects[elevation].Where(o => o.Tile >= 0 && o.Sid < 0 && pids.Contains(o.Pid)).ToList();
        }

        /// <summary>Where the player comes in: the exit grids, and the hexes round a ladder.</summary>
        private static IEnumerable<int> WaysIn(FalloutMap map, int elevation, CavePlan plan)
        {
            return map.Objects[elevation].Where(o => o.Tile >= 0 && PidUtil.IsExitGrid(o.Pid)).Select(o => o.Tile)
                .Concat(Ladders(map, elevation, plan).SelectMany(o => HexLattice.Ring1(o.Tile)).Where(t => t >= 0 && t < MapConstants.HexCount)).ToList();
        }

        /// <summary>Where walking starts: the ways in, or the painted floor when there is none yet.</summary>
        private static IEnumerable<int> WalkStarts(FalloutMap map, int elevation, CavePlan plan)
        {
            List<int> ways = WaysIn(map, elevation, plan).ToList();
            if (ways.Count > 0) return ways;
            // The square furthest from any rock: the cliffs may take a little of the painted edge.
            var left = new HashSet<int>(Enumerable.Range(0, 10000).Where(s => plan.Cells[s] == CavePlan.Floor));
            while (true)
            {
                var inner = new HashSet<int>(left.Where(s => s % 100 > 0 && s % 100 < 99 && left.Contains(s - 1) && left.Contains(s + 1) && left.Contains(s - 100) && left.Contains(s + 100)));
                if (inner.Count == 0) return left.Take(1).SelectMany(CaveBrush.HexesOfSquare);
                left = inner;
            }
        }

        /// <summary>The biggest piece of floor that an exit grid or a ladder leads into. Other pieces, even with exit grids of their own, are not counted as reached.</summary>
        private static HashSet<int> MainPiece(FalloutMap map, int elevation, HashSet<int> blocked, CavePlan plan)
        {
            HashSet<int> best = new HashSet<int>();
            var seen = new HashSet<int>();
            foreach (int t in WalkStarts(map, elevation, plan))
            {
                if (seen.Contains(t)) continue;
                HashSet<int> piece = CaveCheck.Walk(t, blocked);
                seen.UnionWith(piece);
                if (piece.Count > best.Count) best = piece;
            }
            return best;
        }

        private static HashSet<int> WalkFromExits(FalloutMap map, int elevation, HashSet<int> blocked, CavePlan plan)
        {
            var walk = new HashSet<int>();
            var queue = new Queue<int>();
            foreach (int t in WalkStarts(map, elevation, plan))
                foreach (int s in HexLattice.Ring1(t).Append(t))
                    if (s >= 0 && s < MapConstants.HexCount && !blocked.Contains(s) && walk.Add(s)) queue.Enqueue(s);
            while (queue.Count > 0)
                foreach (int n in HexLattice.Ring1(queue.Dequeue()))
                    if (n >= 0 && n < MapConstants.HexCount && !blocked.Contains(n) && walk.Add(n)) queue.Enqueue(n);
            return walk;
        }

        /// <summary>
        /// Every painted cell that cannot be walked to from an exit gets the cheapest path inside the painted area: free
        /// hexes cost 1, hexes with a boulder or cliff cost 25 and lose it. Returns the number of hexes cleared.
        /// </summary>
        private static int Connect(FalloutMap map, int elevation, ProtoDatabase db, Kit kit, CavePlan plan, HashSet<int> open)
        {
            // Paths stay inside the painted cells, so no thin channel runs out through the rock.
            HashSet<int> allowed = CaveCheck.Allowed(plan, 1);
            HashSet<int> blocked = CaveCheck.Blocked(map, elevation, db);
            // Rock squares are closed later, so a way over them does not count: where a path must cross rock, it becomes floor.
            for (int s = 0; s < 10000; s++) if (kit.RockTiles.Contains((int)(map.Tiles[elevation][s] & 0x0FFF))) blocked.UnionWith(CaveBrush.HexesOfSquare(s));
            var ladders = new HashSet<MapObject>(Ladders(map, elevation, plan));
            HashSet<int> walk = MainPiece(map, elevation, blocked, plan);
            int cleared = 0;
            // Every painted cell, then every exit grid, is joined to the main piece of floor.
            var targets = new List<List<int>>();
            int size = kit.Modules != null ? M : C;
            for (int gy = 0; gy < 100 / size; gy++)
                for (int gx = 0; gx < 100 / size; gx++)
                {
                    var cell = new List<int>();
                    for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) cell.Add((gy * size + y) * 100 + gx * size + x);
                    // A module may leave part of its cell as rock: only its floor has to be reached.
                    if (kit.Modules != null) { cell.RemoveAll(s => !open.Contains(s) || plan.Cells[s] != CavePlan.Floor); if (cell.Count > 0) targets.Add(cell.SelectMany(CaveBrush.HexesOfSquare).ToList()); }
                    else if (cell.Count(s => plan.Cells[s] == CavePlan.Floor) * 2 >= cell.Count) targets.Add(cell.SelectMany(CaveBrush.HexesOfSquare).ToList());
                }
            foreach (MapObject g in map.Objects[elevation].Where(o => o.Tile >= 0 && PidUtil.IsExitGrid(o.Pid))) targets.Add(new List<int> { g.Tile });
            foreach (MapObject l in ladders) targets.Add(HexLattice.Ring1(l.Tile).Where(t => t >= 0 && t < MapConstants.HexCount).ToList());
            foreach (List<int> hexes in targets)
                {
                    if (hexes.Any(walk.Contains) || walk.Count == 0) continue;
                    List<int> path = CheapestPath(hexes.OrderBy(h => blocked.Contains(h) ? 1 : 0).First(), walk, blocked, allowed);
                    if (path == null) continue;
                    foreach (int h in path)
                    {
                        // The path is floor: rock squares on it get the cave floor, so nothing blocks them again as rock.
                        int s = CaveBrush.SquareOf(h);
                        if (kit.RockTiles.Contains((int)(map.Tiles[elevation][s] & 0x0FFF))) map.Tiles[elevation][s] = ((uint)MapConstants.NoTile << 16) | (uint)kit.FloorTile;
                        if (!blocked.Contains(h) || ladders.Any(l => l.Tile == h)) continue;
                        foreach (MapObject gone in map.Objects[elevation].Where(o => o.Tile == h && CaveBrush.Removable(db, o)).ToList()) map.RemoveObject(gone);
                        blocked.Remove(h);
                        cleared++;
                    }
                    walk = MainPiece(map, elevation, blocked, plan);
                }
            return cleared;
        }

        /// <summary>Cheapest way from a hex to a walkable one, staying on the painted area.</summary>
        private static List<int> CheapestPath(int from, HashSet<int> walk, HashSet<int> blocked, HashSet<int> allowed)
        {
            var cost = new Dictionary<int, int> { [from] = 0 };
            var back = new Dictionary<int, int> { [from] = -1 };
            var open = new SortedSet<(int cost, int hex)> { (0, from) };
            while (open.Count > 0)
            {
                var (c, h) = open.Min;
                open.Remove(open.Min);
                if (walk.Contains(h))
                {
                    var path = new List<int>();
                    for (int p = h; p >= 0; p = back[p]) path.Add(p);
                    return path;
                }
                foreach (int n in HexLattice.Ring1(h))
                {
                    if (n < 0 || n >= MapConstants.HexCount || !allowed.Contains(CaveBrush.SquareOf(n))) continue;
                    int nc = c + (blocked.Contains(n) ? 25 : 1);
                    if (cost.TryGetValue(n, out int old) && old <= nc) continue;
                    if (cost.ContainsKey(n)) open.Remove((old, n));
                    cost[n] = nc;
                    back[n] = h;
                    open.Add((nc, n));
                }
            }
            return null;
        }

        /// <summary>Nobody stands on rock: walkable hexes on a rock-top square get a blocker, until none is left. Visible floor stays walkable.</summary>
        private static int BlockRock(FalloutMap map, int elevation, ProtoDatabase db, Kit kit, CavePlan plan)
        {
            ProtoInfo blocker = WallBlockers.FindBlockerProto(db);
            if (blocker == null) return 0;
            var rock = new HashSet<int>(kit.RockTiles);
            int added = 0;
            for (int round = 0; round < 30; round++)
            {
                HashSet<int> walk = WalkFromExits(map, elevation, CaveCheck.Blocked(map, elevation, db), plan);
                bool OnRock(int h) { return rock.Contains((int)(map.Tiles[elevation][CaveBrush.SquareOf(h)] & 0x0FFF)); }
                // Only where floor meets rock: blocking that edge cuts off all the rock behind it.
                var onRock = walk.Where(h => OnRock(h) && HexLattice.Ring1(h).Any(n => walk.Contains(n) && !OnRock(n))).ToList();
                if (onRock.Count == 0) break;
                foreach (int h in onRock) map.Objects[elevation].Add(MapObjectFactory.CreateFromProto(map, blocker, h, elevation, 0, false));
                added += onRock.Count;
            }
            return added;
        }

        /// <summary>Puts a blocker on the walkable hexes just outside the painted area and entrances, so nobody walks into the rock.</summary>
        private static int Seal(FalloutMap map, int elevation, ProtoDatabase db, CavePlan plan, int margin)
        {
            ProtoInfo blocker = WallBlockers.FindBlockerProto(db);
            if (blocker == null) return 0;
            // A module may open floor all over its 10 x 10 block, also where only half of it is painted.
            HashSet<int> allowed = CaveCheck.Allowed(plan, margin);
            HashSet<int> walk = WalkFromExits(map, elevation, CaveCheck.Blocked(map, elevation, db), plan);
            int added = 0;
            // Only the first ring outside: blocking it cuts off everything beyond.
            foreach (int h in walk.Where(h => !allowed.Contains(CaveBrush.SquareOf(h)) && HexLattice.Ring1(h).Any(n => walk.Contains(n) && allowed.Contains(CaveBrush.SquareOf(n)))).ToList())
            {
                map.Objects[elevation].Add(MapObjectFactory.CreateFromProto(map, blocker, h, elevation, 0, false));
                added++;
            }
            return added;
        }
    }
}
