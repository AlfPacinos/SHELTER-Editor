using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Draw street, Print ruin and Draw cave: shapes learned from the game's own maps.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private CaveBrush caveBrushData;
        private string streetKind = "";
        private int caveStyleIndex;
        private readonly HashSet<int> caveStroke = new HashSet<int>();
        /// <summary>Walkable cave squares painted this session, per elevation, so a new stroke widens the same cave.</summary>
        private readonly Dictionary<int, HashSet<int>> caveOpen = new Dictionary<int, HashSet<int>>();
        /// <summary>The floor the cave brush gave each square. A square with another floor now is no longer a part of the cave.</summary>
        private readonly Dictionary<(int level, int square), uint> caveFloor = new Dictionary<(int level, int square), uint>();

        private void EnsureCaveBrush()
        {
            if (caveBrushData != null || gameFs == null || protos == null || canvas.Art == null) return;
            if (!LearnCache.TryLoad("cavebrush", gameFs, out caveBrushData))
            {
                caveBrushData = CaveBrush.Learn(gameFs, protos, canvas.Art);
                LearnCache.Save("cavebrush", gameFs, caveBrushData);
            }
            caveBrushData.Art = canvas.Art;
            ApplyCaveTilesets();
        }

        private void ResetTerrainKits()
        {
            ResetRuins();
            ResetGround();
            ResetEncounterPlanner();
            caveBrushData = null;
            ResetCaveModules();
            ClearMouthPreviews();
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
            MarkDirtyAs("Terrain");
            statusMessage = "Drew: " + tileBlend.Streets.Label(streetKind) + " (" + changed + " squares)." + (StreetStyles.IsOwn(streetKind) ? "" : " Where streets meet, their curbs turn round the corner. For a bend, start on the end of another street.");
        }

        /// <summary>The cliffs of the picked cave style. Learning their order takes about a second, so it is kept.</summary>
        private CaveGenerator.Kit CaveCliffs(CaveBrush.Style style)
        {
            if (caveCliffs == null || caveCliffsOf != style) { caveCliffs = CaveGenerator.PrepareModules(caveBrushData, style, protos); caveCliffsOf = style; }
            return caveCliffs;
        }

        private CaveGenerator.Kit caveCliffs;
        private CaveBrush.Style caveCliffsOf;
        private readonly Dictionary<int, HashSet<int>> caveDrawn = new Dictionary<int, HashSet<int>>();

        private void DrawCaveStroke()
        {
            if (caveBrushData == null || caveBrushData.Styles.Count == 0) { statusMessage = "No caves were found in the game maps."; return; }
            CaveBrush.Style style = caveBrushData.Styles[Mathf.Clamp(caveStyleIndex, 0, caveBrushData.Styles.Count - 1)];
            if (!caveOpen.TryGetValue(activeElevation, out HashSet<int> open)) caveOpen[activeElevation] = open = new HashSet<int>();
            open.RemoveWhere(s => !caveFloor.TryGetValue((activeElevation, s), out uint floor) || (map.Tiles[activeElevation][s] & 0xFFFF) != floor);
            // After Undo or Start a new cave there is nothing of the last cave to take away.
            if (!caveDrawn.TryGetValue(activeElevation, out HashSet<int> drawn) || open.Count == 0) caveDrawn[activeElevation] = drawn = new HashSet<int>();
            // Undo gave some squares back to the user: they are not the cave's any more.
            drawn.RemoveWhere(s => !caveFloor.TryGetValue((activeElevation, s), out uint floor) || (map.Tiles[activeElevation][s] & 0xFFFF) != floor);
            open.UnionWith(caveStroke);
            List<MapObject> staying = SceneryBlockers.Staying(map, activeElevation, protos, canvas.Art);
            CaveGenerator.DrawFree(map, activeElevation, protos, CaveCliffs(style), open, drawn, 1 + activeElevation, canvas.Art, out _);
            foreach (int s in open.Union(drawn)) caveFloor[(activeElevation, s)] = map.Tiles[activeElevation][s] & 0xFFFF;
            SceneryBlockers.BlockAgain(map, staying, protos, canvas.Art);
            caveStroke.Clear();
            MapEdgeFile.EnsureBlocks(edges, map);
            MarkDirtyAs("Terrain");
            statusMessage = "Cave of " + open.Count + " walkable squares, with the cliffs of " + style.Label + ". Paint again to widen it.";
        }

        private void DrawTerrainSettings()
        {
            if (tool == ToolMode.Street)
            {
                if (tileBlend == null) { if (GUILayout.Button(Tip("Learn streets from the game maps (a few seconds)"))) EnsureTileBlend(); return; }
                List<string> kinds = tileBlend.Streets.Kinds();
                if (kinds.Count == 0) { Mini("No streets were found in the game maps."); return; }
                int at = Pick("streetkind", Math.Max(0, kinds.IndexOf(streetKind)), kinds.Select(k => tileBlend.Streets.Label(k)).ToArray(), 0);
                streetKind = kinds[Mathf.Clamp(at, 0, kinds.Count - 1)];
            }
            else if (tool == ToolMode.Cave)
            {
                if (caveBrushData == null) { if (GUILayout.Button(Tip("Learn caves from the game maps (a few seconds)"))) EnsureCaveBrush(); return; }
                if (caveBrushData.Styles.Count == 0) { Mini("No caves were found in the game maps."); return; }
                caveStyleIndex = Pick("cavestyle", Mathf.Clamp(caveStyleIndex, 0, caveBrushData.Styles.Count - 1), caveBrushData.Styles.Select(k => k.Label).ToArray(), 0);
                if (GUILayout.Button(Tip("Start a new cave"))) { caveOpen.Remove(activeElevation); statusMessage = "The next drag starts a new cave."; }
            }
            else if (tool == ToolMode.Ruin) DrawRuinSettings();
        }

        /// <summary>Yellow marks of what the drag will cover.</summary>
        private void DrawMapToolPreview(Rect canvasRect)
        {
            if (Event.current.type != EventType.Repaint || !mapToolDragging) return;
            var hexes = new List<int>();
            if (tool == ToolMode.Cave) hexes.AddRange(caveStroke.SelectMany(CaveBrush.HexesOfSquare));
            else if (tool == ToolMode.Street && tileBlend != null && toolStartSquare >= 0)
                hexes.AddRange(tileBlend.Streets.Squares(streetKind.Length > 0 ? streetKind : tileBlend.Streets.Kinds().FirstOrDefault() ?? "", toolStartSquare, toolEndSquare).SelectMany(CaveBrush.HexesOfSquare));
            else if (tool == ToolMode.FillRect && toolStartSquare >= 0)
            {
                int x0 = Math.Min(toolStartSquare % 100, toolEndSquare % 100), x1 = Math.Max(toolStartSquare % 100, toolEndSquare % 100);
                int y0 = Math.Min(toolStartSquare / 100, toolEndSquare / 100), y1 = Math.Max(toolStartSquare / 100, toolEndSquare / 100);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                        if (x == x0 || x == x1 || y == y0 || y == y1) hexes.AddRange(CaveBrush.HexesOfSquare(y * 100 + x));
            }
            else if (tool == ToolMode.ExitGrid) hexes.AddRange(LineHexes(toolStartHex, toolEndHex));
            if (hexes.Count > 0) canvas.DrawHexMarks(canvasRect, hexes, new Color(1f, 0.85f, 0.2f, 0.9f));
        }
    }
}
