using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The two rows of buttons above the dialogue designer: files and templates, then the work on the open dialogue.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const float DesignerBarHeight = (TopBarHeight - 26f) * 2f - 10f;

        private void DrawDesignerBar()
        {
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, DesignerBarHeight), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back to map"))) designerOpen = false;
            Divider();
            DrawStoryModeButtons();
            Divider();
            if (GUILayout.Button(Tip("New"))) NewFrom(DialogueGraph.CreateNew);
            if (GUILayout.Button(Tip("Greeting", "New dialogue from the greeting template"))) NewFrom(DialogueGraph.CreateGreeting);
            if (GUILayout.Button(Tip("Shop", "New dialogue from the shop template"))) NewFrom(DialogueGraph.CreateShop);
            if (GUILayout.Button(Tip("Quest giver", "New dialogue from the quest giver template"))) NewFrom(DialogueGraph.CreateQuestGiver);
            if (GUILayout.Button(Tip("Follower", "New dialogue from the follower template"))) NewFrom(DialogueGraph.CreateFollower);
            if (GUILayout.Button(Tip("Open..."))) ConfirmLose(graphDirty, "dialogue has", () => { pickerExt = ".JSON"; StartPicker(PickerMode.OpenFile, "Open dialogue (.json)", DesignerDir(), "", LoadGraph); });
            if (GUILayout.Button(Tip("From game..."))) OpenGameDialogues();
            if (GUILayout.Button(Tip("Save"))) SaveGraph(graphPath);
            if (GUILayout.Button(Tip("Save As..."))) SaveGraph(null);
            if (GUILayout.Button(Tip("Duplicate"))) { DuplicateGraph(); GUIUtility.ExitGUI(); }
            GUILayout.FlexibleSpace();
            OneLine(graph.ScriptName.ToUpperInvariant() + " - " + graph.NpcName, accentStyle);
            if (graphDirty) GUILayout.Label("unsaved", miniStyle);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Add node"))) AddNodeAt(new Vector2(graphArea.width * 0.4f, graphArea.height * 0.3f) / graphZoom);
            GUI.enabled = graph.Find(selNode) != null;
            if (GUILayout.Button(Tip("Delete node"))) DeleteNode(selNode);
            GUI.enabled = true;
            DrawGraphUndoButtons();
            string searched = graphSearch;
            Divider();
            GUILayout.Label(Tip("Find node"), GUILayout.Width(72));
            graphSearch = GUILayout.TextField(graphSearch, GUILayout.Width(170));
            if (GUILayout.Button(Tip("Replace...", "Replace in dialogue"))) graphReplaceOpen = !graphReplaceOpen;
            if (graphSearch.Length > 0 && graph != null)
            {
                int matches = graph.Nodes.Count(n => NodeMatches(n, graphSearch));
                GUILayout.Label(matches + " match" + (matches == 1 ? "" : "es"), miniStyle);
                // Only while typing: afterwards any other box can be picked.
                if (matches == 1 && searched != graphSearch)
                {
                    DialogueNode only = graph.Nodes.First(n => NodeMatches(n, graphSearch));
                    if (selNode != only.Id) { selNode = only.Id; selReply = -1; }
                }
            }
            if (GUILayout.Button(Tip("Arrange", "Arrange dialogue"))) { graph.Arrange(NodeHeight); graphDirty = true; FitGraph(); }
            if (GUILayout.Button(Tip("Fit", "Fit dialogue"))) FitGraph();
            Divider();
            if (GUILayout.Button(sim == null ? "Test / Simulate" : "Stop test", sim == null ? GUI.skin.button : accentStyleButton)) ToggleSim();
            if (GUILayout.Button(Tip("Export to game"))) ExportGraph(false);
            if (GUILayout.Button(Tip("Check story"))) CheckStory();
            int problemCount = (graphIssues != null ? graphIssues.Count : 0) + (graphWarnings != null ? graphWarnings.Count : 0);
            if (GUILayout.Button(Tip(problemCount > 0 ? "Problems (" + problemCount + ")" : "Problems",
                "Problems in dialogue"))) graphProblemsOpen = !graphProblemsOpen;
            if (GUILayout.Button(Tip("Export all"))) { ExportAllStory(); GUIUtility.ExitGUI(); }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();
        }
    }
}
