using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Finds what goes wrong in a generated cave, as numbers: places the player can walk into the rock, painted cells
    /// that cannot be reached, floor hidden under dark rock tops, and loose cliff pieces standing on their own.
    /// </summary>
    public sealed class CaveCheck
    {
        public int Reachable, RockLeaks, UnreachedCells, CoveredFloor, LooseWalls, BareEdges, WallsInFloor;
        public readonly List<int> LeakHexes = new List<int>(), CoveredHexes = new List<int>(), LooseHexes = new List<int>();

        public int Problems { get { return RockLeaks + UnreachedCells + CoveredFloor + LooseWalls + BareEdges + WallsInFloor; } }

        public override string ToString()
        {
            return "walk into rock " + RockLeaks + ", unreachable cells " + UnreachedCells + ", floor under dark rock " + CoveredFloor + ", loose cliff pieces " + LooseWalls + ", bare floor edges " + BareEdges + ", cliffs standing in the floor " + WallsInFloor + " (" + Reachable + " hexes walkable)";
        }

        /// <summary>Where the player may be: painted floor, the entrances (their outside part included), and one cell (four squares) around them, where the copied cave has its own natural edge.</summary>
        public static HashSet<int> Allowed(CavePlan plan, int margin = 4)
        {
            var core = new HashSet<int>(Enumerable.Range(0, 10000).Where(s => plan.Cells[s] != CavePlan.Rock));
            foreach (CavePlan.Entrance e in plan.Entrances) foreach (var s in e.Footprint()) if (s.x >= 0 && s.y >= 0 && s.x < 100 && s.y < 100) core.Add(s.y * 100 + s.x);
            var allowed = new HashSet<int>();
            foreach (int s in core)
                for (int dy = -margin; dy <= margin; dy++)
                    for (int dx = -margin; dx <= margin; dx++)
                    {
                        int x = s % 100 + dx, y = s / 100 + dy;
                        if (x >= 0 && y >= 0 && x < 100 && y < 100) allowed.Add(y * 100 + x);
                    }
            return allowed;
        }

        /// <summary>Hexes a critter cannot stand on: walls, blocking scenery and blockers.</summary>
        public static HashSet<int> Blocked(FalloutMap map, int elevation, ProtoDatabase db)
        {
            return new HashSet<int>(map.Objects[elevation].Where(o => o.Tile >= 0 && (o.ObjectType == ObjectType.Wall || BuildingTemplate.IsBlocker(db, o.Pid)
                || (o.ObjectType == ObjectType.Scenery && (o.Flags & 0x10) == 0))).Select(o => o.Tile));
        }

        /// <summary>Every hex that can be walked to from a hex.</summary>
        public static HashSet<int> Walk(int from, HashSet<int> blocked)
        {
            var seen = new HashSet<int>();
            if (from < 0 || blocked.Contains(from)) return seen;
            var queue = new Queue<int>();
            seen.Add(from);
            queue.Enqueue(from);
            while (queue.Count > 0)
                foreach (int n in HexLattice.Ring1(queue.Dequeue()))
                    if (n >= 0 && n < MapConstants.HexCount && !blocked.Contains(n) && seen.Add(n)) queue.Enqueue(n);
            return seen;
        }

        public static CaveCheck Run(FalloutMap map, int elevation, ProtoDatabase db, GameArt art, CavePlan plan, IEnumerable<int> darkPids)
        {
            var check = new CaveCheck();
            var blocked = Blocked(map, elevation, db);
            HashSet<int> walk = Walk(map.EnteringTile, blocked);
            check.Reachable = walk.Count;
            HashSet<int> near = Allowed(plan);
            foreach (int h in walk) if (!near.Contains(CaveBrush.SquareOf(h))) { check.RockLeaks++; if (check.LeakHexes.Count < 50) check.LeakHexes.Add(h); }
            var walkSquares = new HashSet<int>(walk.Select(CaveBrush.SquareOf));
            for (int gy = 0; gy < CavePlan.Grid; gy++)
                for (int gx = 0; gx < CavePlan.Grid; gx++)
                {
                    int floor = 0, reached = 0;
                    for (int y = 0; y < CavePlan.CellSize; y++)
                        for (int x = 0; x < CavePlan.CellSize; x++)
                        {
                            int s = (gy * CavePlan.CellSize + y) * 100 + gx * CavePlan.CellSize + x;
                            if (plan.Cells[s] == CavePlan.Floor) floor++;
                            if (walkSquares.Contains(s)) reached++;
                        }
                    if (floor * 2 >= CavePlan.CellSize * CavePlan.CellSize && reached == 0) check.UnreachedCells++;
                }
            if (art != null)
            {
                var dark = new HashSet<int>(darkPids ?? Enumerable.Empty<int>());
                foreach (MapObject o in map.Objects[elevation].Where(o => o.Tile >= 0 && dark.Contains(o.Pid)))
                    foreach (int h in Under(o, art, walk)) { check.CoveredFloor++; if (check.CoveredHexes.Count < 50) check.CoveredHexes.Add(h); }
            }
            // Cliff pieces are drawn in strips that stand side by side; one with no other cliff piece within two hexes is loose.
            var walls = map.Objects[elevation].Where(o => o.Tile >= 0 && o.ObjectType == ObjectType.Wall && !BuildingTemplate.IsBlocker(db, o.Pid)).ToList();
            var wallHexes = new HashSet<int>(walls.Select(o => o.Tile));
            foreach (MapObject w in walls)
            {
                bool alone = !HexLattice.Ring1(w.Tile).Concat(HexLattice.Ring1(w.Tile).SelectMany(HexLattice.Ring1)).Any(n => n != w.Tile && wallHexes.Contains(n));
                if (alone) { check.LooseWalls++; if (check.LooseHexes.Count < 50) check.LooseHexes.Add(w.Tile); }
            }
            check.BareEdges = CountBareEdges(map, elevation, walk, db);
            var walkSq = new HashSet<int>(walk.GroupBy(CaveBrush.SquareOf).Where(g => g.Count() >= 2).Select(g => g.Key));
            check.WallsInFloor = walls.Count(w => CaveGenerator.Splits(CaveBrush.SquareOf(w.Tile), walkSq));
            return check;
        }

        /// <summary>
        /// Walkable floor squares next to a rock square with no cliff, boulder or wall standing on either: there the square
        /// edge of the floor tiles shows. The original caves always hide that edge.
        /// </summary>
        public static int CountBareEdges(FalloutMap map, int elevation, HashSet<int> walk, ProtoDatabase db)
        {
            var walkSquares = new HashSet<int>(walk.GroupBy(CaveBrush.SquareOf).Where(g => g.Count() >= 2).Select(g => g.Key));
            var dressed = new HashSet<int>(map.Objects[elevation].Where(o => o.Tile >= 0 && (o.ObjectType == ObjectType.Wall || o.ObjectType == ObjectType.Scenery) && !BuildingTemplate.IsBlocker(db, o.Pid) && (o.Flags & 0x01) == 0).Select(o => CaveBrush.SquareOf(o.Tile)));
            int bare = 0;
            foreach (int s in walkSquares)
                foreach (int n in new[] { s % 100 > 0 ? s - 1 : -1, s % 100 < 99 ? s + 1 : -1, s - 100, s + 100 })
                {
                    if (n < 0 || n >= 10000 || CaveBrush.HexesOfSquare(n).Any(walk.Contains)) continue;
                    if (!dressed.Contains(s) && !dressed.Contains(n)) bare++;
                }
            return bare;
        }

        /// <summary>Small spots of rock top that can be seen between the floor and a cliff, close to where people walk.</summary>
        public static int DarkSpots(FalloutMap map, int elevation, ProtoDatabase db, GameArt art, HashSet<int> rock, HashSet<int> walk)
        {
            return Seen(map, elevation, db, art, rock, out _).SmallPatches(false, CaveBrush.Around(walk.Select(CaveBrush.SquareOf).Distinct(), 2), 40).Count;
        }

        private static CavePicture Seen(FalloutMap map, int elevation, ProtoDatabase db, GameArt art, HashSet<int> rock, out List<int> squares)
        {
            var picture = new CavePicture();
            squares = Enumerable.Range(0, 10000).Where(s => { int t = (int)(map.Tiles[elevation][s] & 0x0FFF); return t > 1 && !rock.Contains(t); }).ToList();
            foreach (int s in squares) picture.AddFloor(s);
            foreach (MapObject o in map.Objects[elevation].Where(o => o.Tile >= 0 && (o.ObjectType == ObjectType.Wall || o.ObjectType == ObjectType.Scenery) && !BuildingTemplate.IsBlocker(db, o.Pid) && !BuildingTemplate.IsHiddenWall(o.Pid)))
                picture.AddObject(o, o.Tile, art);
            return picture;
        }

        /// <summary>Patches of floor that show on top of the rock, where nobody can stand, such as on a pillar of rock in a room.</summary>
        public static int FloorOnRock(FalloutMap map, int elevation, ProtoDatabase db, GameArt art, HashSet<int> rock, HashSet<int> walk)
        {
            CavePicture picture = Seen(map, elevation, db, art, rock, out List<int> squares);
            var stand = new HashSet<int>();
            foreach (int s in walk.Select(CaveBrush.SquareOf).Distinct()) CavePicture.Diamond(s, p => stand.Add(p));
            return picture.SmallPatches(true, squares, 150, 9000).Count(p => !p.Pixels.Any(stand.Contains));
        }

        /// <summary>The walkable hexes whose centre lies under a solid pixel of an object.</summary>
        public static IEnumerable<int> Under(MapObject o, GameArt art, HashSet<int> walk)
        {
            FrmFrame f = art.GetObjectFrame(o.Fid, o.Rotation, o.Frame);
            if (f == null || f.Pixels == null) yield break;
            MapScenePainter.HexCenter(o.Tile, out float cx, out float cy);
            float left = cx + f.ArtOffsetX + f.OffsetX + o.X - f.Width * 0.5f, top = cy + f.ArtOffsetY + f.OffsetY + o.Y - f.Height + 1f;
            int hx = BuildingGeometry.Hx(o.Tile), hy = BuildingGeometry.Hy(o.Tile);
            for (int dy = -14; dy <= 4; dy++)
                for (int dx = -8; dx <= 8; dx++)
                {
                    int x = hx + dx, y = hy + dy;
                    if (x < 0 || y < 0 || x >= 200 || y >= 200) continue;
                    int t = BuildingGeometry.Tile(x, y);
                    if (!walk.Contains(t)) continue;
                    MapScenePainter.HexCenter(t, out float px, out float py);
                    int ix = (int)(px - left), iy = (int)(py - top);
                    if (ix >= 0 && iy >= 0 && ix < f.Width && iy < f.Height && f.Pixels[iy * f.Width + ix] != 0) yield return t;
                }
        }
    }
}
