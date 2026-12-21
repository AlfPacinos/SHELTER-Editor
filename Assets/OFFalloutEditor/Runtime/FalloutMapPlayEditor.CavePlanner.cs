using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Cave planner: a full-screen top view of the map in cells of 2 x 2 squares. Paint floor and exits, then Generate.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool cavePlannerOpen;
        private readonly CavePlan cavePlan = new CavePlan();
        private byte cavePaint = CavePlan.Floor;
        private int cavePlanRadius = 1, cavePlanSeed = 1;
        private readonly Dictionary<CaveBrush.Style, CaveGenerator.Kit> caveKits = new Dictionary<CaveBrush.Style, CaveGenerator.Kit>();
        private static readonly string[] CavePaintNames = { "Floor", "Exit", "Erase" };

        private void OpenCavePlanner()
        {
            EnsureCaveBrush();
            cavePlannerOpen = true;
        }

        private void DrawCavePlanner()
        {
            GUILayout.BeginArea(new Rect(0, 0, Screen.width, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back"))) { cavePlannerOpen = false; GUIUtility.ExitGUI(); }
            Divider();
            GUILayout.Label("Brush", miniStyle);
            int paint = GUILayout.Toolbar(cavePaint == CavePlan.Floor ? 0 : cavePaint == CavePlan.Exit ? 1 : 2, UiTips.Tips(CavePaintNames, "Cave:"), GUILayout.Width(220));
            cavePaint = paint == 0 ? CavePlan.Floor : paint == 1 ? CavePlan.Exit : CavePlan.Rock;
            GUILayout.Label("Size", miniStyle);
            cavePlanRadius = GUILayout.Toolbar(cavePlanRadius, UiTips.Tips(new[] { "1", "2", "3", "4" }, "CaveSize:"), GUILayout.Width(120));
            Divider();
            if (GUILayout.Button(Tip("Clear plan"))) ShowConfirm("Clear the plan?", "Erase every cell of the cave plan? The map does not change.", () => cavePlan.Clear());
            if (GUILayout.Button(Tip("Generate cave"), accentStyleButton)) ShowConfirm("Generate the cave?", "All of elevation " + activeElevation + " becomes rock, with the painted floor open. Walls, rocks, blockers and exit grids on it are replaced; critters and items stay. Undo takes it back.", GenerateCave);
            GUILayout.FlexibleSpace();
            GUILayout.Label(cavePlan.Count(CavePlan.Floor) + " floor cells, " + cavePlan.Count(CavePlan.Exit) + " exit cells", accentStyle);
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();

            float top = TopBarHeight - 24f, sideW = Mathf.Clamp(Screen.width * 0.28f, 280f, 420f);
            Rect view = new Rect(0, top, Screen.width - sideW - 4f, Screen.height - top);
            DrawCaveGrid(view);
            GUILayout.BeginArea(new Rect(Screen.width - sideW, top, sideW, Screen.height - top), panelStyle);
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
            Section("How it works");
            Wrap("Each cell is one floor square of the map. Paint where people walk with Floor, and at least one Exit where the cave leads out (to the world map). Right click erases.");
            Wrap("Generate cave turns all of elevation " + activeElevation + " into rock and opens the painted floor, with cave walls, boulders and blockers copied from the style's original cave. Exits get a real cave mouth (Vault 13 entrance, Broken Hills mine, Umbra cave) that opens the same way. There is no sky. Critters and items stay; Undo takes it back.");
            if (caveBrushData.Mouths.Count > 0)
            {
                string[] ends = { "right", "left", "top", "bottom" };
                Wrap("Real cave mouths fit an exit at the " + string.Join(" or ", caveBrushData.Mouths.Select(m => m.Dir).Distinct().OrderBy(d => d).Select(d => ends[d])) + " end of a tunnel (the original mouths only face those ways). Other exits get plain exit grids.");
            }
            Section("Check");
            List<string> problems = cavePlan.Problems();
            foreach (string p in problems) Box(p);
            int cut = cavePlan.CutOffCells();
            if (problems.Count == 0 && cut > 0) Box(cut + " floor cell(s) cannot reach an exit.");
            if (problems.Count == 0 && cut == 0) Wrap("Ready to generate.");
        }

        /// <summary>The plan seen from above. The right side is the east of the map (hex 0 side), like square numbers in the game.</summary>
        private void DrawCaveGrid(Rect view)
        {
            DrawRect(view, new Color(0.05f, 0.05f, 0.06f));
            float cell = Mathf.Floor(Mathf.Min(view.width - 20f, view.height - 40f) / CavePlan.Size);
            var grid = new Rect(view.x + (view.width - cell * CavePlan.Size) / 2f, view.y + 10f, cell * CavePlan.Size, cell * CavePlan.Size);
            if (Event.current.type == EventType.Repaint)
            {
                DrawRect(grid, new Color(0.13f, 0.12f, 0.11f));
                for (int cy = 0; cy < CavePlan.Size; cy++)
                    for (int cx = 0; cx < CavePlan.Size; cx++)
                    {
                        byte v = cavePlan.Get(cx, cy);
                        if (v == CavePlan.Rock) continue;
                        DrawRect(CellRect(grid, cell, cx, cy), v == CavePlan.Exit ? new Color(0.3f, 0.85f, 0.4f) : new Color(0.62f, 0.5f, 0.34f));
                    }
                for (int i = 0; i <= CavePlan.Size; i += 10)
                {
                    DrawRect(new Rect(grid.x + i * cell, grid.y, 1f, grid.height), new Color(1f, 1f, 1f, i % 50 == 0 ? 0.18f : 0.06f));
                    DrawRect(new Rect(grid.x, grid.y + i * cell, grid.width, 1f), new Color(1f, 1f, 1f, i % 50 == 0 ? 0.18f : 0.06f));
                }
            }
            GUI.Label(new Rect(view.x + 8f, view.yMax - 24f, view.width - 16f, 20f), "Left click or drag: paint. Right click or drag: erase. Brown: floor, green: exit.", overlaySmallStyle);
            Event e = Event.current;
            if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && grid.Contains(e.mousePosition) && (e.button == 0 || e.button == 1))
            {
                int cx = CavePlan.Size - 1 - (int)((e.mousePosition.x - grid.x) / cell), cy = (int)((e.mousePosition.y - grid.y) / cell);
                cavePlan.Paint(cx, cy, cavePlanRadius, e.button == 1 ? CavePlan.Rock : cavePaint);
                e.Use();
            }
        }

        private static Rect CellRect(Rect grid, float cell, int cx, int cy)
        {
            return new Rect(grid.x + (CavePlan.Size - 1 - cx) * cell, grid.y + cy * cell, cell - 1f, cell - 1f);
        }

        private void GenerateCave()
        {
            List<string> problems = cavePlan.Problems();
            if (problems.Count > 0) { ShowMessage("The cave cannot be generated yet", string.Join("\n", problems)); return; }
            if (caveBrushData == null || caveBrushData.Styles.Count == 0) { ShowMessage("No cave styles", "Load the game folder first: caves are copied from the game's cave maps."); return; }
            CaveBrush.Style style = caveBrushData.Styles[Mathf.Clamp(caveStyleIndex, 0, caveBrushData.Styles.Count - 1)];
            if (!caveKits.TryGetValue(style, out CaveGenerator.Kit kit)) caveKits[style] = kit = CaveGenerator.Prepare(style);
            string report = CaveGenerator.Generate(map, activeElevation, protos, kit, cavePlan, cavePlanSeed, caveBrushData.Mouths, out int start);
            MapEdgeFile.EnsureBlocks(edges, map);
            MarkDirty();
            cavePlannerOpen = false;
            if (start >= 0) canvas.CenterOnHex(start);
            RefreshCanvas();
            statusMessage = report + (start >= 0 ? " The player starts next to the exit." : "");
        }
    }
}
