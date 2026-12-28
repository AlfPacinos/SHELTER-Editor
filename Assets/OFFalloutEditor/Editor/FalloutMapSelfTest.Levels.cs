using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Basements and upper floors for houses: walls, links both ways, walkable ground, and what the tool refuses.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static FalloutMap HouseMap(BuildingTemplate style, ProtoDatabase db, int w, int h, FalloutGame game = FalloutGame.Fallout2)
        {
            var map = FalloutMap.CreateNew("FLOORS.MAP", game);
            map.EnsureElevation(0);
            map.EnteringTile = BuildingGeometry.Tile(60, 60);
            style.Stamp(map, 0, db, 91, 91, 91 + w - 1, 91 + h - 1);
            return map;
        }

        /// <summary>What is wrong with a new floor; empty when it is right.</summary>
        private static string FloorFaults(FalloutMap map, int from, BuildingLevels made, ProtoDatabase db)
        {
            if (!made.Result.Done) return made.Result.Message;
            var bad = new List<string>();
            bool there = MapLink.TryRead(made.Here, db, map.Version, out MapLink a), back = MapLink.TryRead(made.There, db, map.Version, out MapLink b);
            if (!there || a.Level != made.Level || a.Hex != made.Arrival || !a.StaysOn(-1)) bad.Add("the way there");
            if (!back || b.Level != from || !b.StaysOn(-1)) bad.Add("the way back");
            foreach (var (level, hex, piece) in new[] { (made.Level, a.Hex, made.There), (from, b.Hex, made.Here) })
            {
                HashSet<int> walk = CaveCheck.Walk(hex, LinkBack.Closed(map, level, db));
                if (walk.Count < 12 || !HexLattice.Ring1(piece.Tile).Any(walk.Contains)) bad.Add("nobody can reach the way on level " + level);
                if (level == made.Level && walk.Count > made.Result.W * made.Result.H) bad.Add("the new floor is open to the outside");
                if (!LinkBack.HasFloor(map, level, hex)) bad.Add("no floor on level " + level);
            }
            if (map.Tiles[made.Level].Any(v => ((v >> 16) & 0x0FFF) > MapConstants.NoTile)) bad.Add("a roof over the new floor");
            return string.Join(", ", bad);
        }

        private static void TestHouseLevels(List<BuildingTemplate> styles, ProtoDatabase db, GameArt art)
        {
            var faults = new List<string>();
            foreach (BuildingTemplate style in styles.Where(s => !s.IsTent))
                foreach (var (w, h) in new[] { (23, 19), (9, 9), (9, 31) })
                    foreach (bool basement in new[] { true, false })
                    {
                        FalloutMap map = HouseMap(style, db, w, h);
                        BuildingLevels made = BuildingLevels.Add(map, 0, db, art, styles, BuildingGeometry.Tile(91 + w / 2, 91 + h / 2), basement, -1);
                        string fault = FloorFaults(map, 0, made, db);
                        if (fault.Length > 0) faults.Add(style.Kit.Key + " " + w + "x" + h + (basement ? " basement: " : " upper floor: ") + fault);
                    }
            Check(faults.Count == 0, "House levels: every style gets a basement and an upper floor, with a way there and back (" + string.Join("; ", faults.Take(4)) + ")");

            BuildingTemplate brick = styles.First(s => s.Kit != null && s.Kit.Key == "brick");
            FalloutMap m = HouseMap(brick, db, 23, 19);
            brick.Stamp(m, 0, db, 131, 91, 153, 109);
            int one = BuildingGeometry.Tile(100, 100), two = BuildingGeometry.Tile(140, 100);
            BuildingLevels first = BuildingLevels.Add(m, 0, db, art, styles, one, true, -1), second = BuildingLevels.Add(m, 0, db, art, styles, two, true, -1);
            Check(first.Level == 1 && second.Level == 1 && FloorFaults(m, 0, first, db) == "" && FloorFaults(m, 0, second, db) == "",
                "House levels: the basements of two houses share a level");
            Check(first.Here.Pid == 0x02000164 && first.There.Pid == 0x0200015C, "House levels: a large house gets stairs");
            int count = m.Objects.Sum(l => l.Count);
            bool again = BuildingLevels.Add(m, 0, db, art, styles, one, true, -1).Result.Done;
            Check(!again && m.Objects.Sum(l => l.Count) == count, "House levels: a house gets one basement, and a refusal changes nothing");
            BuildingLevels up = BuildingLevels.Add(m, 0, db, art, styles, two, false, -1);
            Check(FloorFaults(m, 0, up, db) == "" && up.Level == 2, "House levels: a house has a basement and an upper floor (" + up.Result.Message + ")");
            string full = BuildingLevels.Add(m, 1, db, art, styles, BuildingGeometry.Tile(100, 100), true, -1).Result.Message;
            Check(full.Contains("No level is free"), "House levels: with three levels in use there is no fourth (" + full + ")");
            string wrong = BuildingLevels.Add(m, 1, db, art, styles, BuildingGeometry.Tile(100, 100), false, -1).Result.Message;
            Check(wrong.Contains("way up already, to elevation 0"), "House levels: a basement gets no upper floor (" + wrong + ")");
            string outside = BuildingLevels.Add(m, 0, db, art, styles, BuildingGeometry.Tile(60, 60), true, -1).Result.Message;
            Check(outside.Contains("not inside a closed house"), "House levels: a click outside says what to do (" + outside + ")");
            FalloutMap deep = HouseMap(brick, db, 23, 19);
            BuildingLevels under = BuildingLevels.Add(deep, 0, db, art, styles, one, true, -1);
            BuildingLevels below = BuildingLevels.Add(deep, under.Level, db, art, styles, BuildingGeometry.Tile(98, 104), true, -1);
            Check(FloorFaults(deep, under.Level, below, db) == "" && below.Level == 2, "House levels: a basement below a basement (" + below.Result.Message + ")");
            FalloutMap high = HouseMap(brick, db, 23, 19);
            BuildingLevels over = BuildingLevels.Add(high, 0, db, art, styles, one, false, -1);
            BuildingLevels top = BuildingLevels.Add(high, over.Level, db, art, styles, BuildingGeometry.Tile(98, 104), false, -1);
            Check(FloorFaults(high, over.Level, top, db) == "" && top.Level == 2, "House levels: two upper floors (" + top.Result.Message + ")");
            var errors = MapValidator.Validate(m, new CompatibilityOptions(), db).Where(i => i.Severity == IssueSeverity.Error).Select(i => i.Message).ToList();
            Check(!errors.Any(), "House levels: the map check finds no errors (" + string.Join("; ", errors.Take(3)) + ")");
            // A house in a walled yard: the yard is closed ground too, but not a room.
            FalloutMap yard = HouseMap(brick, db, 23, 19);
            for (int x = 71; x <= 171; x++)
                for (int y = 71; y <= 151; y++)
                    if (x == 71 || x == 171 || y == 71 || y == 151) yard.Objects[0].Add(new MapObject { Pid = BuildingTemplate.HiddenWallPid, Tile = BuildingGeometry.Tile(x, y) });
            BuildingFootprint inYard = BuildingFootprint.Find(yard, 0, db, styles, one);
            Check(inYard.Problem == null && inYard.W == 23 && inYard.H == 19, "House levels: a house in a closed yard is found without the yard (" + inYard.Problem + inYard.W + ")");
            TestLevelTool(styles, brick, db, art);
        }

        private static void TestLevelTool(List<BuildingTemplate> styles, BuildingTemplate brick, ProtoDatabase db, GameArt art)
        {
            FalloutMap map = HouseMap(brick, db, 23, 19);
            using (var hand = new EditorHand(map, db, art))
            {
                hand.Set("buildingStyles", styles);
                int before = hand.Map.Objects.Sum(l => l.Count);
                hand.SetTool("Basement");
                hand.Call("ClickAddLevel", BuildingGeometry.Tile(100, 100));
                bool shown = hand.Get<int>("activeElevation") == 1 && hand.Map.HasElevation(1);
                hand.Undo();
                Check(shown && !hand.Map.HasElevation(1) && hand.Map.Objects.Sum(l => l.Count) == before && hand.Get<int>("activeElevation") == 0,
                    "House levels: the tool shows the new basement, and one Undo takes it away (" + hand.Status + ")");
                hand.SetTool("Upstairs");
                hand.Call("ClickAddLevel", BuildingGeometry.Tile(100, 100));
                Check(hand.Map.HasElevation(1) && hand.Status.StartsWith("Added an upper floor"), "House levels: after Undo the next floor is built (" + hand.Status + ")");
            }
        }
    }
}
