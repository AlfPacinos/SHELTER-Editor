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
            plan.Paint(40, 44, 7, CavePlan.Floor);
            plan.Paint(62, 54, 5, CavePlan.Floor);
            for (int i = 0; i <= 22; i++) for (int w = 0; w < 3; w++) plan.Set(44 + i, 46 + i / 2 + w, CavePlan.Floor);
            for (int i = 0; i <= 14; i++) for (int w = 0; w < 3; w++) plan.Set(39 + w, 36 - i, CavePlan.Floor);
            for (int i = 0; i <= 14; i++) for (int w = 0; w < 3; w++) plan.Set(61 + w, 59 + i, CavePlan.Floor);
            for (int w = 0; w < 3; w++) { plan.Set(61 + w, 74, CavePlan.Exit); plan.Set(61 + w, 75, CavePlan.Exit); }
            Check(plan.Problems().Count == 0 && plan.CutOffCells() == 0, "A plan with floor and an exit is ready (" + plan.Count(CavePlan.Floor) + " floor cells, " + plan.CutOffCells() + " cut off)");
            foreach (CaveBrush.Style style in caves.Styles.Where(s => s.Maps.Any(m => m == "CAVE6" || m == "V13ENT" || m.StartsWith("BROKEN2") || m.StartsWith("TRIBE02") || m.StartsWith("DESRT13"))).Take(6))
            {
                var map = FalloutMap.CreateNew("CAVEPLAN.MAP", FalloutGame.Fallout2);
                CaveGenerator.Kit kit = CaveGenerator.Prepare(style);
                string report = CaveGenerator.Generate(map, 0, db, kit, plan, 7, caves.Mouths, out int start);
                Lines.Add("INFO " + report);
                Check(report.Contains("1 cave mouth"), "Cave planner (" + style.Label + "): the exit at the bottom end of a tunnel becomes a real cave mouth");
                var blocked = new HashSet<int>(map.Objects[0].Where(o => o.ObjectType == ObjectType.Wall || BuildingTemplate.IsBlocker(db, o.Pid)).Select(o => o.Tile));
                int grids = map.Objects[0].Count(o => PidUtil.IsExitGrid(o.Pid));
                bool startOk = start >= 0 && map.EnteringTile == start && !blocked.Contains(start);
                Check(grids > 0 && startOk && map.Objects[0].Any(o => o.ObjectType == ObjectType.Wall && !BuildingTemplate.IsBlocker(db, o.Pid)), "Cave planner (" + style.Label + "): cave walls, " + grids + " exit grids and a free start hex");
                var errors = MapValidator.Validate(map, CompatibilityOptions.None, db, null).Where(i => i.Severity == IssueSeverity.Error).ToList();
                Check(errors.Count == 0, "Cave planner (" + style.Label + "): the generated map has no errors" + (errors.Count > 0 ? ": " + errors[0].Message : ""));
                int mid = CaveBrush.HexesOfSquare(56 * 100 + 52).First();
                SaveBuildingShot(map, art, "caveplan_" + style.Maps.First().Replace(' ', '_'), BuildingGeometry.Hx(mid), BuildingGeometry.Hy(mid), 0.45f, false);
            }
        }
    }
}
