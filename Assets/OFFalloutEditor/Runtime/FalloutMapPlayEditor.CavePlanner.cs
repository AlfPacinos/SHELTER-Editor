using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Cave planner: a full-screen top view of the map in cells of 5 x 5 squares. Paint floor, place entrances, then Generate.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool cavePlannerOpen;
        private readonly CavePlan cavePlan = new CavePlan();
        /// <summary>The plan as it was at the last Generate cave.</summary>
        private CavePlan generatedPlan;
        private readonly SnapshotUndo<CavePlan> planUndo = new SnapshotUndo<CavePlan>(p => p.Clone());
        private byte cavePaint = CavePlan.Floor;
        private int cavePlanRadius = 0, cavePlanSeed = 1;
        private bool caveByModules;
        private static readonly string[] CaveWallNames = { "Cliff line", "Cave modules" };
        private readonly Dictionary<CaveBrush.Style, CaveGenerator.Kit> caveKits = new Dictionary<CaveBrush.Style, CaveGenerator.Kit>();
        private static readonly string[] CavePaintNames = { "Floor", "Entrance", "Erase" };

        private void OpenCavePlanner()
        {
            if (moduleEdit != null) { statusMessage = "Go back to the modules first: a cave module is open."; return; }
            EnsureCaveBrush();
            cavePlannerOpen = true;
        }

        private void DrawCavePlanner()
        {
            Event k = Event.current;
            if (k.type == EventType.KeyDown && (k.control || k.command) && GUIUtility.keyboardControl == 0)
            {
                if (k.keyCode == KeyCode.Z) { UndoPlan(k.shift); k.Use(); }
                else if (k.keyCode == KeyCode.Y) { UndoPlan(true); k.Use(); }
            }
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back"))) { cavePlannerOpen = false; GUIUtility.ExitGUI(); }
            Divider();
            GUILayout.Label("Brush", miniStyle);
            int paint = GUILayout.Toolbar(cavePaint == CavePlan.Floor ? 0 : cavePaint == CavePlan.Exit ? 1 : 2, UiTips.Tips(CavePaintNames, "Cave:"), GUILayout.Width(264));
            cavePaint = paint == 0 ? CavePlan.Floor : paint == 1 ? CavePlan.Exit : CavePlan.Rock;
            GUI.enabled = cavePaint != CavePlan.Exit;
            GUILayout.Label("Size", miniStyle);
            cavePlanRadius = GUILayout.Toolbar(cavePlanRadius, UiTips.Tips(new[] { "1", "2", "3", "4" }, "CaveSize:"), GUILayout.Width(146));
            GUI.enabled = true;
            Divider();
            if (GUILayout.Button(Tip("Cave modules..."))) { caveModulesOpen = true; GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Tilesets..."))) { OpenTilesets(); GUIUtility.ExitGUI(); }
            Divider();
            GUI.enabled = planUndo.CanUndo;
            if (GUILayout.Button(Tip("Undo plan"))) UndoPlan(false);
            GUI.enabled = planUndo.CanRedo;
            if (GUILayout.Button(Tip("Redo plan"))) UndoPlan(true);
            GUI.enabled = true;
            if (GUILayout.Button(Tip("Clear plan"))) ShowConfirm("Clear the plan?", "Erase every cell and entrance of the cave plan? The map does not change.", () => { planUndo.Push(cavePlan); cavePlan.Clear(); });
            if (GUILayout.Button(Tip("Generate cave"), accentStyleButton)) ShowConfirm("Generate the cave?", "All of elevation " + activeElevation + " becomes rock, with the painted floor open. Walls, rocks, blockers and exit grids on it are replaced; critters and items stay. Undo takes it back.", GenerateCave);
            GUILayout.FlexibleSpace();
            GUILayout.Label(cavePlan.Count(CavePlan.Floor) / (CavePlan.CellSize * CavePlan.CellSize) + " floor cells, " + cavePlan.Entrances.Count + " entrance(s)", accentStyle);
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();

            float top = TopBarHeight - 24f, sideW = Mathf.Clamp(UiWidth * 0.28f, 280f, 420f);
            Rect view = new Rect(0, top, UiWidth - sideW - 4f, UiHeight - top);
            DrawCaveGrid(view);
            GUILayout.BeginArea(new Rect(UiWidth - sideW, top, sideW, UiHeight - top), panelStyle);
            DrawCavePlanPanel();
            KeepTip(); GUILayout.EndArea();
        }

        private void DrawCavePlanPanel()
        {
            Section("Cave style");
            if (caveBrushData == null) { Wrap("Load the game folder: the caves are copied from the game's own cave maps."); return; }
            if (caveBrushData.Styles.Count == 0) { Wrap("No caves were found in the game maps."); return; }
            caveStyleIndex = Pick("planstyle", Mathf.Clamp(caveStyleIndex, 0, caveBrushData.Styles.Count - 1), caveBrushData.Styles.Select(k => k.Label).ToArray(), 0);
            cavePlanSeed = IntField("Seed", cavePlanSeed);
            caveByModules = Choice("cavewalls", "Cave walls", caveByModules ? 1 : 0, CaveWallNames) == 1;
            if (caveKits.TryGetValue(caveBrushData.Styles[caveStyleIndex], out CaveGenerator.Kit known) && known.Line == null && known.LineKit == null && !caveByModules) Mini("This style has too few cliffs for a line: it is built from cave pieces.");
            if (known != null && known.Line == null && known.LineKit != null && !caveByModules) Mini("This style has too few cliffs for a line: the cliffs come from " + known.LineKit.Style.Label.Split(',')[0] + ", the ground is its own.");
            DrawMouthList();
            Section("How it works");
            Wrap("Each small grid cell is 5 x 5 floor squares of the map, and the brush fills whole cells. Paint where people walk with Floor. Pick an entrance above, choose Entrance and click the grid to place it: green is where it opens. A cave mouth goes to the edge of the cave by itself and leads off the map. Right click erases floor or an entrance.");
            Wrap("Generate cave turns all of elevation " + activeElevation + " into rock and opens the painted floor. " + (caveByModules ? "Cave modules: each block of 10 x 10 squares gets a piece cut from the original caves." : "Cliff line: one unbroken cliff goes round the floor, piece after piece in the order the original caves use, with round corners and boulders.") + " Critters and items stay; Undo takes it back.");
            Section("Check");
            List<string> problems = cavePlan.Problems();
            foreach (string p in problems) Box(p);
            int cut = cavePlan.CutOffCells();
            foreach (CavePlan.Entrance shut in cavePlan.ShutEntrances())
                Box(shut.Mouth.Label + " has floor behind it and no room to move out. Erase it, or pick an entrance that opens to another side.");
            if (problems.Count == 0 && cut > 0) Box(cut + " floor cell(s) cannot reach an entrance.");
            if (problems.Count == 0 && cut == 0) Wrap("Ready to generate.");
        }

        /// <summary>The plan seen from above. The right side is the east of the map (hex 0 side), like square numbers in the game.</summary>
        private void DrawCaveGrid(Rect view)
        {
            MarkArea(GuideTarget.Map, view);
            DrawRect(view, new Color(0.05f, 0.05f, 0.06f));
            float sq = Mathf.Floor(Mathf.Min(view.width - 20f, view.height - 40f) / CavePlan.Size);
            var grid = new Rect(view.x + (view.width - sq * CavePlan.Size) / 2f, view.y + 10f, sq * CavePlan.Size, sq * CavePlan.Size);
            Event e = Event.current;
            bool over = grid.Contains(e.mousePosition);
            int mx = CavePlan.Size - 1 - (int)((e.mousePosition.x - grid.x) / sq), my = (int)((e.mousePosition.y - grid.y) / sq);
            CaveMouth chosen = SelectedMouth();
            if (e.type == EventType.Repaint)
            {
                DrawRect(grid, new Color(0.13f, 0.12f, 0.11f));
                for (int y = 0; y < CavePlan.Size; y++)
                    for (int x = 0; x < CavePlan.Size; x++)
                        if (cavePlan.Get(x, y) == CavePlan.Floor) DrawRect(SquareRect(grid, sq, x, y), new Color(0.62f, 0.5f, 0.34f));
                foreach (CavePlan.Entrance en in cavePlan.Entrances) DrawFootprint(grid, sq, en.Footprint(), 1f);
                if (over && cavePaint == CavePlan.Exit && chosen != null)
                {
                    (int px, int py) = EdgePlace(chosen, mx, my);
                    DrawFootprint(grid, sq, chosen.Squares.Select(s => (px + s.dx, py + s.dy, s.open)), 0.55f);
                }
                else if (over && cavePaint != CavePlan.Exit)
                {
                    int n = cavePlanRadius + 1, gx = mx / CavePlan.CellSize - (n - 1) / 2, gy = my / CavePlan.CellSize - (n - 1) / 2, w = n * CavePlan.CellSize;
                    Rect a = SquareRect(grid, sq, gx * CavePlan.CellSize + w - 1, gy * CavePlan.CellSize);
                    DrawRect(new Rect(a.x, a.y, w * sq, w * sq), new Color(1f, 1f, 1f, 0.15f));
                }
                for (int i = 0; i <= CavePlan.Grid; i++)
                {
                    float alpha = i % 2 == 0 ? 0.2f : 0.07f;
                    DrawRect(new Rect(grid.x + i * CavePlan.CellSize * sq, grid.y, 1f, grid.height), new Color(1f, 1f, 1f, alpha));
                    DrawRect(new Rect(grid.x, grid.y + i * CavePlan.CellSize * sq, grid.width, 1f), new Color(1f, 1f, 1f, alpha));
                }
            }
            GUI.Label(new Rect(view.x + 8f, view.yMax - 24f, view.width - 16f, 20f), "Left click or drag: paint whole cells, or place the entrance. Right click: erase. Brown: floor, green: entrance opening.", overlaySmallStyle);
            if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && over && (e.button == 0 || e.button == 1))
            {
                if (e.type == EventType.MouseDown) planUndo.Push(cavePlan);
                int gx = mx / CavePlan.CellSize, gy = my / CavePlan.CellSize, size = cavePlanRadius + 1;
                if (e.button == 1 || cavePaint == CavePlan.Rock) { if (!cavePlan.RemoveEntranceAt(mx, my)) cavePlan.PaintCells(gx, gy, size, CavePlan.Rock); }
                else if (cavePaint == CavePlan.Floor) cavePlan.PaintCells(gx, gy, size, CavePlan.Floor);
                else if (e.type == EventType.MouseDown && chosen != null) { (int px, int py) = EdgePlace(chosen, mx, my); cavePlan.PlaceEntrance(chosen, px, py); }
                cavePlan.SettleEntrances();
                e.Use();
            }
            if (e.type == EventType.MouseMove && over) e.Use();
        }

        /// <summary>Where a click puts a mouth: a way out goes on to the edge of the cave, and all of it stays inside the map.</summary>
        private (int x, int y) EdgePlace(CaveMouth m, int x, int y)
        {
            x = ClampMouthX(m, x); y = ClampMouthY(m, y);
            cavePlan.ToEdge(m, ref x, ref y);
            return (x, y);
        }

        private static int ClampMouthX(CaveMouth m, int x) { return Mathf.Clamp(x, -m.Squares.Min(s => s.dx), CavePlan.Size - 1 - m.Squares.Max(s => s.dx)); }
        private static int ClampMouthY(CaveMouth m, int y) { return Mathf.Clamp(y, -m.Squares.Min(s => s.dy), CavePlan.Size - 1 - m.Squares.Max(s => s.dy)); }

        private static void DrawFootprint(Rect grid, float sq, IEnumerable<(int x, int y, bool open)> squares, float alpha)
        {
            foreach (var s in squares)
                if (s.x >= 0 && s.y >= 0 && s.x < CavePlan.Size && s.y < CavePlan.Size)
                    DrawRect(SquareRect(grid, sq, s.x, s.y), s.open ? new Color(0.3f, 0.85f, 0.4f, alpha) : new Color(0.15f, 0.4f, 0.22f, alpha * 0.7f));
        }

        private static Rect SquareRect(Rect grid, float sq, int x, int y)
        {
            return new Rect(grid.x + (CavePlan.Size - 1 - x) * sq, grid.y + y * sq, sq, sq);
        }

        private void UndoPlan(bool redo)
        {
            CavePlan back = redo ? planUndo.Redo(cavePlan) : planUndo.Undo(cavePlan);
            if (back != null) cavePlan.CopyFrom(back);
        }

        private void GenerateCave()
        {
            List<string> problems = cavePlan.Problems();
            if (problems.Count > 0) { ShowMessage("The cave cannot be generated yet", string.Join("\n", problems)); return; }
            if (caveBrushData == null || caveBrushData.Styles.Count == 0) { ShowMessage("No cave styles", "Load the game folder first: caves are copied from the game's cave maps."); return; }
            CaveGenerator.Kit kit = CaveKit();
            List<MapObject> staying = SceneryBlockers.Staying(map, activeElevation, protos, canvas.Art);
            string report = CaveGenerator.Generate(map, activeElevation, protos, kit, cavePlan, cavePlanSeed, null, out int start, canvas.Art, caveByModules);
            SceneryBlockers.BlockAgain(map, staying, protos, canvas.Art);
            MapEdgeFile.EnsureBlocks(edges, map);
            MarkDirtyAs("Cave plan");
            cavePlannerOpen = false;
            generatedPlan = cavePlan.Clone();
            if (start >= 0) canvas.CenterOnHex(start);
            RefreshCanvas();
            statusMessage = report + (start >= 0 ? " The player starts near an entrance." : "") + (cavePlan.Entrances.Any(e => e.Mouth.Way != null) ? " Set where the ladder or stairs lead in the Objects tab." : "");
        }
    }
}
