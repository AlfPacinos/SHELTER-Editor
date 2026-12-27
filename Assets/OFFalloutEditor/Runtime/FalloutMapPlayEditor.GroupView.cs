using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Select area on the map and in the Build tab: the box, the marks, the see-through copy, the keys and the buttons.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private static readonly Color GroupEdge = new Color(1f, 0.85f, 0.2f, 0.9f), GroupInside = new Color(0.55f, 0.9f, 1f, 0.75f), GroupClash = new Color(1f, 0.25f, 0.2f, 0.95f);
        private const int MostMarks = 3000;
        /// <summary>First square of the drag, or -1; and the square under the mouse now.</summary>
        private int groupStart = -1, groupEnd;
        private bool groupMoving, groupAdd, groupRemove;
        private int groupHexStart, groupHexEnd;
        private GroupGhost groupGhost;
        private object groupGhostOf;
        private bool groupGhostRoofs;
        private (object, Vector2Int, int, bool) groupMarksFor;
        private List<int> groupEdgeHexes = new List<int>(), groupObjectHexes = new List<int>(), groupClashHexes = new List<int>();

        private bool GroupDragging { get { return groupStart >= 0; } }

        /// <summary>A click with Select area. False for the other tools.</summary>
        private bool HandleGroupDown(Rect canvasRect, Vector2 mouse)
        {
            if (tool != ToolMode.Area) return false;
            Event e = Event.current;
            if (!canvas.ScreenToSquare(canvasRect, mouse, out int sx, out int sy)) return true;
            canvas.ScreenToHex(canvasRect, mouse, out int hex, out _, out _);
            GroupDown(sy * 100 + sx, hex, e.shift, e.control || e.command);
            return true;
        }

        private void GroupDown(int square, int hex, bool add, bool remove)
        {
            if (pasting != null) { PasteAt(hex); return; }
            groupAdd = add;
            groupRemove = remove && !add;
            groupMoving = !groupAdd && !groupRemove && Group != null && map.HasElevation(activeElevation) && group.Squares.Contains(square) && hex >= 0;
            groupStart = groupEnd = square;
            groupHexStart = groupHexEnd = hex;
        }

        private void GroupDragTo(Rect canvasRect, Vector2 mouse)
        {
            if (canvas.ScreenToSquare(canvasRect, mouse, out int sx, out int sy)) groupEnd = sy * 100 + sx;
            if (canvas.ScreenToHex(canvasRect, mouse, out int hex, out _, out _)) groupHexEnd = hex;
        }

        /// <summary>How far the drag moves the selection, counted from where it was picked up.</summary>
        private Vector2Int GroupDragStep(GroupLift lift)
        {
            return DragStepOf(lift, groupStart, groupEnd, groupHexStart, groupHexEnd);
        }

        /// <summary>How far a drag moves a lifted group, counted from where it was picked up.</summary>
        private static Vector2Int DragStepOf(GroupLift lift, int startSquare, int endSquare, int startHex, int endHex)
        {
            Vector2Int shift = lift.Whole
                ? startSquare < 0 || endSquare < 0 ? Vector2Int.zero : HexShift.OfSquares(startSquare % 100 - endSquare % 100, endSquare / 100 - startSquare / 100)
                : HexShift.Between(startHex, endHex);
            Vector2Int by = lift.By + shift;
            return lift.Fit(ref by) ? by : lift.By;
        }

        private void GroupUp()
        {
            int from = groupStart;
            bool moving = groupMoving;
            CommitPendingEdit();
            if (moving && Group != null) MoveGroup(GroupDragStep(PickUpGroup()));
            groupStart = -1;
            groupMoving = false;
            if (moving) return;
            // A click beside the selection lets go of it.
            if (from == groupEnd && !groupAdd && !groupRemove && Group != null) { SetGroup(null); statusMessage = "Nothing is selected."; return; }
            SelectSquares(from, groupEnd, groupAdd, groupRemove);
        }

        /// <summary>Stops a paste or a drag. False when there was none.</summary>
        private bool StopGroupAction()
        {
            if (pasting == null && !GroupDragging) return false;
            pasting = null;
            groupStart = -1;
            groupMoving = false;
            statusMessage = "Stopped. The map did not change.";
            return true;
        }

        private void HandleGroupKeys()
        {
            Event e = Event.current;
            if (e.type != EventType.KeyDown || GUIUtility.keyboardControl != 0 || map == null || e.alt) return;
            if (GroupKey(e.keyCode, e.control || e.command)) e.Use();
        }

        private bool GroupKey(KeyCode key, bool ctrl)
        {
            if (ctrl && key == KeyCode.V) { if (groupClip == null && tool != ToolMode.Area) return false; StartPaste(groupClip); return true; }
            if (tool != ToolMode.Area) return false;
            if (key == KeyCode.Escape) { if (!StopGroupAction() && Group != null) { SetGroup(null); statusMessage = "Nothing is selected."; } return true; }
            // Delete never reaches an object picked before with another tool.
            if (Group == null || GroupDragging || pasting != null) return key == KeyCode.Delete;
            if (ctrl)
            {
                if (key == KeyCode.C) CopyGroup();
                else if (key == KeyCode.D) DuplicateGroup();
                else return false;
                return true;
            }
            switch (key)
            {
                case KeyCode.LeftArrow: NudgeGroup(-1, 0); return true;
                case KeyCode.RightArrow: NudgeGroup(1, 0); return true;
                case KeyCode.UpArrow: NudgeGroup(0, -1); return true;
                case KeyCode.DownArrow: NudgeGroup(0, 1); return true;
                case KeyCode.Delete: DeleteGroup(); return true;
                case KeyCode.R: TurnGroup(); return true;
                default: return false;
            }
        }

        private string GroupHint()
        {
            if (pasting != null) return "Click to put the copy down. Esc or a right click stops.";
            return Group == null ? "Drag a box over what you want to move, copy or delete." : "Drag inside the box to move it. Shift + drag adds, Ctrl + drag takes away.";
        }

        /// <summary>The box, what is in it, what is in the way, and the see-through copy that follows the mouse.</summary>
        private void DrawGroup(Rect canvasRect)
        {
            if (Event.current.type != EventType.Repaint || tool != ToolMode.Area) { if (tool != ToolMode.Area) pasting = null; return; }
            if (pasting != null)
            {
                if (hoverTile < 0) return;
                Vector2Int to = pasting.StepTo(hoverTile);
                if (!pasting.Pieces.Fit(ref to)) return;
                ShowGhost(canvasRect, pasting, pasting, to);
                ShowMarks(canvasRect, pasting.Pieces, to, null);
                return;
            }
            if (GroupDragging && !groupMoving)
            {
                List<int> box = BoxSquares(groupStart, groupEnd);
                canvas.DrawHexMarks(canvasRect, EdgeHexes(new HashSet<int>(box)), groupRemove ? GroupClash : GroupEdge);
                if (Group == null || !(groupAdd || groupRemove)) return;
            }
            if (Group == null) return;
            if (!groupMoving) { ShowMarks(canvasRect, group.Lift, group.Lift == null ? Vector2Int.zero : group.Lift.By, group); return; }
            GroupLift lift = PickUpGroup();
            Vector2Int by = GroupDragStep(lift);
            if (by != lift.By)
            {
                if (!ReferenceEquals(groupGhostOf, lift) || groupGhostRoofs != canvas.ShowRoofs) MakeGhost(GroupClip.Of(map, group, lift, gameFolder), lift);
                groupGhost?.Draw(canvas, canvasRect, by);
            }
            ShowMarks(canvasRect, lift, by, group);
        }

        private void ShowGhost(Rect canvasRect, GroupClip clip, object key, Vector2Int by)
        {
            if (!ReferenceEquals(groupGhostOf, key) || groupGhostRoofs != canvas.ShowRoofs) MakeGhost(clip, key);
            groupGhost?.Draw(canvas, canvasRect, by);
        }

        private void MakeGhost(GroupClip clip, object key)
        {
            DropGhost();
            groupGhost = GroupGhost.Of(clip, canvas.Art, canvas.ShowRoofs);
            groupGhostOf = key;
            groupGhostRoofs = canvas.ShowRoofs;
        }

        private void DropGhost()
        {
            groupGhost?.Dispose();
            groupGhost = null;
            groupGhostOf = null;
        }

        private void ShowMarks(Rect canvasRect, GroupLift lift, Vector2Int by, MapGroup g)
        {
            var key = ((object)lift ?? g, by, map.Objects[activeElevation].Count, canvas.ShowWallBlockers);
            if (!key.Equals(groupMarksFor))
            {
                groupMarksFor = key;
                HashSet<int> squares = lift == null || !HexShift.Whole(by, out int columns, out int rows) ? g != null && !groupMoving ? g.Squares : new HashSet<int>()
                    : new HashSet<int>(lift.Squares.Select(s => HexShift.Square(s, columns, rows)).Where(s => s >= 0));
                groupEdgeHexes = EdgeHexes(squares);
                groupObjectHexes = (lift != null && lift.Options.Objects ? lift.Home.Select(h => HexShift.Hex(h, by)) : g == null || lift != null ? Enumerable.Empty<int>() : g.Objects.Select(o => o.Tile)).Distinct().Take(MostMarks).ToList();
                groupClashHexes = lift == null || (g != null && by == Vector2Int.zero && !lift.Pasted && !lift.Turned) ? new List<int>() : InTheWay(lift, by).Select(o => o.Tile).Distinct().Take(MostMarks).ToList();
            }
            canvas.DrawHexMarks(canvasRect, groupObjectHexes, GroupInside);
            canvas.DrawHexMarks(canvasRect, groupEdgeHexes, GroupEdge);
            canvas.DrawHexMarks(canvasRect, groupClashHexes, GroupClash);
        }

        private static List<int> EdgeHexes(HashSet<int> squares)
        {
            return squares.Where(s => GroupGround.Near(s, false).Count(squares.Contains) < 4).SelectMany(CaveBrush.HexesOfSquare).ToList();
        }
    }
}
