using System.Linq;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        /// <summary>Every entrance of the list is placed in a small cave: the player can walk from it to all the floor.</summary>
        private static void TestCaveEntrances(ProtoDatabase db, GameArt art, CaveBrush caves)
        {
            var strips = caves.Mouths.Where(m => m.Way == null).ToList();
            var ladders = caves.Mouths.Where(m => m.Way != null).ToList();
            Check(strips.Count >= 15 && Enumerable.Range(0, 4).All(side => strips.Any(m => m.Dir == side)) && ladders.Count >= 3 && caves.Mouths.GroupBy(m => m.Label).All(g => g.Count() == 1),
                "Cave entrances: " + strips.Count + " ways out and " + ladders.Count + " ladders and stairs, each with its own name (" + string.Join(", ", caves.Mouths.Select(m => m.Label)) + ")");
            CaveBrush.Style style = caves.Styles.First(s => s.Maps.Contains("CAVE6"));
            CaveGenerator.Kit kit = CaveGenerator.PrepareModules(caves, style, db);
            string bad = "";
            foreach (CaveMouth mouth in caves.Mouths)
                foreach (bool modules in ladders.Contains(mouth) || mouth == strips[0] ? new[] { false, true } : new[] { false })
                {
                    var plan = new CavePlan();
                    for (int y = 8; y <= 11; y++) for (int x = 8; x <= 11; x++) plan.PaintCells(x, y, 1, CavePlan.Floor);
                    // The entrance lies on the side of the room it opens to; a ladder stands in the room.
                    // A mouth with sand brings its own passage, which starts at the wall of the room.
                    int d = mouth.Dir, ex = mouth.HasSand ? (d == 0 ? 39 - mouth.Squares.Max(s => s.dx) : 60 - mouth.Squares.Min(s => s.dx)) : d == 0 ? 36 : d == 1 ? 63 : 50, ey = d == 2 ? 36 : d == 3 ? 63 : 50;
                    plan.PlaceEntrance(mouth, ex, ey);
                    var map = FalloutMap.CreateNew("CAVEWAY.MAP", FalloutGame.Fallout2);
                    CaveGenerator.Generate(map, 0, db, kit, plan, 3, null, out int start, art, modules);
                    CaveCheck c = CaveCheck.Run(map, 0, db, art, plan, style.DarkPids);
                    int grids = map.Objects[0].Count(o => PidUtil.IsExitGrid(o.Pid));
                    bool way = mouth.Way == null ? grids >= 5 : grids == 0 && map.Objects[0].Count(o => o.Pid == mouth.Way.Pid) == 1;
                    if (mouth.Way != null && way)
                    {
                        MapObject l = map.Objects[0].First(o => o.Pid == mouth.Way.Pid);
                        var walk = CaveCheck.Walk(start, CaveCheck.Blocked(map, 0, db));
                        int place = db.SubtypeOf(l.Pid) == 1 ? 1 : 2;
                        way = HexLattice.Ring1(l.Tile).Any(walk.Contains) && l.Data[place] == -1 && l.Data[3 - place] == 0;
                    }
                    if (!modules && (mouth.Label == "Cave 5 no. 2" || mouth.Label == "Cave 2" || mouth.Label == "Ladder down" || mouth.Label == "Redding tunnel"))
                    {
                        int mid = CaveBrush.HexesOfSquare(5050).First();
                        SaveBuildingShot(map, art, "caveway_" + mouth.Label.Replace(" ", "").Replace(".", ""), BuildingGeometry.Hx(mid), BuildingGeometry.Hy(mid), 0.45f, false);
                    }
                    bool errors = MapValidator.Validate(map, CompatibilityOptions.None, db, null).Any(i => i.Severity == IssueSeverity.Error);
                    if (!way || start < 0 || !modules && (c.UnreachedCells > 0 || c.RockLeaks > 0) || errors) bad += mouth.Label + (modules ? " (modules)" : "") + ": " + grids + " grids, start " + start + ", " + c + (errors ? ", map errors" : "") + "; ";
                }
            foreach (CaveMouth mouth in ladders)
                foreach (bool modules in new[] { false, true })
                {
                    var plan = new CavePlan();
                    plan.PaintCells(9, 9, 4, CavePlan.Floor);
                    plan.PlaceEntrance(mouth, 47, 47);
                    var map = FalloutMap.CreateNew("OLDWAY.MAP", FalloutGame.Fallout1);
                    CaveGenerator.Generate(map, 0, db, kit, plan, 3, null, out _, art, modules);
                    MapObject l = map.Objects[0].First(o => o.Pid == mouth.Way.Pid);
                    if (l.Data[l.Data.Length - 1] != -1 || l.Data.Length != ObjectLayouts.WordCount(l.Pid, db.SubtypeOf(l.Pid), map.Version)) bad += mouth.Label + " in a Fallout 1 map: " + string.Join(",", l.Data) + "; ";
                    else FalloutMapIO.WriteBytes(map, db.SubtypeOf);
                }
            // Modules fill 10 x 10 blocks: tunnels of one 5 x 5 cell along the far halves must still join two ladders.
            var random = new System.Random(5);
            int cut = 0;
            for (int n = 0; n < 12; n++)
            {
                var plan = new CavePlan();
                int x = 3 + random.Next(4), y = 3 + random.Next(4), x0 = x, y0 = y;
                plan.PaintCells(x, y, 1, CavePlan.Floor);
                for (int leg = 0; leg < 5; leg++)
                    for (int i = 0, steps = 2 + random.Next(4), side = leg % 2; i < steps && x < 17 && y < 17; i++) { if (side == 0) x++; else y++; plan.PaintCells(x, y, 1, CavePlan.Floor); }
                plan.PlaceEntrance(ladders[0], x0 * 5 + 2, y0 * 5 + 2);
                plan.PlaceEntrance(ladders[1], x * 5 + 2, y * 5 + 2);
                var map = FalloutMap.CreateNew("TWOWAYS.MAP", FalloutGame.Fallout2);
                CaveGenerator.Generate(map, 0, db, kit, plan, n + 1, null, out int start, art, true);
                var walk = CaveCheck.Walk(start, CaveCheck.Blocked(map, 0, db));
                if (map.Objects[0].Where(o => o.Pid == ladders[0].Way.Pid || o.Pid == ladders[1].Way.Pid).Any(o => !HexLattice.Ring1(o.Tile).Any(walk.Contains))) cut++;
            }
            if (cut > 0) bad += cut + " of 12 caves from modules cut an entrance off; ";
            // A style that borrows its cliffs keeps its own ground.
            CaveBrush.Style vault = caves.Styles.First(s => s.Maps.Contains("V13ENT"));
            CaveGenerator.Kit borrowed = CaveGenerator.PrepareModules(caves, vault, db);
            var room = new CavePlan();
            room.PaintCells(9, 9, 4, CavePlan.Floor);
            room.PlaceEntrance(ladders[0], 47, 47);
            var own = FalloutMap.CreateNew("OWNFLOOR.MAP", FalloutGame.Fallout2);
            CaveGenerator.Generate(own, 0, db, borrowed, room, 3, null, out _, art);
            int main = vault.Samples.Where(s => s.Key == 0).GroupBy(s => s.Floor).OrderByDescending(g => g.Count()).First().Key;
            if (borrowed.LineKit == null || !Enumerable.Range(0, 10000).Any(s => (own.Tiles[0][s] & 0x0FFF) == main)) bad += "the Vault 13 cave lost its own floor; ";
            CaveBrush.Style cellar = caves.Styles.First(s => s.Maps.Contains("ABBASEM"));
            var abbey = FalloutMap.CreateNew("CELLAR.MAP", FalloutGame.Fallout2);
            CaveGenerator.Generate(abbey, 0, db, CaveGenerator.PrepareModules(caves, cellar, db), room, 3, null, out _, art);
            int unseen = abbey.Tiles[0].Select(t => (int)(t & 0x0FFF)).Where(t => t > 1).Distinct().Count(t => { FrmFrame f = art.GetTileFrame(t); return f == null || f.Pixels == null || f.Pixels.All(p => p == 0); });
            if (unseen > 0) bad += "the Abbey cave has ground nobody can see; ";
            Check(bad == "", "Cave entrances: every one lets the player in, and all the floor can be walked " + bad);
        }
    }
}
