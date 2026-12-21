using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace OFFalloutEditor
{
    public sealed partial class FalloutMapEditorWindow : EditorWindow
    {
        private void DrawCanvasArea()
        {
            GUILayout.BeginVertical(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            GUILayout.BeginHorizontal(EditorStyles.toolbar);
            if (GUILayout.Button("Zoom -", EditorStyles.toolbarButton, GUILayout.Width(58)))
            {
                Rect r = GetCanvasRectForZoom();
                canvas.ZoomAt(r, new Vector2(r.x + r.width * 0.5f, r.y + r.height * 0.5f), canvas.Zoom / 1.25f);
            }
            if (GUILayout.Button("Zoom +", EditorStyles.toolbarButton, GUILayout.Width(58)))
            {
                Rect r = GetCanvasRectForZoom();
                canvas.ZoomAt(r, new Vector2(r.x + r.width * 0.5f, r.y + r.height * 0.5f), canvas.Zoom * 1.25f);
            }
            if (GUILayout.Button("Fit", EditorStyles.toolbarButton, GUILayout.Width(38))) canvas.RequestFit();
            GUILayout.Label("Hide:", EditorStyles.miniLabel, GUILayout.Width(32));
            canvas.ShowWalls = HideToggle(canvas.ShowWalls, "Walls");
            canvas.ShowRoofs = HideToggle(canvas.ShowRoofs, "Roofs");
            canvas.ShowObjects = HideToggle(canvas.ShowObjects, "Objects");
            canvas.ShowCritters = HideToggle(canvas.ShowCritters, "Critters");
            GUILayout.Label(string.Format("Zoom {0:0}%   Elevation {1}   Tool: {2}", canvas.Zoom * 100f, activeElevation, ToolNames[(int)tool]), EditorStyles.miniLabel);
            GUILayout.FlexibleSpace();
            if (map != null)
            {
                if (tool == ToolMode.Floor || tool == ToolMode.Roof)
                {
                    string cell = hoverSqX >= 0 ? "square " + hoverSqX + ", " + hoverSqY + " (#" + (hoverSqY * MapConstants.SquareWidth + hoverSqX) + ")" : "";
                    GUILayout.Label(cell, EditorStyles.miniLabel);
                }
                else
                {
                    string hex = hoverTile >= 0 ? "hex " + (hoverTile % MapConstants.HexWidth) + ", " + (hoverTile / MapConstants.HexWidth) + "  tile #" + hoverTile : "";
                    GUILayout.Label(hex, EditorStyles.miniLabel);
                }
            }
            GUILayout.EndHorizontal();

            Rect canvasRect = GUILayoutUtility.GetRect(100f, 100f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            // The Layout pass gives a dummy rect: no hover, input or redraw there, or the hover flips every frame.
            if (Event.current.type == EventType.Layout) { GUILayout.EndVertical(); return; }
            lastCanvasRect = canvasRect;
            if (map == null)
            {
                GUI.Label(canvasRect, "No map loaded.", EditorStyles.centeredGreyMiniLabel);
                GUILayout.EndVertical();
                return;
            }

            Event e = Event.current;
            Vector2 mouse = e.mousePosition;
            bool inside = canvasRect.Contains(mouse);

            // Update hover coordinates every GUI pass.
            int ph = -1, psx = -1, psy = -1;
            if (inside)
            {
                if (tool == ToolMode.Floor || tool == ToolMode.Roof)
                {
                    if (!canvas.ScreenToSquare(canvasRect, mouse, out psx, out psy)) { psx = -1; psy = -1; }
                }
                else if (!canvas.ScreenToHex(canvasRect, mouse, out ph, out int dummyX, out int dummyY))
                {
                    ph = -1;
                }
            }
            if (ph != hoverTile || psx != hoverSqX || psy != hoverSqY)
            {
                hoverTile = ph;
                hoverSqX = psx;
                hoverSqY = psy;
                Repaint(); // the hover outline is a GUI overlay; the map texture does not change
            }

            // Mouse and keyboard input.
            if (inside || panning || painting)
            {
                if (e.type == EventType.MouseDown && inside)
                {
                    history.BreakGroup();
                    GUIUtility.keyboardControl = 0;
                    if (e.button == 0 && !e.alt)
                    {
                        HandleCanvasClick(canvasRect, mouse);
                        e.Use();
                    }
                    else if (e.button == 1 || e.button == 2 || (e.button == 0 && e.alt))
                    {
                        panning = true;
                        panLastMouse = mouse;
                        rightClickStart = e.button == 1 ? mouse : new Vector2(-9999f, -9999f);
                        e.Use();
                    }
                }
                else if (e.type == EventType.MouseDrag)
                {
                    if (panning)
                    {
                        Vector2 delta = mouse - panLastMouse;
                        panLastMouse = mouse;
                        canvas.PanByGui(canvasRect, delta);
                        canvasDirty = true;
                        e.Use();
                    }
                    else if (painting && e.button == 0 && (tool == ToolMode.Floor || tool == ToolMode.Roof))
                    {
                        if (canvas.ScreenToSquare(canvasRect, mouse, out int sx, out int sy)) PaintDragTo(sx, sy);
                        e.Use();
                    }
                }
                else if (e.type == EventType.MouseUp)
                {
                    // A right click without dragging switches to Select, and back to the last tool.
                    if (e.button == 1 && panning && (mouse - rightClickStart).sqrMagnitude < 16f) ToggleSelectTool();
                    if (panning || painting)
                    {
                        panning = false;
                        painting = false;
                        lastPaintedSquare = -1;
                        e.Use();
                    }
                }
                else if (e.type == EventType.ScrollWheel && inside)
                {
                    // IMGUI gives a negative delta.y for a wheel notch up: zoom in on wheel up, out on wheel down.
                    float factor = e.delta.y > 0 ? 0.86f : 1.16f;
                    canvas.ZoomAt(canvasRect, mouse, canvas.Zoom * factor);
                    canvasDirty = true;
                    e.Use();
                }
                else if (e.type == EventType.KeyDown && inside && e.keyCode == KeyCode.Delete && selectedObject != null)
                {
                    DeleteSelectedObject();
                    e.Use();
                }
            }

            if (canvasDirty || canvas.NeedsRedraw)
            {
                canvas.Redraw(canvasRect, map, activeElevation, -1,
                    selectedObject != null && selectedObject.Elevation == activeElevation ? selectedObject : null, true);
                canvasDirty = false;
            }
            if (canvas.Texture != null) GUI.DrawTexture(canvasRect, canvas.Texture, ScaleMode.StretchToFill, false);
            if (tool != ToolMode.Floor && tool != ToolMode.Roof) canvas.DrawHoverOverlay(canvasRect, hoverTile);
            if (canvas.NeedsRedraw && e.type == EventType.Repaint) Repaint();

            EditorGUI.DrawRect(new Rect(canvasRect.x, canvasRect.y, canvasRect.width, 1), new Color(0, 0, 0, 0.8f));
            EditorGUI.DrawRect(new Rect(canvasRect.x, canvasRect.yMax - 1, canvasRect.width, 1), new Color(0, 0, 0, 0.8f));

            // Hints and status are drawn after the texture; the bars own no mouse input.
            Rect hintRect = new Rect(canvasRect.x + 8, canvasRect.y + 7, Mathf.Min(620, canvasRect.width - 16), 21);
            if (hintRect.width > 60)
            {
                EditorGUI.DrawRect(hintRect, new Color(0, 0, 0, 0.62f));
                GUI.Label(new Rect(hintRect.x + 6, hintRect.y + 2, hintRect.width - 12, 18), ToolHint(), overlayStyle);
            }
            Rect stateRect = new Rect(canvasRect.x + 8, canvasRect.yMax - 29, Mathf.Min(620, canvasRect.width - 16), 21);
            if (stateRect.width > 60)
            {
                EditorGUI.DrawRect(stateRect, new Color(0, 0, 0, 0.62f));
                GUI.Label(new Rect(stateRect.x + 6, stateRect.y + 2, stateRect.width - 12, 18), statusMessage, overlaySmallStyle);
            }
            if (!map.HasElevation(activeElevation))
            {
                GUI.Label(new Rect(canvasRect.x + 12, canvasRect.y + 36, canvasRect.width - 24, 22), "Elevation " + activeElevation + " is not present. Paint or place an object to create it.", EditorStyles.whiteBoldLabel);
            }
            if (e.type == EventType.Repaint)
            {
                EditorGUIUtility.AddCursorRect(canvasRect, panning ? MouseCursor.MoveArrow : (tool == ToolMode.Select ? MouseCursor.Arrow : MouseCursor.ArrowPlus));
            }
            GUILayout.EndVertical();
        }

        private Rect GetCanvasRectForZoom()
        {
            if (lastCanvasRect.width < 50f || lastCanvasRect.height < 50f)
                return new Rect(392f, 120f, Mathf.Max(100f, position.width - 392f), Mathf.Max(100f, position.height - 140f));
            return lastCanvasRect;
        }
        private void HandleCanvasClick(Rect canvasRect, Vector2 mouse)
        {
            if (tool == ToolMode.Floor || tool == ToolMode.Roof)
            {
                if (canvas.ScreenToSquare(canvasRect, mouse, out int sx, out int sy))
                {
                    lastPaintedSquare = sy * MapConstants.SquareWidth + sx;
                    PaintAt(sx, sy);
                    painting = true;
                }
                return;
            }
            if (!canvas.ScreenToHex(canvasRect, mouse, out int tile, out int hx, out int hy)) return;
            hoverTile = tile;
            switch (tool)
            {
                case ToolMode.Object:
                    PlaceObjectAt(tile);
                    break;
                case ToolMode.Select:
                    {
                        MapObject hit = map.FindObjectByTile(activeElevation, tile);
                        selectedObject = hit;
                        scriptIndexInput = hit != null ? hit.ScriptIndex.ToString() : "-1";
                        canvasDirty = true;
                        Repaint();
                        if (hit != null) statusMessage = "Selected " + ObjectName(hit) + " (id " + hit.Id + ", tile " + hit.Tile + "). See the Objects tab.";
                        else statusMessage = "No object on hex " + tile + ".";
                        break;
                    }
                case ToolMode.Delete:
                    {
                        MapObject hit = map.FindObjectByTile(activeElevation, tile);
                        if (hit == null) { statusMessage = "No object on hex " + tile + " to delete."; break; }
                        map.RemoveObject(hit);
                        if (selectedObject == hit) selectedObject = null;
                        MarkDirty();
                        statusMessage = "Deleted " + ObjectName(hit) + " (id " + hit.Id + ") from hex " + tile + ".";
                        break;
                    }
                case ToolMode.Entrance:
                    {
                        if (!map.HasElevation(activeElevation)) { map.EnsureElevation(activeElevation); MapEdgeFile.EnsureBlocks(edges, map); }
                        map.EnteringTile = tile;
                        map.EnteringElevation = activeElevation;
                        MarkDirty();
                        statusMessage = "Entering point set to hex " + tile + " (" + hx + ", " + hy + "), elevation " + activeElevation + ".";
                        break;
                    }
            }
        }

        private void PaintAt(int sx, int sy)
        {
            if (map == null) return;
            if (!map.HasElevation(activeElevation))
            {
                map.EnsureElevation(activeElevation);
                MapEdgeFile.EnsureBlocks(edges, map);
            }
            bool roof = tool == ToolMode.Roof;
            map.SetTileArtId(activeElevation, sy * MapConstants.SquareWidth + sx, roof, brushArtId, brushFlags, keepTileFlags);
            MarkDirty();
            statusMessage = "Painted " + (roof ? "roof" : "floor") + " tile " + brushArtId + " at square " + sx + ", " + sy + " (elevation " + activeElevation + ").";
        }

        /// <summary>Paints every square between the last square and the new square, so a fast drag leaves no gaps.</summary>
        private void PaintDragTo(int sx, int sy)
        {
            if (map == null) return;
            int target = sy * MapConstants.SquareWidth + sx;
            if (target == lastPaintedSquare) return;
            if (lastPaintedSquare < 0)
            {
                lastPaintedSquare = target;
                PaintAt(sx, sy);
                return;
            }
            int x = lastPaintedSquare % MapConstants.SquareWidth;
            int y = lastPaintedSquare / MapConstants.SquareWidth;
            int dx = Math.Abs(sx - x), stepX = x < sx ? 1 : -1;
            int dy = -Math.Abs(sy - y), stepY = y < sy ? 1 : -1;
            int err = dx + dy;
            int guard = 0;
            while ((x != sx || y != sy) && guard++ < 400)
            {
                int e2 = 2 * err;
                if (e2 >= dy && x != sx) { err += dy; x += stepX; }
                if (e2 <= dx && y != sy) { err += dx; y += stepY; }
                PaintAt(x, y);
            }
            lastPaintedSquare = target;
        }


        private Vector2 rightClickStart = new Vector2(-9999f, -9999f);
        private ToolMode toolBeforeSelect = ToolMode.Select;

        /// <summary>Right click: Select, or back to the tool used before it.</summary>
        private void ToggleSelectTool()
        {
            if (tool == ToolMode.Select) { if (toolBeforeSelect != ToolMode.Select) tool = toolBeforeSelect; }
            else { toolBeforeSelect = tool; tool = ToolMode.Select; }
            canvasDirty = true;
        }

        /// <summary>A "Hide" switch: pressed when the layer is hidden. Returns the new "show" value.</summary>
        private bool HideToggle(bool show, string label)
        {
            bool hidden = GUILayout.Toggle(!show, label, EditorStyles.toolbarButton, GUILayout.Width(56));
            if (hidden == show) canvasDirty = true;
            return !hidden;
        }
    }
}
