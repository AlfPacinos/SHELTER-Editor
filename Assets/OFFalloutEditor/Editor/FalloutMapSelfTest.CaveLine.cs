using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for caves with one unbroken cliff line.</summary>
    public static partial class FalloutMapSelfTest
    {
        /// <summary>Paints blocks of 10 x 10 squares, four cells of the planner each.</summary>
        private static void PaintBlock(CavePlan plan, int gx, int gy, int size, byte value)
        {
            for (int y = gy - (size - 1) / 2; y <= gy + size / 2; y++)
                for (int x = gx - (size - 1) / 2; x <= gx + size / 2; x++)
                    for (int i = 0; i < 4; i++) plan.PaintCells(2 * x + i % 2, 2 * y + i / 2, 1, value);
        }

        private static void TestCaveLine(ProtoDatabase db, GameArt art, CaveBrush caves)
        {
            CaveBrush.Style style = caves.Styles.First(s => s.Maps.Contains("CAVE6"));
            CaveGenerator.Kit kit = CaveGenerator.PrepareModules(caves, style, db);
            Check(kit.Line != null && kit.Line.Pieces.Count > 60, "Cave cliffs: the order of the cliff pieces is learned from the original caves (" + kit.Line?.Pieces.Count + " pieces)");
            // Two rooms, narrow tunnels of one cell, an island of rock, and an entrance with a gap before the tunnel.
            var plan = new CavePlan();
            for (int y = 3; y <= 6; y++) for (int x = 4; x <= 7; x++) plan.PaintCells(x, y, 1, CavePlan.Floor);
            for (int y = 7; y <= 13; y++) plan.PaintCells(5, y, 1, CavePlan.Floor);
            for (int x = 6; x <= 14; x++) plan.PaintCells(x, 12, 1, CavePlan.Floor);
            for (int x = 8; x <= 14; x++) plan.PaintCells(x, 4, 1, CavePlan.Floor);
            for (int y = 4; y <= 14; y++) plan.PaintCells(14, y, 1, CavePlan.Floor);
            plan.PlaceEntrance(caves.Mouths.First(m => m.Dir == 1), 86, 55);
            var walls = new List<string>();
            for (int seed = 1; seed <= 4; seed++)
            {
                var map = FalloutMap.CreateNew("CAVELINE.MAP", FalloutGame.Fallout2);
                string report = CaveGenerator.Generate(map, 0, db, kit, plan, seed, null, out int start, art);
                CaveCheck c = CaveCheck.Run(map, 0, db, art, plan, style.DarkPids);
                walls.Add(string.Join(",", map.Objects[0].Where(o => o.ObjectType == ObjectType.Wall).Select(o => o.Tile)));
                Check(report.Contains("2 cliff lines of") && !report.Contains("could not") && start >= 0 && c.RockLeaks == 0 && c.UnreachedCells == 0 && c.CoveredFloor == 0 && c.LooseWalls == 0,
                    "Cave cliffs, seed " + seed + ": one line round the floor and one round the rock inside it, all of it can be walked (" + report + " " + c + ")");
                Check(map.Objects[0].Count(o => PidUtil.IsExitGrid(o.Pid)) >= 5 && Enumerable.Range(0, 10000).All(s => (map.Tiles[0][s] & 0x0FFF) > 1 || plan.Cells[s] != CavePlan.Floor),
                    "Cave cliffs, seed " + seed + ": the entrance has exit grids, and no painted square is empty");
                if (seed == 1) { int mid = CaveBrush.HexesOfSquare(45 * 100 + 50).First(); SaveBuildingShot(map, art, "caveline", BuildingGeometry.Hx(mid), BuildingGeometry.Hy(mid), 0.3f, false); }
            }
            Check(walls.Distinct().Count() == walls.Count, "Cave cliffs: every seed gives another cave");
        }
    }
}
