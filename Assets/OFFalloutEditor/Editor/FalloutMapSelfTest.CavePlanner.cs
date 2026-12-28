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
            // Two rooms of 2 x 2 cells, a tunnel one cell wide, and the first entrance at the end of a tunnel going down.
            PaintBlock(plan, 3, 4, 2, CavePlan.Floor);
            PaintBlock(plan, 6, 5, 2, CavePlan.Floor);
            PaintBlock(plan, 5, 5, 1, CavePlan.Floor);
            for (int gy = 1; gy <= 3; gy++) PaintBlock(plan, 3, gy, 1, CavePlan.Floor);
            var brush = new CavePlan();
            brush.PaintCells(3, 4, 1, CavePlan.Floor);
            bool one = brush.Count(CavePlan.Floor) == 25 && brush.Get(15, 20) == CavePlan.Floor && brush.Get(19, 24) == CavePlan.Floor;
            brush.PaintCells(3, 4, 4, CavePlan.Floor);
            Check(one && brush.Count(CavePlan.Floor) == 400, "The cave planner brush fills cells of 5 x 5 squares, a quarter of a 10 x 10 block");
            CaveMouth mouth = caves.Mouths.FirstOrDefault(m => m.Dir == 2) ?? caves.Mouths.First();
            CavePlan.Entrance placed = plan.PlaceEntrance(mouth, 33, 8);
            PaintBlock(plan, 3, 1, 1, CavePlan.Floor);
            Check(placed.Footprint().Where(s => s.open).All(s => plan.Get(s.x, s.y) == CavePlan.Exit), "A placed entrance marks its opening, and floor painting does not cover it");
            Check(plan.Problems().Count == 0 && plan.CutOffCells() == 0, "A plan with floor and an exit is ready (" + plan.Count(CavePlan.Floor) + " floor cells, " + plan.CutOffCells() + " cut off)");
            var undo = new SnapshotUndo<CavePlan>(p => p.Clone());
            undo.Push(plan);
            CavePlan painted = plan.Clone();
            PaintBlock(plan, 8, 8, 1, CavePlan.Floor);
            plan.CopyFrom(undo.Undo(plan));
            Check(plan.Cells.SequenceEqual(painted.Cells) && plan.Entrances.Count == painted.Entrances.Count, "Undo in the cave planner takes back a brush stroke");
            plan.CopyFrom(undo.Redo(plan));
            Check(plan.Get(85, 85) == CavePlan.Floor, "Redo in the cave planner puts the stroke back");
            plan.CopyFrom(painted);
            var where = new WorldLocation { Name = "Here", X = 10, Y = 20 };
            where.Entrances.Add(new WorldEntrance { Map = "CAVE6" });
            var worldUndo = new SnapshotUndo<List<WorldLocation>>(l => l.Select(x => x.Clone()).ToList());
            var places = new List<WorldLocation> { where };
            worldUndo.Push(places);
            places[0].X = 99; places[0].Entrances[0].Map = "V13ENT";
            List<WorldLocation> back = worldUndo.Undo(places);
            Check(back[0].X == 10 && back[0].Entrances[0].Map == "CAVE6" && back[0].Signature() != places[0].Signature(), "Undo in the world map editor gets a location's place and entrances back");
            var removed = new CavePlan();
            removed.PlaceEntrance(mouth, 50, 50);
            Check(removed.RemoveEntranceAt(50, 50) && removed.Count(CavePlan.Exit) == 0 && removed.Entrances.Count == 0, "Erasing an entrance removes it and its opening");
            foreach (CaveBrush.Style style in caves.Styles.Where(s => s.Maps.Any(m => m == "CAVE6" || m == "V13ENT" || m.StartsWith("BROKEN2") || m.StartsWith("TRIBE02") || m.StartsWith("DESRT13"))).Take(6))
            {
                var map = FalloutMap.CreateNew("CAVEPLAN.MAP", FalloutGame.Fallout2);
                CaveGenerator.Kit kit = CaveGenerator.PrepareModules(caves, style, db);
                string report = CaveGenerator.Generate(map, 0, db, kit, plan, 7, null, out int start, art);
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
            // A plan drawn by hand: a room, an L-shaped tunnel and an entrance pushed into the corner of the map.
            var corner = new CavePlan();
            PaintBlock(corner, 5, 3, 2, CavePlan.Floor);
            for (int gy = 5; gy <= 8; gy++) PaintBlock(corner, 6, gy, 1, CavePlan.Floor);
            for (int gx = 7; gx <= 9; gx++) PaintBlock(corner, gx, 8, 1, CavePlan.Floor);
            CaveMouth cm = caves.Mouths.First();
            int ex = System.Math.Min(99 - cm.Squares.Max(s => s.dx), 98), ey = System.Math.Min(99 - cm.Squares.Max(s => s.dy), 98);
            corner.PlaceEntrance(cm, ex, ey);
            CaveBrush.Style cs = caves.Styles.First(s => s.Maps.Contains("CAVE6"));
            var cmap = FalloutMap.CreateNew("CAVECORN.MAP", FalloutGame.Fallout2);
            Lines.Add("INFO corner plan: " + CaveGenerator.Generate(cmap, 0, db, CaveGenerator.PrepareModules(caves, cs, db), corner, 3, null, out int cstart, art));
            var walk = new HashSet<int>(Enumerable.Range(0, 10000).Where(s => corner.Cells[s] != CavePlan.Rock));
            Check(cstart >= 0, "Cave planner: the hand-drawn plan gets a player start");
            Check(Enumerable.Range(0, 10000).All(s => (cmap.Tiles[0][s] & 0x0FFF) > 1 || corner.Cells[s] != CavePlan.Floor),
                "Cave planner: every painted square has floor or rock, also with an entrance in the corner");
            CaveCheck cc = CaveCheck.Run(cmap, 0, db, art, corner, cs.DarkPids);
            Lines.Add("INFO corner plan check: " + cc);
            Check(cc.RockLeaks == 0 && cc.UnreachedCells == 0, "Cave planner: the player can walk all of the drawn cave and never into the rock");
            Check(cc.LooseWalls == 0, "Cave planner: no cliff piece stands alone");
            // The original caves have about 7 bare floor edges per 1000 walkable hexes.
            Check(cc.BareEdges * 1000 <= 15 * cc.Reachable, "Cave planner: floor edges have cliffs about as often as in the original caves (" + cc.BareEdges + " bare in " + cc.Reachable + " hexes)");
            int cmid = CaveBrush.HexesOfSquare(70 * 100 + 66).First();
            SaveBuildingShot(cmap, art, "caveplan_corner", BuildingGeometry.Hx(cmid), BuildingGeometry.Hy(cmid), 0.45f, false);
        }
    }
}
