using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Find and replace of the words in all the lines and replies of the open dialogue.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool graphReplaceOpen;
        private string graphReplace = "", graphReplaceStatus = "";

        /// <summary>Changes every match of the words in Find node. All of it is one undo step.</summary>
        private void ApplyGraphReplace()
        {
            string term = graphSearch;
            if (graph == null || string.IsNullOrWhiteSpace(term)) { graphReplaceStatus = "Type the words to find first."; return; }
            if (graphReplace == term) { graphReplaceStatus = "The new text is the same as the text to find."; return; }
            TrackGraphChanges(true);
            int n = graph.ReplaceText(term, graphReplace);
            if (n == 0) { graphReplaceStatus = "No match for: " + term; return; }
            graphDirty = true;
            graphReplaceStatus = "Replaced " + n + " place" + (n == 1 ? "" : "s") + ". Undo takes it back in one step.";
            statusMessage = graphReplaceStatus;
            if (sim != null) RestartSim();
        }

        private Rect ReplaceBarRect()
        {
            float w = Mathf.Min(430f, graphArea.width - 16f);
            return new Rect(graphArea.xMax - w - 8f, graphArea.y + 32f, w, 118f);
        }

        /// <summary>The small bar over the graph: the new words, how many matches there are, and Replace all.</summary>
        private void DrawGraphReplaceBar()
        {
            if (ReplaceBarRect().width < 200f) return;
            bool have = !string.IsNullOrWhiteSpace(graphSearch);
            int matches = have ? graph.CountText(graphSearch) : 0;
            GUILayout.BeginArea(ReplaceBarRect(), boxStyle);
            GUILayout.BeginHorizontal();
            OneLine("Replace in the dialogue", boldStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(Tip("Close", "Replace close"), GUILayout.Width(52f))) { graphReplaceOpen = false; GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            Mini(!have ? "Type the words to find in Find node, at the top." : matches == 0 ? "No match." : matches + " match" + (matches == 1 ? "" : "es") + " in the lines and replies");
            graphReplace = TextField("Replace with", graphReplace);
            GUI.enabled = have && graphReplace != graphSearch;
            if (GUILayout.Button(Tip("Replace all", "Replace all in dialogue"), accentStyleButton)) { ApplyGraphReplace(); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            if (graphReplaceStatus.Length > 0) Mini(graphReplaceStatus);
            GUILayout.EndArea();
        }
    }
}
