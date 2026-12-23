using System;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// The Build tools by job. In front stands what a first map needs: ground, houses, a cave, a start and a way out. The rest
    /// waits under More tools.
    /// </summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const string PrefMoreTools = "OFFalloutEditor.Play.MoreTools", BasicsGroup = "Basics", BuildGroup = "Build", StartGroup = "Start and exits", GroundGroup = "More ground", TownGroup = "Streets and ruins", HelpersGroup = "Helpers";

        private static readonly (string, ToolMode[])[] ToolGroups =
        {
            (BasicsGroup, new[] { ToolMode.Select, ToolMode.Area, ToolMode.Object, ToolMode.Delete }),
            (BuildGroup, new[] { ToolMode.Floor, ToolMode.Building, ToolMode.WallLine, ToolMode.Door, ToolMode.Window, ToolMode.Cave }),
            (StartGroup, new[] { ToolMode.Entrance, ToolMode.ExitGrid })
        };

        private static readonly (string, ToolMode[])[] MoreToolGroups =
        {
            (GroundGroup, new[] { ToolMode.Roof, ToolMode.Fill, ToolMode.FillRect, ToolMode.Erase, ToolMode.Road }),
            (TownGroup, new[] { ToolMode.Street, ToolMode.Ruin }),
            (HelpersGroup, new[] { ToolMode.Blocker })
        };

        private int moreTools = -1;
        private bool MoreToolsOpen
        {
            get
            {
                if (moreTools < 0) moreTools = PlayerPrefs.GetInt(PrefMoreTools, 0);
                return moreTools > 0 || InMoreTools(tool);
            }
        }

        private static bool InMoreTools(ToolMode t) { return MoreToolGroups.Any(g => g.Item2.Contains(t)); }

        /// <summary>The short name on the button. The full name stands over the settings of the tool.</summary>
        private static string ShortToolName(ToolMode t)
        {
            switch (t)
            {
                case ToolMode.Floor: return "Floor";
                case ToolMode.Roof: return "Roof";
                case ToolMode.Delete: return "Delete";
                case ToolMode.Entrance: return "Entrance";
                case ToolMode.Building: return "Building";
                case ToolMode.WallLine: return "Wall";
                case ToolMode.Door: return "Door";
                case ToolMode.Window: return "Window";
                case ToolMode.Cave: return "Cave";
                case ToolMode.Road: return "Road";
                case ToolMode.Blocker: return "Blocker";
                case ToolMode.ExitGrid: return "Exit grid";
                case ToolMode.Street: return "Street";
                case ToolMode.Ruin: return "Ruin";
                default: return ToolNames[(int)t];
            }
        }

        private void DrawToolGroups()
        {
            foreach (var g in ToolGroups) DrawToolGroup(g.Item1, g.Item2);
            bool open = MoreToolsOpen;
            if (GUILayout.Button(Tip(open ? "v  More tools" : ">  More tools", "More tools"))) { SetMoreTools(!open); GUIUtility.ExitGUI(); }
            if (open) foreach (var g in MoreToolGroups) DrawToolGroup(g.Item1, g.Item2);
            if (!ToolGroups.Concat(MoreToolGroups).Any(g => g.Item2.Contains(tool))) DrawActiveTool();
        }

        /// <summary>Opens or closes More tools. Closing it puts away a tool that is in it.</summary>
        private void SetMoreTools(bool open)
        {
            if (!open && InMoreTools(tool)) { tool = ToolMode.Select; canvasDirty = true; }
            moreTools = open ? 1 : 0;
            PlayerPrefs.SetInt(PrefMoreTools, moreTools);
        }

        private void DrawToolGroup(string title, ToolMode[] tools)
        {
            Mini(title.ToUpperInvariant());
            GUIContent[] names = tools.Select(t => Tip(ShortToolName(t), "Tool:" + ToolNames[(int)t])).ToArray();
            int at = Array.IndexOf(tools, tool);
            int picked = GUILayout.SelectionGrid(at, names, sidePanelWidth < 290f ? 2 : 3);
            if (picked != at && picked >= 0) { tool = tools[picked]; canvasDirty = true; GUIUtility.ExitGUI(); }
            // After New the ground panel is open: then it stands in front, not under More tools.
            if (groundOpen ? title == BuildGroup : title == GroundGroup) DrawGroundPanel();
            GUI.enabled = moduleEdit == null;
            if (title == HelpersGroup && GUILayout.Button(Tip("Tilesets..."))) { OpenTilesets(); GUIUtility.ExitGUI(); }
            if (title == BuildGroup && GUILayout.Button(Tip("Cave planner..."))) { OpenCavePlanner(); GUIUtility.ExitGUI(); }
            if (title == BuildGroup && GUILayout.Button(Tip("Encounter planner..."))) { OpenEncounterPlanner(); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            if (tools.Contains(tool)) DrawActiveTool();
            GUILayout.Space(5);
        }
    }
}
