using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The dialogue designer's problems list: every check error and warning as a row, click to select its box.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool graphProblemsOpen;
        private Vector2 graphProblemsScroll;
        private DialogueGraph graphExportBaseline;

        private void DrawGraphProblemsPanel()
        {
            FindGraphIssues();
            float w = 360f;
            if (w > graphArea.width - 16f) w = graphArea.width - 16f;
            if (w < 200f) return;
            float h = Mathf.Min(320f, graphArea.height - 40f);
            if (h < 80f) return;
            GUILayout.BeginArea(new Rect(graphArea.x + 8f, graphArea.y + 8f, w, h), boxStyle);
            GUILayout.BeginHorizontal();
            OneLine("Problems in the dialogue", boldStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(Tip("Close"), GUILayout.Width(52f))) { graphProblemsOpen = false; GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            int total = graphIssues.Count + graphWarnings.Count;
            if (total == 0) { Mini("No problems found."); GUILayout.EndArea(); return; }
            graphProblemsScroll = GUILayout.BeginScrollView(
                graphProblemsScroll, false, true, GUIStyle.none, theme.verticalScrollbar, GUILayout.ExpandHeight(true));
            var btnStyle = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleLeft, wordWrap = true };
            foreach (string issue in graphIssues)
                if (GUILayout.Button("Error: " + issue, btnStyle)) SelectProblem(issue);
            foreach (string warning in graphWarnings)
                if (GUILayout.Button("Warning: " + warning, btnStyle)) SelectProblem(warning);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        /// <summary>Selects the box (and the reply, when it can be found) a problem is about.</summary>
        private void SelectProblem(string text)
        {
            int reply;
            int id = ProblemTarget(graph, text, out reply);
            if (id < 0) return;
            selNode = id;
            selReply = reply;
        }

        /// <summary>Remembers the dialogue as it was at the last export, so edited boxes can be marked.</summary>
        private void MarkExported()
        {
            if (graph == null) return;
            graphExportBaseline = DialogueGraph.FromJson(graph.ToJson());
        }

        /// <summary>True when a box differs from the dialogue as it was at the last export.</summary>
        private bool NodeChangedSinceExport(DialogueNode n)
        {
            if (graphExportBaseline == null || n == null) return false;
            DialogueNode old = graphExportBaseline.Find(n.Id);
            if (old == null) return true;
            return JsonUtility.ToJson(old) != JsonUtility.ToJson(n);
        }

        /// <summary>The box a problem message is about, or -1. The reply is its index when the message names one, else -1.</summary>
        private static int ProblemTarget(DialogueGraph g, string text, out int reply)
        {
            reply = -1;
            if (g == null || string.IsNullOrEmpty(text)) return -1;
            DialogueNode node = g.Nodes.Where(n => n.Title.Length > 0 && text.StartsWith(n.Title + ": ", System.StringComparison.Ordinal))
                .OrderByDescending(n => n.Title.Length).FirstOrDefault();
            if (node == null) return -1;
            if (text.Contains("reply points at a missing node"))
                for (int i = 0; i < node.Replies.Count; i++)
                    if (node.Replies[i].Target >= 0 && g.Find(node.Replies[i].Target) == null) { reply = i; break; }
            else if (text.Contains("failed check points at a missing node"))
                for (int j = 0; j < node.Replies.Count; j++)
                    if (node.Replies[j].Check != CheckKind.None && node.Replies[j].FailTarget >= 0
                        && g.Find(node.Replies[j].FailTarget) == null) { reply = j; break; }
            return node.Id;
        }
    }
}