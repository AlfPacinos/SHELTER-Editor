using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for buildings that merge where they overlap.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestMerge(ProtoDatabase db, GameArt art, List<BuildingTemplate> styles)
        {
            // Second box against the first (81..111 x 81..107): an L, a T, a plus, one along the same back wall, and one nearly on the same wall.
            var boxes = new (string name, int ax, int ay, int bx, int by)[]
            {
                ("L", 97, 95, 127, 125), ("back left", 65, 65, 91, 91), ("T", 89, 97, 103, 127), ("plus", 91, 67, 101, 121), ("same back wall", 101, 81, 129, 95), ("one step off", 101, 83, 129, 109), ("covering", 77, 77, 115, 111),
            };
            foreach (BuildingTemplate t in styles)
            {
                var problems = new List<string>();
                foreach (var b in boxes)
                {
                    var map = FalloutMap.CreateNew("MERGE.MAP", FalloutGame.Fallout2);
                    BuildingEdit a = t.Stamp(map, 0, db, 81, 81, 111, 107);
                    BuildingTemplates.AddOpening(map, 0, db, styles, BuildingGeometry.Tile(a.X0, a.Y0 + 6), true);
                    BuildingTemplates.AddOpening(map, 0, db, styles, BuildingGeometry.Tile(a.X0 + 8, a.Y0 + a.H - 1), false);
                    BuildingMerge m = BuildingMerge.Find(map, 0, db, styles, t, b.ax, b.ay, b.bx, b.by);
                    if (m == null) { problems.Add(b.name + ": no overlap found"); continue; }
                    BuildingEdit r = m.Draw();
                    string why = MergeProblems(map, db, t, a, r);
                    if (why.Length > 0) problems.Add(b.name + ": " + why);
                    if (b.name == "L" || b.name == "plus" || b.name == "back left" || b.name == "same back wall") SaveBuildingShot(map, art, "merge_" + t.Family + "_" + b.name.Replace(" ", ""), 100, 98, 0.8f, true);
                }
                Check(problems.Count == 0, t.Label + " merges with a building it overlaps, in " + boxes.Length + " ways: one closed outline, one room" + (problems.Count > 0 ? " PROBLEMS " + string.Join("; ", problems) : ""));
            }
            TestMergeRefusals(db, art, styles);
        }

        private static string MergeProblems(FalloutMap map, ProtoDatabase db, BuildingTemplate t, BuildingEdit a, BuildingEdit r, bool mixed = false)
        {
            string foreign = mixed ? "" : Foreign(map, db, t);
            if (foreign.Length > 0) return "foreign pieces " + foreign;
            HashSet<int> blocked = CaveCheck.Blocked(map, 0, db);
            foreach (MapObject o in map.Objects[0]) if (BuildingTemplate.IsDoor(db, o.Pid)) blocked.Add(o.Tile);
            HashSet<int> outside = CaveCheck.Walk(BuildingGeometry.Tile(40, 40), blocked), room = CaveCheck.Walk(BuildingGeometry.Tile(r.X0 + r.W / 2, r.Y0 + r.H / 2), blocked);
            if (outside.Overlaps(room)) return "a gap in the walls";
            // Every hex inside either box is one room now, without a wall left in it.
            int left = 0;
            foreach (BuildingEdit box in new[] { a, r })
                for (int y = box.Y0 + 1; y < box.Y0 + box.H - 1; y++)
                    for (int x = box.X0 + 1; x < box.X0 + box.W - 1; x++) if (!room.Contains(BuildingGeometry.Tile(x, y))) left++;
            if (left > 0) return left + " hexes cut off inside";
            var twice = map.Objects[0].Where(o => o.ObjectType == ObjectType.Wall).GroupBy(o => o.Tile).Count(g => g.Count(o => t.Kit.Draws(o.Pid)) > 1);
            if (twice > 0) return twice + " hexes with two walls";
            var roofs = t.Roof.Count == 0 || mixed ? 0 : room.Count(h => ((map.Tiles[0][BuildingGeometry.SquareOf(BuildingGeometry.Hx(h), BuildingGeometry.Hy(h))] >> 16) & 0x0FFF) <= 1);
            if (roofs > 0) return roofs + " hexes without a roof";
            // No strip of bare ground may show between the floor and a back wall.
            int bare = room.Count(h => t.Floor.Any(f => f > 1) && room.Contains(BuildingGeometry.Tile(BuildingGeometry.Hx(h) - 1, BuildingGeometry.Hy(h))) && room.Contains(BuildingGeometry.Tile(BuildingGeometry.Hx(h) - 2, BuildingGeometry.Hy(h))) && (map.Tiles[0][BuildingGeometry.SquareOf(BuildingGeometry.Hx(h), BuildingGeometry.Hy(h) - 1)] & 0x0FFF) <= 1);
            return bare > 0 ? bare + " hexes with bare ground at the back wall" : "";
        }

        /// <summary>Every style joins every other one, in both orders, and every tent joins every house.</summary>
        private static void TestMergePairs(ProtoDatabase db, GameArt art, List<BuildingTemplate> houses, List<BuildingTemplate> tents)
        {
            List<BuildingTemplate> all = houses.Concat(tents).ToList();
            BuildingTemplate adobe = houses.First(s => s.Family == "adobe");
            var problems = new List<string>();
            int tried = 0;
            for (int i = 0; i < houses.Count; i++)
                foreach (var (first, second) in new[] { (houses[i], houses[(i + 1) % houses.Count]), (houses[i], adobe), (adobe, houses[i]) })
                    foreach (var b in i % 2 == 0 ? new[] { (97, 95, 121, 119), (69, 95, 91, 117) } : new[] { (97, 67, 121, 91), (69, 69, 91, 91) })
                    {
                        var map = FalloutMap.CreateNew("PAIR.MAP", FalloutGame.Fallout2);
                        BuildingEdit a = first.Stamp(map, 0, db, 81, 81, 107, 105), r = BuildingMerge.Find(map, 0, db, all, second, b.Item1, b.Item2, b.Item3, b.Item4)?.Draw();
                        string why = r == null ? "no overlap found" : MergeProblems(map, db, second, a, r, true);
                        tried++;
                        if (why.Length > 0) problems.Add(first.Label + " + " + second.Label + " " + b + ": " + why);
                    }
            Check(problems.Count == 0, "Houses of every style merge with other styles, " + tried + " ways" + (problems.Count > 0 ? " PROBLEMS " + string.Join("; ", problems.Take(8)) : ""));

            problems.Clear();
            tried = 0;
            foreach (BuildingTemplate tent in tents)
                foreach (BuildingTemplate house in houses)
                    foreach (bool tentFirst in new[] { true, false })
                    {
                        // In front of the house, behind it, and at its two sides.
                        var (x, y) = new[] { (91, 105), (91, 75), (111, 91), (77, 91) }[tried++ % 4];
                        var map = FalloutMap.CreateNew("PAIR.MAP", FalloutGame.Fallout2);
                        if (tentFirst) tent.Stamp(map, 0, db, x, y, x, y); else house.Stamp(map, 0, db, 81, 81, 113, 109);
                        BuildingEdit r = tentFirst ? BuildingMerge.Find(map, 0, db, all, house, 81, 81, 113, 109)?.Draw() : BuildingMerge.Find(map, 0, db, all, tent, x, y, x, y)?.Draw();
                        if (r == null) { problems.Add(tent.Label + " + " + house.Label + ": no overlap found"); continue; }
                        if (y != 75 && !CaveCheck.Walk(BuildingGeometry.Tile(97, 95), CaveCheck.Blocked(map, 0, db)).Contains(BuildingGeometry.Tile(x + 4, y + 4))) problems.Add(tent.Label + " + " + house.Label + (tentFirst ? "" : " (tent last)") + ": no way from one into the other");
                        // A third house finds this one again, although the tent leaves it open.
                        if (tried % 8 == 0 && BuildingMerge.Find(map, 0, db, all, houses[0], 103, 99, 127, 123) == null) problems.Add(tent.Label + " + " + house.Label + ": a third house does not merge");
                    }
            Check(tents.Count > 0 && problems.Count == 0, "Tents and houses of every style open into each other, " + tried + " ways" + (problems.Count > 0 ? " PROBLEMS " + string.Join("; ", problems.Take(8)) : ""));
        }

        private static void TestMergeRefusals(ProtoDatabase db, GameArt art, List<BuildingTemplate> styles)
        {
            BuildingTemplate t = styles.First(s => s.Family == "brick"), other = styles.First(s => s.Family == "vault");
            var map = FalloutMap.CreateNew("MERGE.MAP", FalloutGame.Fallout2);
            t.Stamp(map, 0, db, 81, 81, 111, 107);
            Check(BuildingMerge.Find(map, 0, db, styles, t, 121, 81, 141, 101) == null, "A building beside another one does not merge");
            Check(BuildingMerge.Find(map, 0, db, styles, t, 89, 89, 101, 99) == null, "A building drawn whole inside another one stays a room of its own");
            BuildingMerge m = BuildingMerge.Find(map, 0, db, styles, other, 97, 95, 127, 125);
            BuildingEdit r = m == null ? null : m.Draw();
            SaveBuildingShot(map, art, "merge_two_styles", 100, 98, 0.8f, true);
            int brick = map.Objects[0].Count(o => t.Kit.Owns(o.Pid) && !other.Kit.Owns(o.Pid) && !BuildingTemplate.IsHiddenWall(o.Pid)), vault = map.Objects[0].Count(o => other.Kit.Owns(o.Pid));
            Check(r != null && brick > 40 && vault > 40 && !CanEnter(map, db, r, false), "Buildings of two styles merge, and each keeps its own walls");
        }
    }
}
