using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        /// <summary>Sand squares that touch cave floor without an edge tile of the game between them.</summary>
        private static int HardSandEdges(FalloutMap map, ProtoDatabase db, CaveBrush caves)
        {
            int Kind(int s)
            {
                int t = (int)(map.Tiles[0][s] & 0x0FFF);
                if (t <= MapConstants.NoTile) return 0; // Past the end of the map.
                string n = (db.TileNames[t] ?? "").ToLowerInvariant();
                return n.StartsWith("edg") ? 1 : caves.RockTiles.Contains(t) || n.StartsWith("cav4012") || n.StartsWith("cav4013") || n.StartsWith("cav4014") || n.StartsWith("cav4015") || n.StartsWith("cav4016") || n.StartsWith("cav4017") ? 0 : 2;
            }
            int hard = 0;
            for (int s = 0; s < 9900; s++)
                foreach (int n in new[] { s % 100 < 99 ? s + 1 : s, s + 100 })
                    if (Kind(s) + Kind(n) == 3 && Kind(s) != 0 && Kind(n) != 0) hard++;
            return hard;
        }

        private static CavePlan PlanBeside(CaveMouth mouth)
        {
            var plan = new CavePlan();
            for (int y = 8; y <= 11; y++) for (int x = 8; x <= 11; x++) plan.PaintCells(x, y, 1, CavePlan.Floor);
            int x0 = mouth.Dir == 0 ? 39 - mouth.Squares.Max(s => s.dx) : mouth.Dir == 1 ? 60 - mouth.Squares.Min(s => s.dx) : 50;
            int y0 = mouth.Dir == 2 ? 39 - mouth.Squares.Max(s => s.dy) : mouth.Dir == 3 ? 60 - mouth.Squares.Min(s => s.dy) : 50;
            plan.PlaceEntrance(mouth, x0, y0);
            return plan;
        }

        /// <summary>The ground of every entrance: sand up to a straight seam of edge tiles, no dark spots at the cliffs, and exit grids that can be reached.</summary>
        private static void TestCaveMouthGround(ProtoDatabase db, GameArt art, CaveBrush caves)
        {
            List<CaveMouth> strips = caves.Mouths.Where(m => m.Way == null).ToList();
            Check(strips.Count(m => m.HasSand) >= 10 && strips.Where(m => m.HasSand).All(m => m.Dir <= 1), "Cave mouths: " + strips.Count(m => m.HasSand) + " of them lead out over sand, as in the game");
            CaveBrush.Style style = caves.Styles.First(s => s.Maps.Contains("CAVE6"));
            CaveGenerator.Kit kit = CaveGenerator.PrepareModules(caves, style, db);
            string bad = "";
            int spots = 0, walked = 0, bare = 0;
            foreach (CaveMouth mouth in strips)
            {
                CavePlan plan = PlanBeside(mouth);
                var map = FalloutMap.CreateNew("MOUTH.MAP", FalloutGame.Fallout2);
                CaveGenerator.Generate(map, 0, db, kit, plan, 5, null, out int start, art);
                HashSet<int> walk = CaveCheck.Walk(start, CaveCheck.Blocked(map, 0, db));
                List<int> grids = map.Objects[0].Where(o => PidUtil.IsExitGrid(o.Pid)).Select(o => o.Tile).ToList();
                CaveCheck c = CaveCheck.Run(map, 0, db, art, plan, style.DarkPids);
                bool sand = map.Tiles[0].Any(t => (db.TileNames[(int)(t & 0x0FFF)] ?? "").StartsWith("edg", System.StringComparison.OrdinalIgnoreCase));
                int hard = HardSandEdges(map, db, caves);
                if (sand != mouth.HasSand || hard > 0 || grids.Count < 5 || !grids.All(walk.Contains) || c.UnreachedCells > 0 || c.RockLeaks > 0)
                    bad += mouth.Label + ": sand " + sand + ", hard edges " + hard + ", " + grids.Count(g => !walk.Contains(g)) + " of " + grids.Count + " exit grids cut off, " + c + "; ";
                spots += CaveCheck.DarkSpots(map, 0, db, art, caves.RockTiles, walk);
                walked += walk.Count;
                bare += c.BareEdges;
            }
            Check(bad == "", "Cave mouths: the sand ends at a straight seam of the game's edge tiles, and every exit grid can be reached " + bad);
            // The original caves have about 2 dark spots and 7 bare edges for every 1000 walkable hexes.
            Check(spots * 1000 <= walked && bare * 1000 <= 7 * walked, "Cave mouths: no more dark spots and bare edges than the original caves (" + spots + " spots and " + bare + " bare edges in " + walked + " hexes)");
        }

        /// <summary>Pillars of rock left in a room keep their dark top: no floor shows on it.</summary>
        private static void TestCaveIslands(ProtoDatabase db, GameArt art, CaveBrush caves)
        {
            string bad = "";
            CaveBrush.Style style = caves.Styles.First(s => s.Maps.Contains("CAVE3 e1"));
            CaveGenerator.Kit kit = CaveGenerator.PrepareModules(caves, style, db);
            foreach (var (h, seed) in new[] { (1, 6), (2, 8), (2, 3) })
            {
                var plan = new CavePlan();
                for (int y = 5; y <= 13; y++) for (int x = 5; x <= 13; x++) if (x != 8 || y < 8 || y >= 8 + h) plan.PaintCells(x, y, 1, CavePlan.Floor);
                plan.PlaceEntrance(caves.Mouths.First(m => m.Way != null), 32, 32);
                var map = FalloutMap.CreateNew("ISLAND.MAP", FalloutGame.Fallout2);
                CaveGenerator.Generate(map, 0, db, kit, plan, seed, null, out int start, art);
                HashSet<int> walk = CaveCheck.Walk(start, CaveCheck.Blocked(map, 0, db));
                int floor = CaveCheck.FloorOnRock(map, 0, db, art, caves.RockTiles, walk);
                if (floor > 0 || walk.Count < 1000) bad += h + " cells, seed " + seed + ": " + floor + " patches of floor on the rock, " + walk.Count + " hexes; ";
            }
            Check(bad == "", "Caves: a pillar of rock in a room keeps its dark top " + bad);
        }

        /// <summary>Plans nobody drew with care, over all the styles: rooms, tunnels and entrances that lie as they fall.</summary>
        private static void TestRandomCaves(ProtoDatabase db, GameArt art, CaveBrush caves)
        {
            string bad = "";
            int walked = 0, bare = 0, spots = 0, count = 0;
            for (int i = 0; i < caves.Styles.Count; i += 2)
            {
                CaveBrush.Style style = caves.Styles[i];
                var random = new System.Random(300 + i);
                var plan = new CavePlan();
                int x = 8, y = 8;
                for (int room = 0; room < 3; room++)
                {
                    plan.PaintCells(x, y, 2 + random.Next(3), CavePlan.Floor);
                    int tx = 4 + random.Next(9), ty = 4 + random.Next(9);
                    while (x != tx) { x += System.Math.Sign(tx - x); plan.PaintCells(x, y, 1, CavePlan.Floor); }
                    while (y != ty) { y += System.Math.Sign(ty - y); plan.PaintCells(x, y, 1, CavePlan.Floor); }
                }
                CaveMouth mouth = caves.Mouths.Where(m => m.Way == null).ElementAt(i / 2 % 17);
                plan.PlaceEntrance(mouth, mouth.Dir == 0 ? 10 : 84, 50);
                var map = FalloutMap.CreateNew("RANDOM.MAP", FalloutGame.Fallout2);
                CaveGenerator.Generate(map, 0, db, CaveGenerator.PrepareModules(caves, style, db), plan, i + 1, null, out int start, art);
                HashSet<int> walk = CaveCheck.Walk(start, CaveCheck.Blocked(map, 0, db));
                CaveCheck c = CaveCheck.Run(map, 0, db, art, plan, style.DarkPids);
                int cut = map.Objects[0].Count(o => PidUtil.IsExitGrid(o.Pid) && !walk.Contains(o.Tile));
                if (start < 0 || c.UnreachedCells > 0 || c.LooseWalls > 0 || cut > 0) bad += style.Label + " with " + mouth.Label + ": start " + start + ", " + cut + " exit grids cut off, " + c + "; ";
                walked += walk.Count;
                bare += c.BareEdges;
                spots += CaveCheck.DarkSpots(map, 0, db, art, caves.RockTiles, walk);
                count++;
            }
            Check(count >= 10 && bad == "", "Caves: " + count + " careless plans in different styles, all of each can be walked " + bad);
            Check(bare * 1000 <= 7 * walked && spots * 1000 <= walked, "Caves: careless plans have no more faults than the original caves (" + bare + " bare edges and " + spots + " dark spots in " + walked + " hexes)");
        }
    }
}
