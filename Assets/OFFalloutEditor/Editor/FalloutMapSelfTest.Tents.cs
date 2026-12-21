using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for the tents of the Draw building tool.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestTents(GameFileSystem vfs, ProtoDatabase db, GameArt art, TentFinder finder)
        {
            List<BuildingTemplate> tents = finder.Styles();
            Check(tents.Any(t => t.Label.StartsWith("Hide")) && tents.Any(t => t.Label.StartsWith("Rag")),
                "Tents of both kinds are found (" + finder.Found + " in the maps): " + string.Join(", ", tents.Select(t => t.Label + " " + t.W + "x" + t.H + " from " + t.SourceMap + ", " + t.Uses + " copies")));
            foreach (BuildingTemplate t in tents)
            {
                FalloutMap original = FalloutMapIO.ReadBytes(vfs.ReadMapForEdit(t.SourceMap), db.SubtypeOf);
                SaveBuildingShot(original, art, "tent_" + t.Label + "_0orig", t.X0 + t.W / 2, t.Y0 + t.H / 2, 2f, true, t.Elevation);
                var map = FalloutMap.CreateNew("TENT.MAP", FalloutGame.Fallout2);
                BuildingEdit r = t.Stamp(map, 0, db, 101, 101, 130, 104);
                SaveBuildingShot(map, art, "tent_" + t.Label + "_1copy", r.X0 + r.W / 2, r.Y0 + r.H / 2, 2f, true);
                Lines.Add("INFO " + t.Label + " keeps: " + string.Join(", ", t.Cells.Values.SelectMany(c => c).GroupBy(p => db.TryGet(p.Pid, out ProtoInfo i) ? i.Name : "?").Select(g => g.Key + " " + g.Count())));

                Check(r.W == t.W && r.H == t.H && ((r.X0 - t.X0) & 1) == 0 && ((r.Y0 - t.Y0) & 1) == 0 && r.Squares >= 15, t.Label + " keeps its size on any drag: " + r.Message);
                HashSet<int> blocked = CaveCheck.Blocked(map, 0, db), walk = CaveCheck.Walk(BuildingGeometry.Tile(60, 60), blocked);
                int inside = 0, reached = 0;
                for (int y = 2; y < r.H - 3; y++)
                    for (int x = 2; x < r.W - 2; x++)
                    {
                        int hex = BuildingGeometry.Tile(r.X0 + x, r.Y0 + y);
                        if (blocked.Contains(hex)) continue;
                        inside++;
                        if (walk.Contains(hex)) reached++;
                    }
                Check(inside >= 10 && reached == inside, t.Label + " can be entered (" + reached + " of " + inside + " free hexes inside)");
                FalloutMap again = FalloutMapIO.ReadBytes(FalloutMapIO.WriteBytes(map, db.SubtypeOf), db.SubtypeOf);
                Check(again.Objects[0].Count == r.Objects && again.Tiles[0].SequenceEqual(map.Tiles[0]), t.Label + " survives saving and loading");
                BuildingEdit door = BuildingTemplates.AddOpening(map, 0, db, tents, BuildingGeometry.Tile(r.X0 + r.W - 1, r.Y0 + 4), true);
                Check(!door.Done && map.Objects[0].Count == r.Objects, t.Label + " is left alone by Add door");
            }
        }
    }
}
