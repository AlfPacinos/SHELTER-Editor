using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Draw street, Draw ruin and Draw cave: shapes learned from the game's own maps.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private TerrainKits terrainKits;
        private string streetKind = "";
        private int caveKitIndex;
        private int caveBrush = 2;
        private readonly HashSet<int> caveStroke = new HashSet<int>();
        /// <summary>Open cave hexes drawn this session, per elevation, so a new stroke widens the same cave.</summary>
        private readonly Dictionary<int, HashSet<int>> caveOpen = new Dictionary<int, HashSet<int>>();

        private void EnsureTerrainKits()
        {
            if (terrainKits != null || gameFs == null || protos == null || canvas.Art == null) return;
            terrainKits = TerrainKits.Learn(gameFs, protos, canvas.Art);
        }

        private void ResetTerrainKits()
        {
            ResetRuins();
            terrainKits = null;
            tileBlend = null;
            caveOpen.Clear();
        }

        private void DrawStreet(int from, int to)
        {
            if (tileBlend == null || from < 0 || to < 0) return;
            List<string> kinds = tileBlend.Streets.Kinds();
            if (kinds.Count == 0) { statusMessage = "No streets were found in the game maps."; return; }
            if (!kinds.Contains(streetKind)) streetKind = kinds[0];
            int changed = tileBlend.Streets.Draw(map, activeElevation, streetKind, from, to, toolRandom);
            MarkDirty();
            statusMessage = "Drew a street of " + tileBlend.Streets.Label(streetKind) + " (" + changed + " squares). Streets of the same kind that cross join into a crossing.";
        }

        private void DrawCaveStroke()
        {
            if (terrainKits == null || terrainKits.Caves.Count == 0) { statusMessage = "No cave walls were found in the game maps."; return; }
            TerrainKits.CaveKit kit = terrainKits.Caves[Mathf.Clamp(caveKitIndex, 0, terrainKits.Caves.Count - 1)];
            if (!caveOpen.TryGetValue(activeElevation, out HashSet<int> open)) caveOpen[activeElevation] = open = new HashSet<int>();
            open.UnionWith(caveStroke);
            int pieces = TerrainDraw.DrawCave(map, activeElevation, protos, kit, open, toolRandom);
            caveStroke.Clear();
            MapEdgeFile.EnsureBlocks(edges, map);
            MarkDirty();
            statusMessage = "Cave of " + open.Count + " open hexes, closed by " + pieces + " rock pieces and blockers (" + kit.Family + "). Drag again to widen it.";
        }

        private void DrawTerrainSettings()
        {
            if (tool == ToolMode.Street)
            {
                if (tileBlend == null) { if (GUILayout.Button("Learn streets from the game maps (a few seconds)")) EnsureTileBlend(); return; }
                List<string> kinds = tileBlend.Streets.Kinds();
                if (kinds.Count == 0) { Mini("No streets were found in the game maps."); return; }
                int at = Pick("streetkind", Math.Max(0, kinds.IndexOf(streetKind)), kinds.Select(k => tileBlend.Streets.Label(k)).ToArray(), 0);
                streetKind = kinds[Mathf.Clamp(at, 0, kinds.Count - 1)];
            }
            else if (tool == ToolMode.Cave)
            {
                if (terrainKits == null) { if (GUILayout.Button("Learn caves from the game maps (a few seconds)")) EnsureTerrainKits(); return; }
                if (terrainKits.Caves.Count == 0) { Mini("No cave walls were found in the game maps."); return; }
                caveKitIndex = Pick("cavekit", Mathf.Clamp(caveKitIndex, 0, terrainKits.Caves.Count - 1), terrainKits.Caves.Select(k => k.Label).ToArray(), 0);
                caveBrush = IntSlider("Brush size (hexes)", caveBrush, 1, 6);
                if (GUILayout.Button("Start a new cave")) { caveOpen.Remove(activeElevation); statusMessage = "The next drag starts a new cave."; }
            }
            else if (tool == ToolMode.Ruin) DrawRuinSettings();
        }

        /// <summary>Yellow marks of what the drag will cover.</summary>
        private void DrawMapToolPreview(Rect canvasRect)
        {
            if (Event.current.type != EventType.Repaint || !mapToolDragging) return;
            var hexes = new List<int>();
            if (tool == ToolMode.Cave) hexes.AddRange(caveStroke);
            else if (tool == ToolMode.Street && tileBlend != null && toolStartSquare >= 0)
                hexes.AddRange(tileBlend.Streets.Squares(streetKind.Length > 0 ? streetKind : tileBlend.Streets.Kinds().FirstOrDefault() ?? "", toolStartSquare, toolEndSquare).SelectMany(TerrainDraw.HexesOfSquare));
            else if (tool == ToolMode.FillRect && toolStartSquare >= 0)
            {
                int x0 = Math.Min(toolStartSquare % 100, toolEndSquare % 100), x1 = Math.Max(toolStartSquare % 100, toolEndSquare % 100);
                int y0 = Math.Min(toolStartSquare / 100, toolEndSquare / 100), y1 = Math.Max(toolStartSquare / 100, toolEndSquare / 100);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                        if (x == x0 || x == x1 || y == y0 || y == y1) hexes.AddRange(TerrainDraw.HexesOfSquare(y * 100 + x));
            }
            else if (tool == ToolMode.ExitGrid) hexes.AddRange(LineHexes(toolStartHex, toolEndHex));
            if (hexes.Count > 0) canvas.DrawHexMarks(canvasRect, hexes, new Color(1f, 0.85f, 0.2f, 0.9f));
        }
    }
}
