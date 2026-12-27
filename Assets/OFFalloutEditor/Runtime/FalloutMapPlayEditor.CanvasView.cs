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
            DrawMapBar();
            // Third row, under Hide and Show: the open maps as tabs.
            DrawMapTabBar();

            Rect canvasRect = GUILayoutUtility.GetRect(200f, 120f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            // Small minimum keeps the sprite strip on screen.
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
                        Rect mmRect = new Rect(canvasRect.xMax - 124f, canvasRect.yMax - 84f, 120f, 80f);
                        if (mmRect.Contains(mouse))
                        {
                            float bw = Mathf.Max(1f, canvas.BoundsMaxX - canvas.BoundsMinX);
                            float bh = Mathf.Max(1f, canvas.BoundsMaxY - canvas.BoundsMinY);
                            float wx = canvas.BoundsMinX + (mouse.x - mmRect.x) / mmRect.width * bw;
                            float wy = canvas.BoundsMaxY - (mouse.y - mmRect.y) / mmRect.height * bh;
                            canvas.PanToCenter(wx, wy, canvasRect);
                            canvasDirty = true;
                        }
                        else if (rulerActive && canvas.ScreenToHex(canvasRect, mouse, out int rt, out int _, out int _))
                        {
                            if (rulerA < 0 || (rulerA >= 0 && rulerB >= 0))
                            {
                                rulerA = rt;
                                rulerB = -1;
                                statusMessage = "Ruler: first point set. Click the second hex.";
                            }
                            else
                            {
                                rulerB = rt;
                                int dist = HexDistance(rulerA, rulerB);
                                statusMessage = "Ruler: " + dist + " hex" + (dist == 1 ? "" : "es") + " apart.";
                            }
                        }
                        else if (copyPropsActive && canvas.ScreenToHex(canvasRect, mouse, out int cpt, out int _, out int _))
                        {
                            MapObject hit = ObjectAt(cpt);
                            if (hit != null)
                            {
                                if (copyPropsSource == null || copyPropsSource == hit)
                                {
                                    copyPropsSource = hit;
                                    selectedObjects.Clear();
                                    selectedObjects.Add(hit);
                                    selectedObject = hit;
                                    scriptIndexInput = hit.ScriptIndex.ToString();
                                    canvasDirty = true;
                                    statusMessage = "Copy properties: source set. Click the target object.";
                                }
                                else
                                {
                                    hit.Flags = copyPropsSource.Flags;
                                    hit.LightDistance = copyPropsSource.LightDistance;
                                    hit.LightIntensity = copyPropsSource.LightIntensity;
                                    hit.ScriptIndex = copyPropsSource.ScriptIndex;
                                    MarkDirtyAs("Object edit");
                                    selectedObjects.Clear();
                                    selectedObjects.Add(hit);
                                    selectedObject = hit;
                                    scriptIndexInput = hit.ScriptIndex.ToString();
                                    canvasDirty = true;
                                    statusMessage = "Copied properties to " + ObjectName(hit) + ".";
                                    copyPropsSource = null;
                                }
                            }
                        }
                        else if (e.clickCount == 2 && (TryFollowLink(canvasRect, mouse) || TryOpenContents(canvasRect, mouse)))
                        {
                        }
                        else if (!HandleSelectDown(canvasRect, mouse))
                        {
                            HandleCanvasClick(canvasRect, mouse);
                        }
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
                    if (SelectDragging) { SelectDragTo(canvasRect, mouse); e.Use(); }
                    else if (GroupDragging && !panning) { GroupDragTo(canvasRect, mouse); e.Use(); }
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
                    if (SelectDragging) { SelectUp(canvasRect, mouse); e.Use(); }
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
                    if (e.shift)
                    {
                        brushArtId = Mathf.Clamp(brushArtId + (e.delta.y > 0 ? -1 : 1), 0, 4095);
                        statusMessage = "Brush tile art ID: " + brushArtId + ".";
                    }
                    else
                    {
                        float factor = e.delta.y > 0 ? 0.86f : 1.16f;
                        canvas.ZoomAt(canvasRect, mouse, canvas.Zoom * factor);
                        canvasDirty = true;
                    }
                    e.Use();
                }
                else if (e.type == EventType.KeyDown && inside && e.keyCode == KeyCode.Delete && selectedObjects.Count > 1)
                {
                    DeleteSelectedObjects();
                    e.Use();
                }
                else if (e.type == EventType.KeyDown && inside && e.keyCode == KeyCode.Delete && selectedObject != null)
                {
                    DeleteSelectedObject();
                    e.Use();
                }
                else if (e.type == EventType.KeyDown && inside && e.keyCode == KeyCode.Home)
                {
                    canvas.RequestFit();
                    canvasDirty = true;
                    statusMessage = "View reset.";
                    e.Use();
                }
            }

            // Draw the map texture only when something changed and only on Repaint. Cursor moves draw the hover
            // overlay above; several mouse events in one frame draw the map once.
            if ((canvasDirty || canvas.NeedsRedraw) && e.type == EventType.Repaint)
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

            DrawCanvasOverlays(canvasRect);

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
                        bool shift = Event.current != null && Event.current.shift;
                        if (shift)
                        {
                            if (hit == null) break;
                            if (selectedObjects.Contains(hit)) selectedObjects.Remove(hit);
                            else selectedObjects.Add(hit);
                            selectedObject = hit;
                            scriptIndexInput = hit.ScriptIndex.ToString();
                            statusMessage = selectedObjects.Count + " object(s) selected.";
                        }
                        else
                        {
                            selectedObjects.Clear();
                            selectedObject = hit;
                            if (hit != null) selectedObjects.Add(hit);
                            scriptIndexInput = hit != null ? hit.ScriptIndex.ToString() : "-1";
                            if (hit != null) statusMessage = "Selected " + ObjectName(hit) + " (id " + hit.Id + ", tile " + hit.Tile + "). See the Objects tab.";
                            else statusMessage = "No object on hex " + tile + ".";
                        }
                        canvasDirty = true;
                        break;
                    }
                case ToolMode.Delete:
                    {
                        if (selectedObjects.Count > 1)
                        {
                            int n = 0;
                            foreach (MapObject o in selectedObjects.ToList())
                            {
                                string b = RemoveBlockersOf(o);
                                map.RemoveObject(o);
                                n++;
                            }
                            selectedObjects.Clear();
                            selectedObject = null;
                            MarkDirtyAs("Delete object");
                            statusMessage = "Deleted " + n + " object(s).";
                            break;
                        }
                        MapObject hit = ObjectAt(tile);
                        if (hit == null) { statusMessage = "No object on hex " + tile + " to delete."; break; }
                        string blockers = RemoveBlockersOf(hit);
                        map.RemoveObject(hit);
                        if (selectedObject == hit) selectedObject = null;
                        selectedObjects.Remove(hit);
                        MarkDirtyAs("Delete object");
                        statusMessage = "Deleted " + ObjectName(hit) + " (id " + hit.Id + ") from hex " + tile + "." + blockers;
                        break;
                    }
                case ToolMode.Entrance:
                    {
                        if (!map.HasElevation(activeElevation)) { map.EnsureElevation(activeElevation); MapEdgeFile.EnsureBlocks(edges, map); }
                        map.EnteringTile = tile;
                        map.EnteringElevation = activeElevation;
                        MarkDirtyAs("Entrance");
                        statusMessage = "Entering point set to hex " + tile + " (" + hx + ", " + hy + "), elevation " + activeElevation + ".";
                        break;
                    }
            }
        }

    }
}
