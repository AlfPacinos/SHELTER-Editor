using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The settings and buttons of Select area, under the tool in the Build tab.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private string groupText = "";
        private (object, MapGroup, int, int) groupTextFor;

        /// <summary>The text is counted again only after a change: a whole map has thousands of objects.</summary>
        private string PanelText(MapGroup g)
        {
            var key = (groupState, g, g.Objects.Count, g.Squares.Count);
            if (!key.Equals(groupTextFor)) { groupTextFor = key; groupText = GroupText(g); }
            return groupText;
        }

        private void DrawGroupPanel()
        {
            GUILayout.Space(6);
            MapGroup g = Group;
            Box(g == null ? "Nothing is selected." : "Selected: " + PanelText(g) + ".");
            Mini("Take along (blockers go with their objects):");
            GUILayout.BeginHorizontal();
            groupOptions.Objects = GUILayout.Toggle(groupOptions.Objects, Tip(" Objects", "Area:Objects"));
            groupOptions.Floor = GUILayout.Toggle(groupOptions.Floor, Tip(" Floor", "Area:Floor"));
            groupOptions.Roof = GUILayout.Toggle(groupOptions.Roof, Tip(" Roof", "Area:Roof"));
            GUILayout.EndHorizontal();
            GUI.enabled = groupOptions.Floor;
            groupOptions.LeaveFloor = GUILayout.Toggle(groupOptions.LeaveFloor, Tip(" Leave floor behind"));
            groupOptions.TakeGround = GUILayout.Toggle(groupOptions.TakeGround, Tip(" Take the ground around it too"));
            GUI.enabled = g != null && g.HoldsStart;
            groupMoveStart = GUILayout.Toggle(groupMoveStart, Tip(" Move the player start too"));
            GUI.enabled = true;
            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            if (GroupButton("Copy", g != null)) { CopyGroup(); GUIUtility.ExitGUI(); }
            if (GroupButton("Paste", groupClip != null)) { StartPaste(groupClip); GUIUtility.ExitGUI(); }
            if (GroupButton("Duplicate", g != null)) { DuplicateGroup(); GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GroupButton("Turn", g != null)) { TurnGroup(); GUIUtility.ExitGUI(); }
            if (GroupButton("Delete", g != null)) { DeleteGroup(); GUIUtility.ExitGUI(); }
            if (GroupButton("Deselect", g != null || pasting != null)) { if (!StopGroupAction()) SetGroup(null); GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            Mini("Arrow keys move it: by one square, or by one hex when it has no walls, floor or roof.");
            GUILayout.Space(6);
            DrawStampPanel();
        }

        private static bool GroupButton(string label, bool on)
        {
            GUI.enabled = on;
            bool pressed = GUILayout.Button(Tip(label, "Area:" + label));
            GUI.enabled = true;
            return pressed;
        }
    }
}
