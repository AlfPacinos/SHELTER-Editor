using System;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The Build tools by job, each group under its own heading.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private static readonly (string, ToolMode[])[] ToolGroups =
        {
            ("Basics", new[] { ToolMode.Select, ToolMode.Object, ToolMode.Delete, ToolMode.Entrance }),
            ("Ground", new[] { ToolMode.Floor, ToolMode.Roof, ToolMode.Fill, ToolMode.FillRect, ToolMode.Erase, ToolMode.Road }),
            ("Buildings", new[] { ToolMode.Building, ToolMode.WallLine, ToolMode.Door, ToolMode.Window }),
            ("Streets, ruins and caves", new[] { ToolMode.Street, ToolMode.Ruin }),
            ("Make it playable", new[] { ToolMode.ExitGrid, ToolMode.Blocker })
        };

        private void DrawToolGroup(string title, ToolMode[] tools)
        {
            Mini(title.ToUpperInvariant() + (title == "Buildings" || title.StartsWith("Streets") ? "  (work in progress)" : ""));
            string[] names = tools.Select(t => ToolNames[(int)t]).ToArray();
            int at = Array.IndexOf(tools, tool);
            int picked = GUILayout.SelectionGrid(at, UiTips.Tips(names, "Tool:"), 2);
            if (picked != at && picked >= 0) { tool = tools[picked]; canvasDirty = true; GUIUtility.ExitGUI(); }
            if (title == "Ground") DrawGroundPanel();
            GUI.enabled = moduleEdit == null;
            if (title == "Buildings" && GUILayout.Button(Tip("Tilesets..."))) { OpenTilesets(); GUIUtility.ExitGUI(); }
            if (tools.Contains(ToolMode.Ruin) && GUILayout.Button(Tip("Cave planner..."))) { OpenCavePlanner(); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            if (tools.Contains(tool)) DrawActiveTool();
            GUILayout.Space(5);
        }
    }
}
