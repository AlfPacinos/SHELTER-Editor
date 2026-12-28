using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The row above the dialogue designer: the menus and the few buttons that are used all the time. Find stands on the boxes.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const float DesignerBarHeight = TopBarHeight - 26f;

        private void DrawDesignerBar()
        {
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, DesignerBarHeight), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back to map"))) designerOpen = false;
            Divider();
            DrawStoryModeButtons();
            Divider();
            DrawStoryMenuHeads();
            Divider();
            if (GUILayout.Button(Tip("Save"))) SaveGraph(graphPath);
            DrawGraphUndoButtons();
            Divider();
            if (GUILayout.Button(Tip(sim == null ? "Test / Simulate" : "Stop test"), accentStyleButton)) ToggleSim();
            if (GUILayout.Button(Tip("Export to game"))) ExportGraph(false);
            int problems = (graphIssues != null ? graphIssues.Count : 0) + (graphWarnings != null ? graphWarnings.Count : 0);
            if (GUILayout.Button(Tip(problems > 0 ? "Problems (" + problems + ")" : "Problems", "Problems in dialogue"))) graphProblemsOpen = !graphProblemsOpen;
            GUILayout.FlexibleSpace();
            OneLine(graph.ScriptName.ToUpperInvariant() + " - " + graph.NpcName, accentStyle);
            if (graphDirty) GUILayout.Label("unsaved", miniStyle);
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();
        }

        private Rect FindBarRect() { return new Rect(graphArea.xMax - 334f, graphArea.y, 330f, 28f); }

        /// <summary>Find node, at the right end of the strip over the boxes.</summary>
        private void DrawFindBar()
        {
            if (Event.current.type == EventType.Repaint) DrawRect(FindBarRect(), ThemePanel);
            GUILayout.BeginArea(FindBarRect());
            GUILayout.Space(2f);
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            string searched = graphSearch;
            if (graphSearch.Length > 0)
            {
                int matches = graph.Nodes.Count(n => NodeMatches(n, graphSearch));
                GUILayout.Label(matches + " match" + (matches == 1 ? "" : "es"), miniStyle);
            }
            GUILayout.Label(Tip("Find node"), GUILayout.Width(72));
            graphSearch = GUILayout.TextField(graphSearch, GUILayout.Width(160));
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();
            // Only while typing: afterwards any other box can be picked.
            if (searched == graphSearch || graphSearch.Length == 0 || graph.Nodes.Count(n => NodeMatches(n, graphSearch)) != 1) return;
            DialogueNode only = graph.Nodes.First(n => NodeMatches(n, graphSearch));
            if (selNode != only.Id) { selNode = only.Id; selReply = -1; }
        }
    }
}
