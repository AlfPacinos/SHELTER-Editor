using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Cave mouths on the Exit cells, blocking hexes around the floor, and the player start.</summary>
    public static partial class CaveGenerator
    {
        /// <summary>Each group of Exit cells gets a cave mouth that opens the same way, or plain exit grids when none does.</summary>
        private static int AddMouths(FalloutMap map, int elevation, ProtoDatabase db, CavePlan plan, IList<CaveMouth> mouths, Random random, HashSet<int> open, out int grids)
        {
            grids = 0;
            int stamped = 0;
            db.TryGet(MapConstants.ExitGridFirstPid, out ProtoInfo gridProto);
            // Entrances the user placed: their mouth goes exactly where it was put.
            var placed = new HashSet<int>();
            foreach (CavePlan.Entrance entrance in plan.Entrances)
            {
                grids += StampMouth(map, elevation, db, entrance.Mouth, entrance.X, entrance.Y, open);
                foreach (var s in entrance.Footprint()) placed.Add(s.y * 100 + s.x);
                stamped++;
            }
            foreach (List<int> group in ExitGroups(plan))
            {
                if (group.Any(placed.Contains)) continue;
                double ex = group.Average(s => s % 100), ey = group.Average(s => s / 100);
                var floor = group.SelectMany(s => new[] { s - 1, s + 1, s - 100, s + 100 }).Where(n => n >= 0 && n < 10000 && plan.Cells[n] == CavePlan.Floor).ToList();
                int dir = floor.Count == 0 ? 0 : CaveMouth.DirOf(floor.Average(s => s % 100) - ex, floor.Average(s => s / 100) - ey);
                var fits = (mouths ?? new List<CaveMouth>()).Where(m => m.Dir == dir).ToList();
                if (fits.Count > 0)
                {
                    grids += StampMouth(map, elevation, db, fits[random.Next(fits.Count)], (int)Math.Round(ex), (int)Math.Round(ey), open);
                    stamped++;
                }
                else if (gridProto != null)
                    foreach (int t in group.SelectMany(CaveBrush.HexesOfSquare))
                    {
                        MapObject o = MapObjectFactory.CreateFromProto(map, gridProto, t, elevation, 0, false);
                        if (o.Data.Length >= 5) { o.Data[1] = -2; o.Data[2] = 0; o.Data[3] = 0; o.Data[4] = 0; }
                        map.Objects[elevation].Add(o);
                        grids++;
                    }
            }
            return stamped;
        }

        /// <summary>Copies a cave mouth centred on square (cx, cy): floor, cliffs and exit grids. Returns the exit grids added.</summary>
        private static int StampMouth(FalloutMap map, int elevation, ProtoDatabase db, CaveMouth mouth, int cx, int cy, HashSet<int> open)
        {
            int grids = 0;
            foreach (var sq in mouth.Squares)
            {
                int tx = cx + sq.dx, ty = cy + sq.dy;
                if (tx < 0 || ty < 0 || tx >= 100 || ty >= 100) continue;
                int target = ty * 100 + tx;
                var hexes = new HashSet<int>(CaveBrush.HexesOfSquare(target));
                foreach (MapObject gone in map.Objects[elevation].Where(o => hexes.Contains(o.Tile) && (CaveBrush.Removable(db, o) || PidUtil.IsExitGrid(o.Pid))).ToList()) map.RemoveObject(gone);
                // Squares with no floor in the original keep the rock under them.
                if (sq.floor > 1) map.Tiles[elevation][target] = ((uint)MapConstants.NoTile << 16) | (uint)sq.floor;
                if (sq.open) open.Add(target); else open.Remove(target);
                foreach (MapObject o in sq.objects)
                {
                    MapObject copy = Place(map, elevation, o, o.Tile, tx, ty);
                    if (mouth.Way != null) CaveMouth.LeadNowhere(copy, db, map.Version);
                    if (PidUtil.IsExitGrid(o.Pid)) grids++;
                }
            }
            return grids;
        }

        /// <summary>Groups of Exit cells that touch (4 neighbours).</summary>
        private static IEnumerable<List<int>> ExitGroups(CavePlan plan)
        {
            var seen = new HashSet<int>();
            for (int i = 0; i < plan.Cells.Length; i++)
            {
                if (plan.Cells[i] != CavePlan.Exit || !seen.Add(i)) continue;
                var group = new List<int>();
                var queue = new Queue<int>();
                queue.Enqueue(i);
                while (queue.Count > 0)
                {
                    int s = queue.Dequeue();
                    group.Add(s);
                    foreach (int n in new[] { s % 100 > 0 ? s - 1 : -1, s % 100 < 99 ? s + 1 : -1, s - 100, s + 100 })
                        if (n >= 0 && n < plan.Cells.Length && plan.Cells[n] == CavePlan.Exit && seen.Add(n)) queue.Enqueue(n);
                }
                yield return group;
            }
        }

        /// <summary>Rock hexes beside walkable ones always block, so nobody walks into the rock.</summary>
        private static void AddBlockers(FalloutMap map, int elevation, ProtoDatabase db, HashSet<int> open)
        {
            ProtoInfo blocker = WallBlockers.FindBlockerProto(db);
            if (blocker == null) return;
            var taken = new HashSet<int>(map.Objects[elevation].Where(o => o.Tile >= 0 && (o.ObjectType == ObjectType.Wall || BuildingTemplate.IsBlocker(db, o.Pid))).Select(o => o.Tile));
            foreach (int s in open.ToList())
                foreach (int t in CaveBrush.HexesOfSquare(s))
                    foreach (int n in HexLattice.Ring1(t))
                        if (n >= 0 && n < MapConstants.HexCount && !open.Contains(CaveBrush.SquareOf(n)) && taken.Add(n))
                            map.Objects[elevation].Add(MapObjectFactory.CreateFromProto(map, blocker, n, elevation, 0, false));
        }

        /// <summary>A free walkable hex close to an exit, but not on or beside an exit grid.</summary>
        private static int FindStart(FalloutMap map, int elevation, ProtoDatabase db, HashSet<int> open, CavePlan plan)
        {
            var busy = new HashSet<int>(map.Objects[elevation].Where(o => o.Tile >= 0 && (o.ObjectType == ObjectType.Wall || o.ObjectType == ObjectType.Scenery || BuildingTemplate.IsBlocker(db, o.Pid) || PidUtil.IsExitGrid(o.Pid))).Select(o => o.Tile));
            List<int> exits = WaysIn(map, elevation, plan).ToList();
            var exitSquares = new HashSet<int>(exits.Select(CaveBrush.SquareOf));
            var nearExit = new HashSet<int>(exits.SelectMany(HexLattice.Ring1));
            HashSet<int> walk = MainPiece(map, elevation, CaveCheck.Blocked(map, elevation, db), plan);
            Func<int, int> distance = s => exitSquares.Count == 0 ? 0 : exitSquares.Min(e => Math.Max(Math.Abs(e % 100 - s % 100), Math.Abs(e / 100 - s / 100)));
            foreach (int s in open.Where(s => !exitSquares.Contains(s)).OrderBy(s => distance(s) < 2 ? 99 : distance(s)))
                foreach (int t in CaveBrush.HexesOfSquare(s))
                    if (!busy.Contains(t) && !nearExit.Contains(t) && (walk.Count == 0 || walk.Contains(t))) return t;
            return -1;
        }
    }
}
