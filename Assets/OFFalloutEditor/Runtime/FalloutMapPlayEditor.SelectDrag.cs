using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Select tool: Shift+click, lasso selection, and dragging the whole selection to move it.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private int selectLassoStart = -1, selectLassoEnd = -1;
        private bool selectLassoAdd, selectLassoRemove;
        private MapObject selectDragObject;
        private int selectDragStartHex = -1, selectDragHex = -1;
        private int selectDragStartSquare = -1, selectDragEndSquare = -1;
        private bool selectDragMoved;
        private Vector2Int selectDragStep;
        private MapGroup selectDragGroup;
        private GroupLift selectDragLift;
        private static readonly GroupOptions SelectDragOptions = new GroupOptions { Objects = true };

        /// <summary>The map the drag began on. After Undo or on another tab there is another one, and the drag is over.</summary>
        private FalloutMap selectDragMap;

        private bool SelectDragging { get { return selectDragMap == map && (selectDragObject != null || selectLassoStart >= 0); } }

        private void DropSelectDrag()
        {
            selectLassoStart = selectLassoEnd = -1;
            selectLassoAdd = selectLassoRemove = false;
            selectDragObject = null;
            selectDragStartHex = selectDragHex = -1;
            selectDragStartSquare = selectDragEndSquare = -1;
            selectDragStep = Vector2Int.zero;
            selectDragMoved = false;
            selectDragGroup = null;
            selectDragLift = null;
        }

        /// <summary>Select tool press: starts a lasso on empty ground, or a move drag on a selected object.</summary>
        private bool HandleSelectDown(Rect canvasRect, Vector2 mouse)
        {
            if (tool != ToolMode.Select || map == null) return false;
            Event e = Event.current;
            if (!canvas.ScreenToHex(canvasRect, mouse, out int hex, out int _, out int _)) return false;
            MapObject hit = ObjectAt(hex);
            bool shift = e.shift, ctrl = e.control || e.command;
            DropSelectDrag();
            selectDragMap = map;
            if (hit == null)
            {
                if (!canvas.ScreenToSquare(canvasRect, mouse, out int sx, out int sy)) return false;
                selectLassoStart = selectLassoEnd = sy * 100 + sx;
                selectLassoAdd = shift;
                selectLassoRemove = ctrl && !shift;
                statusMessage = "Lasso: drag over objects to select them.";
                return true;
            }
            if (!shift && !ctrl && selectedObjects.Contains(hit))
            {
                selectDragObject = hit;
                selectDragStartHex = selectDragHex = hex;
                selectDragStartSquare = selectDragEndSquare = canvas.ScreenToSquare(canvasRect, mouse, out int dsx, out int dsy) ? dsy * 100 + dsx : -1;
                selectDragStep = Vector2Int.zero;
                selectDragMoved = false;
                selectDragGroup = MapGroup.OfObjects(map, activeElevation, selectedObjects, protos, canvas.Art);
                selectDragLift = selectDragGroup.Objects.Count == 0 ? null
                    : selectDragGroup.PickUp(map, SelectDragOptions, protos == null ? null : protos.TileNames, GameSand);
                if (selectDragLift != null && selectDragLift.Covers.Count == 0) selectDragLift = null;
                return true;
            }
            return false;
        }

        private void SelectDragTo(Rect canvasRect, Vector2 mouse)
        {
            if (selectLassoStart >= 0)
            {
                if (canvas.ScreenToSquare(canvasRect, mouse, out int lsx, out int lsy)) selectLassoEnd = lsy * 100 + lsx;
                canvasDirty = true;
                return;
            }
            if (selectDragObject == null) return;
            if (canvas.ScreenToSquare(canvasRect, mouse, out int esx, out int esy)) selectDragEndSquare = esy * 100 + esx;
            if (!canvas.ScreenToHex(canvasRect, mouse, out int hex, out int _, out int _)) return;
            selectDragHex = hex;
            if (selectDragLift == null) return;
            selectDragStep = DragStepOf(selectDragLift, selectDragStartSquare, selectDragEndSquare, selectDragStartHex, selectDragHex);
            selectDragMoved = selectDragStep != selectDragLift.By;
            if (selectDragMoved) statusMessage = "Moving " + selectedObjects.Count + " object(s). Release to drop.";
            canvasDirty = true;
        }

        private void SelectUp(Rect canvasRect, Vector2 mouse)
        {
            if (selectLassoStart >= 0)
            {
                int from = selectLassoStart, to = selectLassoEnd;
                bool add = selectLassoAdd, remove = selectLassoRemove;
                DropSelectDrag();
                if (from == to && !add && !remove)
                {
                    selectedObjects.Clear();
                    selectedObject = null;
                    scriptIndexInput = "-1";
                    statusMessage = "Nothing is selected.";
                    canvasDirty = true;
                    return;
                }
                MapGroup picked = map == null || !map.HasElevation(activeElevation) ? null
                    : MapGroup.Pick(map, activeElevation, BoxSquares(from, to), protos, canvas.Art);
                List<MapObject> found = picked == null ? new List<MapObject>() : picked.Objects;
                if (add)
                {
                    foreach (MapObject o in found) if (!selectedObjects.Contains(o)) selectedObjects.Add(o);
                }
                else if (remove)
                {
                    foreach (MapObject o in found) selectedObjects.Remove(o);
                }
                else
                {
                    selectedObjects.Clear();
                    selectedObjects.AddRange(found);
                }
                if (selectedObjects.Count > 0)
                {
                    selectedObject = selectedObjects[selectedObjects.Count - 1];
                    scriptIndexInput = selectedObject.ScriptIndex.ToString();
                }
                else
                {
                    selectedObject = null;
                    scriptIndexInput = "-1";
                }
                statusMessage = selectedObjects.Count == 0 ? "Nothing is selected."
                    : selectedObjects.Count + " object(s) selected. Drag one to move them.";
                canvasDirty = true;
                return;
            }
            if (selectDragObject == null) return;
            MapObject picked2 = selectDragObject;
            MapGroup moving = selectDragGroup;
            Vector2Int by = selectDragStep;
            bool moved = selectDragMoved && moving != null && by != Vector2Int.zero;
            DropSelectDrag();
            if (moved)
            {
                MoveGroupWith(moving, SelectDragOptions, by);
                selectedObjects.RemoveAll(o => o == null || !map.Objects[o.Elevation].Contains(o));
                if (selectedObject == null || !selectedObjects.Contains(selectedObject)) selectedObject = selectedObjects.LastOrDefault();
                scriptIndexInput = selectedObject != null ? selectedObject.ScriptIndex.ToString() : "-1";
            }
            else
            {
                selectedObjects.Clear();
                selectedObjects.Add(picked2);
                selectedObject = picked2;
                scriptIndexInput = picked2.ScriptIndex.ToString();
                statusMessage = "Selected " + ObjectName(picked2) + " (id " + picked2.Id + ", tile " + picked2.Tile + ").";
            }
            canvasDirty = true;
        }

        /// <summary>Draws the lasso box and marks the selected object hexes while the Select tool is active.</summary>
        private void DrawSelectOverlay(Rect canvasRect)
        {
            if (tool != ToolMode.Select || Event.current == null || Event.current.type != EventType.Repaint) return;
            if (selectLassoStart >= 0 && SelectDragging)
            {
                List<int> box = BoxSquares(selectLassoStart, selectLassoEnd);
                canvas.DrawHexMarks(canvasRect, EdgeHexes(new HashSet<int>(box)), selectLassoRemove ? GroupClash : GroupEdge);
                return;
            }
            if (SelectDragging && selectDragObject != null && selectDragMoved && selectDragLift != null && selectDragGroup != null)
            {
                GroupClip clip = GroupClip.Of(map, selectDragGroup, selectDragLift, gameFolder);
                ShowGhost(canvasRect, clip, selectDragLift, selectDragStep);
                List<int> homes = selectDragLift.Home.Select(h => HexShift.Hex(h, selectDragStep)).Where(h => h >= 0).ToList();
                canvas.DrawHexMarks(canvasRect, homes, GroupInside);
                List<int> clash = InTheWayIn(selectDragLift, selectDragStep, selectDragGroup).Select(o => o.Tile).Distinct().ToList();
                canvas.DrawHexMarks(canvasRect, clash, GroupClash);
                return;
            }
            var tiles = selectedObjects.Where(o => o != null && o.Tile >= 0 && o.Elevation == activeElevation).Select(o => o.Tile).ToList();
            if (tiles.Count == 0) return;
            canvas.DrawHexMarks(canvasRect, tiles, new Color(0.55f, 0.9f, 1f, 0.55f));
        }
    }
}
