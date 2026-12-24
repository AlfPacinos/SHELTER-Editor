using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The dialogue graph's zoom, and its arrows.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private float graphZoom = 1f;

        /// <summary>Shows the whole dialogue, or as much of it as can still be read.</summary>
        private void FitGraph()
        {
            if (graph.Nodes.Count == 0 || graphArea.width < 1f) return;
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (DialogueNode n in graph.Nodes)
            {
                x0 = Mathf.Min(x0, n.X); y0 = Mathf.Min(y0, n.Y);
                x1 = Mathf.Max(x1, n.X + NodeW); y1 = Mathf.Max(y1, n.Y + NodeHeight(n));
            }
            graphZoom = Mathf.Clamp(Mathf.Min(graphArea.width / (x1 - x0 + 60f), (graphArea.height - 80f) / (y1 - y0 + 20f)), 0.4f, 1f);
            graphPan = new Vector2(30f - x0, 34f / graphZoom - y0);
        }

        /// <summary>The mouse wheel zooms around the pointer.</summary>
        private void ZoomGraph(Event e, Vector2 m)
        {
            float to = Mathf.Clamp(graphZoom * (e.delta.y > 0 ? 0.88f : 1.14f), 0.2f, 1.5f);
            graphPan += m * (graphZoom / to - 1f);
            graphZoom = to;
            e.Use();
        }

        /// <summary>Moves the graph so that a box is in view.</summary>
        private void ShowNode(DialogueNode n)
        {
            if (n == null) return;
            Rect r = NodeRect(n);
            float w = graphArea.width / graphZoom, h = graphArea.height / graphZoom;
            if (r.xMin >= 0 && r.yMin >= 0 && r.xMax <= w && r.yMax <= h) return;
            graphPan = new Vector2(w * 0.35f - n.X, h * 0.25f - n.Y);
        }

        /// <summary>Blue arrows: a node that goes on to another by itself.</summary>
        private void DrawRoutes()
        {
            foreach (DialogueNode n in graph.Nodes)
                foreach (DialogueStart s in n.Routes)
                    if (graph.Find(s.Node) is DialogueNode t) DrawArrow(new Vector2(n.X + graphPan.x + NodeW, n.Y + graphPan.y + NodeHead * 0.5f), new Vector2(t.X + graphPan.x, t.Y + graphPan.y + NodeHead * 0.5f), new Color(0.42f, 0.6f, 0.85f));
        }

        /// <summary>What a box shows of the NPC's line.</summary>
        private string NodeWords(DialogueNode n)
        {
            if (n.IsSilent) return "Says nothing: decides where the dialogue goes on.";
            string first = n.NpcText.Length > 0 || n.Lines.Count == 0 ? n.NpcText : n.Lines[0].Text;
            int more = n.Lines.Count - (n.NpcText.Length > 0 ? 0 : 1);
            return (more > 0 ? "[+" + more + "] " : "") + DialogueTexts.Shown(first, graph);
        }

        /// <summary>A straight line with a small head, drawn with rotated rectangles (no line drawing in Play mode IMGUI).</summary>
        private void DrawArrow(Vector2 a, Vector2 b, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 1f) return;
            float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            Matrix4x4 old = GUI.matrix;
            // In short pieces: a long turned rectangle is cut where it would leave the graph before turning.
            const float piece = 24f;
            var view = new Rect(0f, 0f, graphArea.width / graphZoom, graphArea.height / graphZoom);
            for (float at = 0f; at < len; at += piece)
            {
                Vector2 p = a + d * (at / len);
                if (!view.Contains(p) || !view.Contains(a + d * (Mathf.Min(at + piece, len) / len))) continue;
                Turn(old, angle, p);
                DrawRect(new Rect(p.x, p.y - 1f, Mathf.Min(piece, len - at), 2f), color);
                GUI.matrix = old;
            }
            GUI.matrix = old;
            if (!view.Contains(b)) return;
            Turn(old, angle, b);
            DrawRect(new Rect(b.x - 8f, b.y - 4f, 8f, 8f), color);
            GUI.matrix = old;
        }

        /// <summary>Turns what is drawn next around a point, inside the interface scale.</summary>
        private static void Turn(Matrix4x4 scale, float angle, Vector2 pivot)
        {
            GUI.matrix = Matrix4x4.identity;
            GUIUtility.RotateAroundPivot(angle, pivot);
            GUI.matrix = scale * GUI.matrix;
        }
    }
}
