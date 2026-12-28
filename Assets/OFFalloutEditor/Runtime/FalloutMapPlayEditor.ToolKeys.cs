using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>One key for each tool, Q to pick from the map, and the arrow keys and R for selected objects.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        // T tests the map, R turns, Q picks: these three are taken.
        private static readonly (KeyCode Key, ToolMode Tool)[] ToolKeys =
        {
            (KeyCode.S, ToolMode.Select), (KeyCode.A, ToolMode.Area), (KeyCode.P, ToolMode.Object), (KeyCode.X, ToolMode.Delete),
            (KeyCode.F, ToolMode.Floor), (KeyCode.B, ToolMode.Building), (KeyCode.W, ToolMode.WallLine), (KeyCode.D, ToolMode.Door),
            (KeyCode.N, ToolMode.Window), (KeyCode.C, ToolMode.Cave), (KeyCode.E, ToolMode.Entrance), (KeyCode.G, ToolMode.ExitGrid),
            (KeyCode.O, ToolMode.Roof), (KeyCode.L, ToolMode.Fill), (KeyCode.K, ToolMode.FillRect), (KeyCode.Z, ToolMode.Erase),
            (KeyCode.H, ToolMode.Road), (KeyCode.J, ToolMode.Street), (KeyCode.U, ToolMode.Ruin), (KeyCode.M, ToolMode.Blocker),
            (KeyCode.V, ToolMode.Basement), (KeyCode.Y, ToolMode.Upstairs), (KeyCode.I, ToolMode.Spray)
        };

        /// <summary>Where the map area begins on the screen: keys come with a mouse place of the whole window.</summary>
        private Vector2 canvasCorner;

        private static string KeyOf(ToolMode t) { return ToolKeys.First(k => k.Tool == t).Key.ToString(); }

        /// <summary>The button of a tool, with its key in the tooltip.</summary>
        private static GUIContent ToolLabel(ToolMode t)
        {
            GUIContent c = Tip(ShortToolName(t), "Tool:" + ToolNames[(int)t]);
            return new GUIContent(c.text, c.tooltip + " Key: " + KeyOf(t) + ".");
        }

        private static string ToolKeyList()
        {
            return string.Concat(ToolKeys.Select(k => k.Key + " — " + ToolNames[(int)k.Tool] + "\n"));
        }

        private void HandleToolKeys()
        {
            Event e = Event.current;
            if (e.type != EventType.KeyDown || e.control || e.command || e.alt || e.shift || GUIUtility.keyboardControl != 0 || map == null) return;
            if (MapKey(e.keyCode, e.mousePosition - canvasCorner)) e.Use();
        }

        private bool MapKey(KeyCode key, Vector2 mouse)
        {
            if (SelectDragging || GroupDragging || buildDragging || mapToolDragging || painting || panning) return false;
            if (tool == ToolMode.Select && selectedObjects.Count > 0)
                switch (key)
                {
                    case KeyCode.LeftArrow: NudgeSelected(-1, 0); return true;
                    case KeyCode.RightArrow: NudgeSelected(1, 0); return true;
                    case KeyCode.UpArrow: NudgeSelected(0, -1); return true;
                    case KeyCode.DownArrow: NudgeSelected(0, 1); return true;
                    case KeyCode.R: RotateSelected(); canvasDirty = true; return true;
                }
            if (key == KeyCode.Q)
            {
                if (!lastCanvasRect.Contains(mouse)) return false;
                PickUnderMouse(mouse);
                return true;
            }
            foreach (var k in ToolKeys) if (k.Key == key) { TakeTool(k.Tool); return true; }
            return false;
        }

        private void TakeTool(ToolMode wanted)
        {
            if (wanted == tool) return;
            if (tool == ToolMode.Area) StopGroupAction();
            if (wanted == ToolMode.Select) toolBeforeSelect = tool; // A right click goes back to it.
            if (copyPropsOnce) SetCopyProperties(false);
            tool = wanted;
            statusMessage = ToolNames[(int)wanted] + ". Its settings are in the Build tab.";
            canvasDirty = true;
        }

        private Vector2Int nudgeWay;

        /// <summary>An arrow key: the selected objects go one hex, with their blockers.</summary>
        private void NudgeSelected(int right, int down)
        {
            CommitPendingEdit();
            MapGroup group = MapGroup.OfObjects(map, activeElevation, selectedObjects, protos, canvas.Art);
            if (group.Objects.Count == 0) return;
            GroupLift lift = group.PickUp(map, SelectDragOptions, protos == null ? null : protos.TileNames, GameSand);
            if (lift.Covers.Count == 0) return;
            // Up and down go left and right in turn: the way counts from the first of these key presses.
            if (!ReferenceEquals(groupNudge, history.State)) nudgeWay = Vector2Int.zero;
            Vector2Int step = lift.Whole ? HexShift.OfSquares(right - down, down)
                : down != 0 ? HexShift.Row(nudgeWay, down) : new Vector2Int(32 * right, 0);
            Vector2Int before = lift.By;
            MoveGroupWith(group, SelectDragOptions, before + step, true);
            nudgeWay += (group.Lift ?? lift).By - before; // At the edge of the map it may not move at all.
            canvasDirty = true;
        }
    }
}
