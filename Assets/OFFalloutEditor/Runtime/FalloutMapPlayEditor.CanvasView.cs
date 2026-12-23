using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private void DrawCanvasArea()
        {
            GUILayout.BeginVertical(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Zoom -"), GUILayout.Width(66)))
            {
                Rect r = GetCanvasRectForZoom();
                canvas.ZoomAt(r, new Vector2(r.x + r.width * 0.5f, r.y + r.height * 0.5f), canvas.Zoom / 1.25f);
                canvasDirty = true;
            }
            if (GUILayout.Button(Tip("Zoom +"), GUILayout.Width(66)))
            {
                Rect r = GetCanvasRectForZoom();
                canvas.ZoomAt(r, new Vector2(r.x + r.width * 0.5f, r.y + r.height * 0.5f), canvas.Zoom * 1.25f);
                canvasDirty = true;
            }
            if (GUILayout.Button(Tip("Fit"), GUILayout.Width(44))) { canvas.RequestFit(); canvasDirty = true; }
            GUILayout.Label(string.Format("Zoom {0:0}%   Elevation {1}   Tool: {2}", canvas.Zoom * 100f, activeElevation, ToolNames[(int)tool]), miniStyle);
            GUILayout.FlexibleSpace();
            if (map != null)
            {
                if (tool == ToolMode.Floor || tool == ToolMode.Roof)
                {
                    string cell = hoverSqX >= 0 ? "square " + hoverSqX + ", " + hoverSqY + " (#" + (hoverSqY * MapConstants.SquareWidth + hoverSqX) + ")" : "";
                    GUILayout.Label(cell, miniStyle);
                }
                else
                {
                    string hex = hoverTile >= 0 ? "hex " + (hoverTile % MapConstants.HexWidth) + ", " + (hoverTile / MapConstants.HexWidth) + "  tile #" + hoverTile : "";
                    GUILayout.Label(hex, miniStyle);
                }
            }
            GUILayout.EndHorizontal();
            // Second row: layers to hide and markers to show.
            GUILayout.BeginHorizontal(GUILayout.Height(24));
            GUILayout.Label("Hide:", miniStyle, GUILayout.Width(37));
            canvas.ShowWalls = HideToggle(canvas.ShowWalls, "Walls");
            canvas.ShowRoofs = HideToggle(canvas.ShowRoofs, "Roofs");
            canvas.ShowObjects = HideToggle(canvas.ShowObjects, "Objects");
            canvas.ShowCritters = HideToggle(canvas.ShowCritters, "Critters");
            GUILayout.Space(10);
            GUILayout.Label("Show:", miniStyle, GUILayout.Width(42));
            canvas.ShowHexGrid = ShowToggle(canvas.ShowHexGrid, "Hex grid", true);
            canvas.ShowScrollBlockers = ShowToggle(canvas.ShowScrollBlockers, "Scroll blockers", false);
            canvas.ShowWallBlockers = ShowToggle(canvas.ShowWallBlockers, "Wall blockers", false);
            canvas.ShowExitGrids = ShowToggle(canvas.ShowExitGrids, "Exit grids", false);
            canvas.ShowLights = ShowToggle(canvas.ShowLights, "Lights", false);
            SetIdle(ShowToggle(canvas.ShowIdle, "Idle", false));
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            // Third row, under Hide and Show: the open maps as tabs.
            DrawMapTabBar();

            Rect canvasRect = GUILayoutUtility.GetRect(200f, 120f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true)); // small minimum keeps the sprite strip on screen
            DrawSpriteStrip();
            // The Layout pass gives a dummy rect: no hover, input or redraw there, or the hover flips every frame.
            if (Event.current.type == EventType.Layout) { GUILayout.EndVertical(); return; }
            lastCanvasRect = canvasRect;
            if (map == null)
            {
                GUI.Label(canvasRect, "No map loaded.");
                GUILayout.EndVertical();
                return;
            }

            Event e = Event.current;
            Vector2 mouse = e.mousePosition;
            bool inside = canvasRect.Contains(mouse);

            int ph = -1, psx = -1, psy = -1;
            if (inside)
            {
                canvas.ScreenToHex(canvasRect, mouse, out ph, out int dummyX, out int dummyY);
                if (tool == ToolMode.Floor || tool == ToolMode.Roof)
                {
                    if (!canvas.ScreenToSquare(canvasRect, mouse, out psx, out psy)) { psx = -1; psy = -1; }
                }
            }
            if (ph != hoverTile || psx != hoverSqX || psy != hoverSqY)
            {
                hoverTile = ph;
                hoverSqX = psx;
                hoverSqY = psy;
                // The hover outline is a GUI overlay; the map texture does not change.
            }

            if (inside || panning || painting || buildDragging || GroupDragging)
            {
                if (e.type == EventType.MouseDown && inside)
                {
                    history.BreakGroup();
                    GUIUtility.keyboardControl = 0;
                    if (e.button == 0 && !e.alt)
                    {
                        if (e.clickCount != 2 || !TryFollowLink(canvasRect, mouse) && !TryOpenContents(canvasRect, mouse)) HandleCanvasClick(canvasRect, mouse);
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
                    if (GroupDragging && !panning) { GroupDragTo(canvasRect, mouse); e.Use(); }
                    else if (mapToolDragging) { MapToolDrag(canvasRect, mouse); e.Use(); }
                    else if (panning)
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
                    else if (buildDragging)
                    {
                        if (canvas.ScreenToHex(canvasRect, mouse, out int bt, out int bx, out int by)) UpdateBuildDrag(bt);
                        e.Use();
                    }
                }
                else if (e.type == EventType.MouseUp)
                {
                    if (GroupDragging && e.button == 0) { GroupUp(); e.Use(); }
                    if (mapToolDragging) { MapToolUp(); e.Use(); }
                    // A right click without dragging switches to Select, and back to the last tool.
                    if (e.button == 1 && panning && (mouse - rightClickStart).sqrMagnitude < 16f) ToggleSelectTool();
                    if (buildDragging) { FinishBuildDrag(); e.Use(); }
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
            DrawIdleCritters(canvasRect);
            canvas.DrawMarkers(canvasRect, map, activeElevation, protos);
            canvas.DrawHoverOverlay(canvasRect, hoverTile);
            DrawPlacementGhost(canvasRect);
            DrawBuildPreview(canvasRect);
            DrawMapToolPreview(canvasRect);
            DrawModuleFrame(canvasRect);
            DrawRuinGhost(canvasRect);
            DrawBlockerMarks(canvasRect);
            DrawDayMarks(canvasRect);
            DrawGroup(canvasRect);
            DrawIssueMark(canvasRect);

            DrawRect(new Rect(canvasRect.x, canvasRect.y, canvasRect.width, 1), new Color(0, 0, 0, 0.8f));
            DrawRect(new Rect(canvasRect.x, canvasRect.yMax - 1, canvasRect.width, 1), new Color(0, 0, 0, 0.8f));

            MapLine(canvasRect, canvasRect.y + 7f, ToolHint(), overlayStyle);
            MapLine(canvasRect, canvasRect.yMax - 31f, statusMessage, overlaySmallStyle);
            if (!map.HasElevation(activeElevation))
            {
                GUI.Label(new Rect(canvasRect.x + 12, canvasRect.y + 36, canvasRect.width - 24, 22), "Elevation " + activeElevation + " is not present. Paint or place an object to create it.", overlayStyle);
            }
            GUILayout.EndVertical();
        }

        private Rect GetCanvasRectForZoom()
        {
            if (lastCanvasRect.width < 50f || lastCanvasRect.height < 50f)
                return new Rect(400f, 110f, Mathf.Max(100f, UiWidth - 420f), Mathf.Max(100f, UiHeight - 140f));
            return lastCanvasRect;
        }
        private void HandleCanvasClick(Rect canvasRect, Vector2 mouse)
        {
            if (PickDayHex(canvasRect, mouse)) return;
            if (HandleGroupDown(canvasRect, mouse) || HandleMapToolDown(canvasRect, mouse)) return;
            if (tool == ToolMode.Floor || tool == ToolMode.Roof)
            {
                if (canvas.ScreenToSquare(canvasRect, mouse, out int sx, out int sy))
                {
                    lastPaintedSquare = sy * MapConstants.SquareWidth + sx;
                    LinesUpSand(tool == ToolMode.Roof);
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
                case ToolMode.Building:
                case ToolMode.WallLine:
                    BeginBuildDrag(tile);
                    break;
                case ToolMode.Ruin:
                    PlaceRuinAt(tile);
                    break;
                case ToolMode.Door:
                case ToolMode.Window:
                    ClickDoorOrWindow(tile);
                    break;
                case ToolMode.Select:
                    {
                        MapObject hit = ObjectAt(tile);
                        selectedObject = hit;
                        scriptIndexInput = hit != null ? hit.ScriptIndex.ToString() : "-1";
                        canvasDirty = true;
                        if (hit != null) statusMessage = "Selected " + ObjectName(hit) + " (id " + hit.Id + ", tile " + hit.Tile + "). See the Objects tab.";
                        else statusMessage = "No object on hex " + tile + ".";
                        break;
                    }
                case ToolMode.Delete:
                    {
                        MapObject hit = ObjectAt(tile);
                        if (hit == null) { statusMessage = "No object on hex " + tile + " to delete."; break; }
                        string blockers = RemoveBlockersOf(hit);
                        map.RemoveObject(hit);
                        if (selectedObject == hit) selectedObject = null;
                        MarkDirtyAs("Move object");
                        statusMessage = "Deleted " + ObjectName(hit) + " (id " + hit.Id + ") from hex " + tile + "." + blockers;
                        break;
                    }
                case ToolMode.Entrance:
                    {
                        if (!map.HasElevation(activeElevation)) { map.EnsureElevation(activeElevation); MapEdgeFile.EnsureBlocks(edges, map); }
                        map.EnteringTile = tile;
                        map.EnteringElevation = activeElevation;
                        MarkDirtyAs("Move object");
                        statusMessage = "Entering point set to hex " + tile + " (" + hx + ", " + hy + "), elevation " + activeElevation + ".";
                        break;
                    }
            }
        }
    }
}
