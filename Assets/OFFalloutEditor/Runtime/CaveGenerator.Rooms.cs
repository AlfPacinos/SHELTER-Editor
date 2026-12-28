using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>A cave of modules: they give the shape of the rooms, their floor and what stands in them. One cliff line goes round it all, so no seams show.</summary>
    public static partial class CaveGenerator
    {
        private static string GenerateRooms(FalloutMap map, int elevation, ProtoDatabase db, Kit line, Kit kit, CavePlan plan, int seed, GameArt art, out int start)
        {
            FalloutMap rooms = FalloutMap.CreateNew("ROOMS.MAP", map.Game);
            string report = GenerateBlocks(rooms, 0, db, kit, plan, seed, null, out int from, art, true);
            HashSet<int> blocked = CaveCheck.Blocked(rooms, 0, db);
            HashSet<int> walk = from < 0 ? new HashSet<int>() : CaveCheck.Walk(from, blocked);
            bool Rock(FalloutMap m, int level, int s) { int t = (int)(m.Tiles[level][s] & 0x0FFF); return t <= 1 || kit.RockTiles.Contains(t) || line.RockTiles.Contains(t); }
            var near = CaveBrush.Around(Enumerable.Range(0, 10000).Where(s => plan.Cells[s] != CavePlan.Rock), 4);
            var open = new HashSet<int>(walk.GroupBy(CaveBrush.SquareOf).Where(g => g.Count() >= 2 && near.Contains(g.Key) && !Rock(rooms, 0, g.Key)).Select(g => g.Key));

            // What stands in the rooms counts as floor: it is put back afterwards.
            List<MapObject> things = rooms.Objects[0].Where(o => o.Tile >= 0 && o.ObjectType == ObjectType.Scenery && !BuildingTemplate.IsBlocker(db, o.Pid) && !kit.Style.DarkPids.Contains(o.Pid) && !kit.Style.CliffPids.Contains(o.Pid)
                && HexLattice.Ring1(o.Tile).Count(walk.Contains) >= 4).ToList();
            foreach (MapObject o in things) open.Add(CaveBrush.SquareOf(o.Tile));

            var shape = plan.Clone();
            const int cell = CavePlan.CellSize;
            for (int gy = 0; gy < CavePlan.Grid; gy++)
                for (int gx = 0; gx < CavePlan.Grid; gx++)
                {
                    List<int> squares = Enumerable.Range(0, cell * cell).Select(i => (gy * cell + i / cell) * 100 + gx * cell + i % cell).ToList();
                    // A painted cell that the module left as rock stays as it was painted.
                    if (squares.Count(open.Contains) * 5 < squares.Count * 2) continue;
                    foreach (int s in squares.Where(s => plan.Cells[s] != CavePlan.Exit)) shape.Cells[s] = open.Contains(s) ? CavePlan.Floor : CavePlan.Rock;
                }
            shape.OpenBehind(plan);
            string cliffs = GenerateLine(map, elevation, db, line, kit, shape, seed, out int begin);
            start = begin;

            var floor = new HashSet<int>(open.Where(s => !Rock(map, elevation, s)));
            var mouths = new HashSet<int>(plan.Entrances.SelectMany(e => e.Footprint()).Select(f => f.y * 100 + f.x));
            foreach (int s in floor.Where(s => !mouths.Contains(s))) map.Tiles[elevation][s] = rooms.Tiles[0][s];
            HashSet<int> busy = CaveCheck.Blocked(map, elevation, db);
            int all = start < 0 ? 0 : CaveCheck.Walk(start, busy).Count, kept = 0;
            foreach (MapObject o in things.Where(o => o.Tile != begin && floor.Contains(CaveBrush.SquareOf(o.Tile)) && !mouths.Contains(CaveBrush.SquareOf(o.Tile)) && !busy.Contains(o.Tile) && !HexLattice.Ring1(o.Tile).Any(busy.Contains)))
            {
                // Never in the way: the rest of the cave can still be walked.
                bool solid = (o.Flags & 0x10) == 0;
                if (solid)
                {
                    busy.Add(o.Tile);
                    if (CaveCheck.Walk(start, busy).Count < all - 1) { busy.Remove(o.Tile); continue; }
                    all--;
                }
                MapObject copy = o.Clone();
                copy.Elevation = elevation;
                copy.Id = map.AllocateObjectId();
                map.Objects[elevation].Add(copy);
                kept++;
            }
            return report.Substring(0, Math.Max(0, report.IndexOf(':'))) + " from modules, with " + kept + " things in the rooms. " + cliffs;
        }
    }
}
