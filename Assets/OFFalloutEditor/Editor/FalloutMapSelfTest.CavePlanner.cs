using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        /// <summary>Plans two rooms, a tunnel and an exit, generates the cave in a few styles and renders it.</summary>
        private static void TestCavePlanner(ProtoDatabase db, GameArt art, CaveBrush caves)
        {
            var plan = new CavePlan();
            Check(plan.Problems().Count == 2, "An empty cave plan cannot be generated: " + string.Join(" ", plan.Problems()));
            plan.Paint(20, 22, 4, CavePlan.Floor);
            plan.Paint(31, 27, 3, CavePlan.Floor);
            for (int i = 0; i <= 11; i++) { plan.Set(22 + i, 23 + i / 3, CavePlan.Floor); plan.Set(22 + i, 24 + i / 3, CavePlan.Floor); }
            for (int i = 0; i <= 6; i++) plan.Set(20, 17 - i, CavePlan.Floor);
            plan.Set(20, 10, CavePlan.Exit);
            Check(plan.Problems().Count == 0 && plan.CutOffCells() == 0, "A plan with floor and an exit is ready (" + plan.Count(CavePlan.Floor) + " floor cells, " + plan.CutOffCells() + " cut off)");
            foreach (CaveBrush.Style style in caves.Styles.Take(4))
            {
                var map = FalloutMap.CreateNew("CAVEPLAN.MAP", FalloutGame.Fallout2);
                CaveGenerator.Kit kit = CaveGenerator.Prepare(style);
                string report = CaveGenerator.Generate(map, 0, db, kit, plan, 7, out int start);
                Lines.Add("INFO " + report + " (" + kit.OpenCellCount + " floor cells, " + kit.RockCellCount + " rock cells to copy)");
                var blocked = new HashSet<int>(map.Objects[0].Where(o => o.ObjectType == ObjectType.Wall || BuildingTemplate.IsBlocker(db, o.Pid)).Select(o => o.Tile));
                int grids = map.Objects[0].Count(o => PidUtil.IsExitGrid(o.Pid));
                bool startOk = start >= 0 && map.EnteringTile == start && !blocked.Contains(start);
                Check(grids > 0 && startOk && map.Objects[0].Any(o => o.ObjectType == ObjectType.Wall && !BuildingTemplate.IsBlocker(db, o.Pid)), "Cave planner (" + style.Label + "): cave walls, " + grids + " exit grids and a free start hex");
                var errors = MapValidator.Validate(map, CompatibilityOptions.None, db, null).Where(i => i.Severity == IssueSeverity.Error).ToList();
                Check(errors.Count == 0, "Cave planner (" + style.Label + "): the generated map has no errors" + (errors.Count > 0 ? ": " + errors[0].Message : ""));
                int mid = CaveBrush.HexesOfSquare(50 * 100 + 50).First();
                SaveBuildingShot(map, art, "caveplan_" + style.Maps.First(), BuildingGeometry.Hx(mid), BuildingGeometry.Hy(mid), 0.5f, false);
            }
        }
    }
}
