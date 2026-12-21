using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        /// <summary>Plans two rooms, a tunnel and an exit, generates the cave in a few styles and renders it.</summary>
        private static void TestCavePlanner(ProtoDatabase db, GameArt art, CaveBrush caves)
        {
            Lines.Add("INFO cave mouths: " + string.Join(", ", caves.Mouths.Select(m => m.Source + " dir " + m.Dir + " (" + m.Squares.Count + " squares)")));
            Check(caves.Mouths.Any(m => m.Source.StartsWith("V13ENT")) && caves.Mouths.Any(m => m.Source.StartsWith("BROKEN2")) && caves.Mouths.Any(m => m.Source.StartsWith("TRIBE02")),
                "Cave mouths are learned from V13ENT, the Broken Hills mine and the Umbra cave (" + caves.Mouths.Count + ")");
            Check(caves.Mouths.SelectMany(m => m.Squares).SelectMany(s => s.objects).Where(o => PidUtil.IsExitGrid(o.Pid)).All(o => o.Data[1] == -2), "Cave mouths lead to the world map, not through a vault door");
            foreach (string s in caves.Styles.Select(s => s.Label)) Lines.Add("INFO cave style " + s);
            var plan = new CavePlan();
            Check(plan.Problems().Count == 2, "An empty cave plan cannot be generated: " + string.Join(" ", plan.Problems()));
            // Two rooms of 3 x 3 cells, a tunnel one cell wide, and the first entrance at the end of a tunnel going down.
            plan.PaintCells(10, 11, 3, CavePlan.Floor);
            plan.PaintCells(15, 13, 3, CavePlan.Floor);
            for (int gx = 10; gx <= 15; gx++) plan.PaintCells(gx, 12, 1, CavePlan.Floor);
            for (int gy = 6; gy <= 10; gy++) plan.PaintCells(10, gy, 1, CavePlan.Floor);
            Check(plan.Count(CavePlan.Floor) % 16 == 0, "The cave planner brush fills whole cells of 4 x 4 squares");
            CaveMouth mouth = caves.Mouths.FirstOrDefault(m => m.Dir == 2) ?? caves.Mouths.First();
            CavePlan.Entrance placed = plan.PlaceEntrance(mouth, 41, 22);
            plan.PaintCells(10, 6, 1, CavePlan.Floor);
            Check(placed.Footprint().Where(s => s.open).All(s => plan.Get(s.x, s.y) == CavePlan.Exit), "A placed entrance marks its opening, and floor painting does not cover it");
            Check(plan.Problems().Count == 0 && plan.CutOffCells() == 0, "A plan with floor and an exit is ready (" + plan.Count(CavePlan.Floor) + " floor cells, " + plan.CutOffCells() + " cut off)");
            var removed = new CavePlan();
            removed.PlaceEntrance(mouth, 50, 50);
            Check(removed.RemoveEntranceAt(50, 50) && removed.Count(CavePlan.Exit) == 0 && removed.Entrances.Count == 0, "Erasing an entrance removes it and its opening");
            foreach (CaveBrush.Style style in caves.Styles.Where(s => s.Maps.Any(m => m == "CAVE6" || m == "V13ENT" || m.StartsWith("BROKEN2") || m.StartsWith("TRIBE02") || m.StartsWith("DESRT13"))).Take(6))
            {
                var map = FalloutMap.CreateNew("CAVEPLAN.MAP", FalloutGame.Fallout2);
                CaveGenerator.Kit kit = CaveGenerator.Prepare(style);
                string report = CaveGenerator.Generate(map, 0, db, kit, plan, 7, null, out int start);
                Lines.Add("INFO " + report);
                Check(report.Contains("1 cave mouth"), "Cave planner (" + style.Label + "): the chosen entrance (" + mouth.Label + ") is copied in");
                var blocked = new HashSet<int>(map.Objects[0].Where(o => o.ObjectType == ObjectType.Wall || BuildingTemplate.IsBlocker(db, o.Pid)).Select(o => o.Tile));
                int grids = map.Objects[0].Count(o => PidUtil.IsExitGrid(o.Pid));
                bool startOk = start >= 0 && map.EnteringTile == start && !blocked.Contains(start);
                Check(grids > 0 && startOk && map.Objects[0].Any(o => o.ObjectType == ObjectType.Wall && !BuildingTemplate.IsBlocker(db, o.Pid)), "Cave planner (" + style.Label + "): cave walls, " + grids + " exit grids and a free start hex");
                var errors = MapValidator.Validate(map, CompatibilityOptions.None, db, null).Where(i => i.Severity == IssueSeverity.Error).ToList();
                Check(errors.Count == 0, "Cave planner (" + style.Label + "): the generated map has no errors" + (errors.Count > 0 ? ": " + errors[0].Message : ""));
                int mid = CaveBrush.HexesOfSquare(44 * 100 + 50).First();
                SaveBuildingShot(map, art, "caveplan_" + style.Maps.First().Replace(' ', '_'), BuildingGeometry.Hx(mid), BuildingGeometry.Hy(mid), 0.45f, false);
            }
        }
    }
}
