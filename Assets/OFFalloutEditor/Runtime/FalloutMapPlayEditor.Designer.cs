using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The dialogue designer: a full screen with the conversation as a graph of NPC lines and player replies.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const float NodeW = 240f, NodeHead = 23f, NodeText = 42f, ReplyRow = 21f;
        private const string PrefCompiler = "OFFalloutEditor.Play.Sslc";

        private bool designerOpen;
        private DialogueGraph graph;
        private string graphPath = "";
        private bool graphDirty;
        private int selNode = -1, selReply = -1;
        private Vector2 graphPan = new Vector2(20, 20);
        private int dragNode = -1;
        private bool graphPanning;
        private int linkNode = -1, linkReply = -1;
        private bool linkFail;
        private Rect graphArea;
        private GameNames gameNames;
        private QuestBook questBook;
        private string compilerPath = "";

        private void OpenDesigner()
        {
            designerOpen = true;
            if (graph == null) graph = DialogueGraph.CreateNew("NEWNPC");
            if (gameNames == null) gameNames = GameNames.Load(gameFs);
            if (questBook == null) questBook = QuestBook.Load(gameFs);
            compilerPath = PlayerPrefs.GetString(PrefCompiler, "");
        }

        private void DrawDesigner()
        {
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back to map"))) designerOpen = false;
            Divider();
            if (GUILayout.Button(Tip("New"))) ConfirmLose(graphDirty, "dialogue has", () => { graph = DialogueGraph.CreateNew("NEWNPC"); graphPath = ""; graphDirty = false; selNode = selReply = -1; sim = null; });
            if (GUILayout.Button(Tip("Open..."))) ConfirmLose(graphDirty, "dialogue has", () => StartPicker(PickerMode.OpenFile, "Open dialogue (.json)", DesignerDir(), "", LoadGraph));
            if (GUILayout.Button(Tip("Save"))) SaveGraph(graphPath);
            if (GUILayout.Button(Tip("Save As..."))) SaveGraph(null);
            Divider();
            if (GUILayout.Button(Tip("Add node"))) AddNodeAt(new Vector2(graphArea.width * 0.4f, graphArea.height * 0.3f));
            GUI.enabled = graph.Find(selNode) != null;
            if (GUILayout.Button(Tip("Delete node"))) { graph.RemoveNode(selNode); selNode = selReply = -1; graphDirty = true; }
            GUI.enabled = true;
            Divider();
            if (GUILayout.Button(sim == null ? "Test / Simulate" : "Stop test", sim == null ? GUI.skin.button : accentStyleButton)) ToggleSim();
            if (GUILayout.Button(Tip("Export to game"))) ExportGraph();
            GUILayout.FlexibleSpace();
            GUILayout.Label(graph.ScriptName.ToUpperInvariant() + " - " + graph.NpcName, accentStyle);
            if (graphDirty) GUILayout.Label("unsaved", miniStyle);
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();

            float top = TopBarHeight - 24f, inspectorW = Mathf.Clamp(UiWidth * 0.32f, 320f, 460f);
            graphArea = new Rect(0, top, UiWidth - inspectorW - 4f, UiHeight - top);
            DrawGraph(graphArea);
            GUILayout.BeginArea(new Rect(UiWidth - inspectorW, top, inspectorW, UiHeight - top));
            if (sim != null) DrawSimPanel(); else DrawInspector();
            KeepTip(); GUILayout.EndArea();
        }

        private string DesignerDir()
        {
            string dir = string.IsNullOrEmpty(gameFolder) ? "" : Path.Combine(gameFolder, "scripts_src");
            return Directory.Exists(dir) ? dir : DefaultMapDir();
        }

        private void LoadGraph(string path)
        {
            try
            {
                graph = DialogueGraph.FromJson(File.ReadAllText(path));
                graphPath = path;
                graphDirty = false;
                selNode = selReply = -1;
                sim = null;
            }
            catch (Exception ex) { ShowMessage("Could not open dialogue", ex.Message); }
        }

        private void SaveGraph(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                pickerExt = ".JSON";
                StartPicker(PickerMode.SaveFile, "Save dialogue (.json)", DesignerDir(), graph.ScriptName.ToLowerInvariant() + ".json", p => SaveGraph(p));
                return;
            }
            try
            {
                bool other = !string.Equals(path, graphPath, StringComparison.OrdinalIgnoreCase);
                SafeFile.Write(path, new System.Text.UTF8Encoding(false).GetBytes(graph.ToJson()), other);
                graphPath = path;
                graphDirty = false;
                statusMessage = "Saved dialogue " + path;
            }
            catch (Exception ex) { ShowMessage("Could not save dialogue", ex.Message); }
        }

        private void ExportGraph()
        {
            var issues = graph.Validate();
            if (string.IsNullOrEmpty(gameFolder)) { ShowMessage("Export to game", "Load the game folder first."); return; }
            if (issues.Count > 0) { ShowMessage("Fix these first", string.Join("\n", issues)); return; }
            var old = DialogueExport.WouldReplace(graph, gameFolder, compilerPath);
            if (old.Count == 0) { WriteExport(); return; }
            ShowConfirm("Replace these files?", string.Join("\n", old) + "\n\nThey are already there. Each old file is kept once as .bak; a .bak that is already there stays as it is.", WriteExport);
        }

        private void WriteExport()
        {
            try { ShowMessage("Exported", DialogueExport.Export(graph, gameFolder, compilerPath)); }
            catch (Exception ex) { ShowMessage("Could not export", ex.Message); }
        }

        private DialogueNode AddNodeAt(Vector2 graphPoint)
        {
            DialogueNode n = graph.AddNode(graphPoint.x - graphPan.x, graphPoint.y - graphPan.y);
            n.NpcText = "...";
            selNode = n.Id;
            selReply = -1;
            graphDirty = true;
            return n;
        }

        private static float NodeHeight(DialogueNode n) { return NodeHead + NodeText + Mathf.Max(1, n.Replies.Count) * ReplyRow + 6f; }
        private Rect NodeRect(DialogueNode n) { return new Rect(n.X + graphPan.x, n.Y + graphPan.y, NodeW, NodeHeight(n)); }
        private Vector2 PortOf(DialogueNode n, int reply, bool fail)
        {
            Rect r = NodeRect(n);
            return new Vector2(r.xMax + (fail ? 10f : 0f), r.y + NodeHead + NodeText + reply * ReplyRow + ReplyRow * 0.5f);
        }

        private DialogueNode NodeAt(Vector2 p) { return graph.Nodes.LastOrDefault(n => NodeRect(n).Contains(p)); }

        private void DrawGraph(Rect area)
        {
            Event e = Event.current;
            if (e.type == EventType.Repaint) DrawRect(area, ThemeBg);
            GUI.BeginGroup(area);
            Vector2 m = e.mousePosition;
            bool inside = new Rect(0, 0, area.width, area.height).Contains(m);
            // Arrows first, so the boxes cover their ends.
            foreach (DialogueNode n in graph.Nodes)
                for (int i = 0; i < n.Replies.Count; i++)
                {
                    DialogueReply r = n.Replies[i];
                    DialogueNode t = graph.Find(r.Target);
                    if (t != null) DrawArrow(PortOf(n, i, false), new Vector2(t.X + graphPan.x, t.Y + graphPan.y + NodeHead * 0.5f), ThemeAccent);
                    DialogueNode f = r.Check != CheckKind.None ? graph.Find(r.FailTarget) : null;
                    if (f != null) DrawArrow(PortOf(n, i, true), new Vector2(f.X + graphPan.x, f.Y + graphPan.y + NodeHead), new Color(0.85f, 0.3f, 0.25f));
                }
            if (linkNode >= 0 && graph.Find(linkNode) != null) DrawArrow(PortOf(graph.Find(linkNode), linkReply, linkFail), m, Color.white);
            foreach (DialogueNode n in graph.Nodes) DrawNodeBox(n);
            if (graph.Nodes.Count == 0) GUI.Label(new Rect(20, 20, 400, 22), "Double-click to add a node.", miniStyle);
            GUI.Label(new Rect(8, area.height - 22, area.width - 16, 20), "Drag a title to move a node. Drag a reply's dot to a node to link it, or to empty space for a new node. Right drag pans. Double-click adds a node.", miniStyle);
            HandleGraphInput(e, m, inside);
            GUI.EndGroup();
        }

        private void DrawNodeBox(DialogueNode n)
        {
            Rect r = NodeRect(n);
            bool selected = n.Id == selNode;
            bool start = graph.Starts.Any(s => s.Node == n.Id);
            if (Event.current.type == EventType.Repaint)
            {
                DrawRect(new Rect(r.x - 1, r.y - 1, r.width + 2, r.height + 2), selected ? ThemeAccent : ThemeEdge);
                DrawRect(r, ThemePanel);
                DrawRect(new Rect(r.x, r.y, r.width, NodeHead), start ? new Color32(70, 92, 60, 255) : ThemeRaised);
            }
            GUI.Label(new Rect(r.x + 6, r.y + 2, r.width - 12, NodeHead - 2), (start ? "START  " : "") + n.Title, boldStyle);
            GUI.Label(new Rect(r.x + 6, r.y + NodeHead + 2, r.width - 12, NodeText - 4), n.NpcText, miniWrap);
            if (n.Replies.Count == 0) GUI.Label(new Rect(r.x + 6, r.y + NodeHead + NodeText, r.width - 12, ReplyRow), "(no replies)", miniStyle);
            for (int i = 0; i < n.Replies.Count; i++)
            {
                DialogueReply rep = n.Replies[i];
                Rect row = new Rect(r.x, r.y + NodeHead + NodeText + i * ReplyRow, r.width, ReplyRow);
                if (Event.current.type == EventType.Repaint && selected && i == selReply) DrawRect(row, ThemeHover);
                string tags = (rep.Conditions.Count > 0 ? "? " : "") + (rep.Check != CheckKind.None ? "% " : "") + (rep.Actions.Count > 0 ? "! " : "");
                GUI.Label(new Rect(row.x + 6, row.y + 2, row.width - 20, row.height), tags + (rep.Target < 0 && rep.Check == CheckKind.None ? "[end] " : "") + rep.Text, miniStyle);
                if (Event.current.type == EventType.Repaint)
                {
                    DrawRect(new Rect(row.xMax - 6, row.y + 6, 8, 8), ThemeAccent);
                    if (rep.Check != CheckKind.None) DrawRect(new Rect(row.xMax + 6, row.y + 6, 8, 8), new Color(0.85f, 0.3f, 0.25f));
                }
            }
        }

        private void HandleGraphInput(Event e, Vector2 m, bool inside)
        {
            if (e.type == EventType.MouseDown && inside)
            {
                if (e.button == 1 || e.button == 2) { graphPanning = true; e.Use(); return; }
                if (e.button != 0) return;
                foreach (DialogueNode n in graph.Nodes.AsEnumerable().Reverse())
                {
                    for (int i = 0; i < n.Replies.Count; i++)
                    {
                        if (Vector2.Distance(m, PortOf(n, i, false)) < 9f) { linkNode = n.Id; linkReply = i; linkFail = false; e.Use(); return; }
                        if (n.Replies[i].Check != CheckKind.None && Vector2.Distance(m, PortOf(n, i, true) + new Vector2(4, 0)) < 9f) { linkNode = n.Id; linkReply = i; linkFail = true; e.Use(); return; }
                    }
                    Rect r = NodeRect(n);
                    if (!r.Contains(m)) continue;
                    selNode = n.Id;
                    float y = m.y - r.y - NodeHead - NodeText;
                    selReply = y >= 0 ? Mathf.Min(n.Replies.Count - 1, (int)(y / ReplyRow)) : -1;
                    if (m.y < r.y + NodeHead) dragNode = n.Id;
                    GUIUtility.keyboardControl = 0;
                    e.Use();
                    return;
                }
                if (e.clickCount == 2) AddNodeAt(m);
                else { selNode = selReply = -1; GUIUtility.keyboardControl = 0; }
                e.Use();
            }
            else if (e.type == EventType.MouseDrag)
            {
                if (graphPanning) { graphPan += e.delta; e.Use(); }
                else if (dragNode >= 0 && graph.Find(dragNode) is DialogueNode d) { d.X += e.delta.x; d.Y += e.delta.y; graphDirty = true; e.Use(); }
                else if (linkNode >= 0) e.Use();
            }
            else if (e.type == EventType.MouseUp || e.rawType == EventType.MouseUp)
            {
                if (linkNode >= 0 && graph.Find(linkNode) is DialogueNode from && linkReply < from.Replies.Count)
                {
                    DialogueNode target = NodeAt(m);
                    if (target == null && inside) target = AddNodeAt(m);
                    if (target != null)
                    {
                        if (linkFail) from.Replies[linkReply].FailTarget = target.Id; else from.Replies[linkReply].Target = target.Id;
                        graphDirty = true;
                    }
                }
                graphPanning = false;
                dragNode = linkNode = -1;
            }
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
            for (float at = 0f; at < len; at += piece)
            {
                Vector2 p = a + d * (at / len);
                Turn(old, angle, p);
                DrawRect(new Rect(p.x, p.y - 1f, Mathf.Min(piece, len - at), 2f), color);
                GUI.matrix = old;
            }
            GUI.matrix = old;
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
