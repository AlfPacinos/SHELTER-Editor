using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The dialogue designer: a full screen with the conversation as a graph of NPC lines and player replies.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const float NodeW = 240f, NodeHead = 23f, NodeText = 42f, NodeInfo = 30f, ReplyRow = 21f;
        private const string PrefCompiler = "OFFalloutEditor.Play.Sslc";

        private bool designerOpen;
        private DialogueGraph graph;
        private string graphPath = "";
        private bool graphDirty;
        private int selNode = -1, selReply = -1;
        private string graphSearch = "";
        private Vector2 graphPan = new Vector2(20, 20);
        private int dragNode = -1;
        private bool graphPanning;
        private int linkNode = -1, linkReply = -1;
        private bool linkFail;
        private Rect graphArea;
        private GameNames gameNames;
        private QuestBook questBook;
        private string compilerPath = "";

        private void EnsureStoryData()
        {
            if (gameNames == null) gameNames = GameNames.Load(gameFs);
            if (questBook == null) questBook = QuestBook.Load(gameFs);
        }

        private void OpenDesigner()
        {
            designerOpen = true;
            questEditorOpen = false;
            EnsureStoryData();
            if (graph == null)
            {
                string last = PlayerPrefs.GetString("OFFalloutEditor.Play.LastDialogue", "");
                if (last.Length > 0 && File.Exists(last)) { try { graph = DialogueGraph.FromJson(File.ReadAllText(last)); graphPath = last; graphDirty = false; } catch { graph = DialogueGraph.CreateNew("NEWNPC"); } }
                else graph = DialogueGraph.CreateNew("NEWNPC");
            }
            compilerPath = PlayerPrefs.GetString(PrefCompiler, "");
        }

        /// <summary>The two views of the story editor: dialogues and quests in one screen.</summary>
        private void DrawStoryModeButtons()
        {
            bool inQuests = questEditorOpen;
            if (GUILayout.Button(Tip("Dialogues", "Story:Dialogues"), inQuests ? GUI.skin.button : accentStyleButton) && inQuests)
            {
                OpenDesigner();
                GUIUtility.ExitGUI();
            }
            if (GUILayout.Button(Tip("Quests", "Story:Quests"), inQuests ? accentStyleButton : GUI.skin.button) && !inQuests)
            {
                OpenQuestEditor();
                GUIUtility.ExitGUI();
            }
        }

        private static bool NodeMatches(DialogueNode n, string term)
        {
            string hay = n.Title + " " + n.NpcText + " " + n.Comment;
            return hay.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void DrawDesigner()
        {
            HandleDesignerKeys();
            TrackGraphChanges(false);
            FindGraphIssues();
            if (graphExportBaseline == null && graph != null) MarkExported();
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back to map"))) designerOpen = false;
            Divider();
            DrawStoryModeButtons();
            Divider();
            if (GUILayout.Button(Tip("New"))) ConfirmLose(graphDirty, "dialogue has", () => { graph = DialogueGraph.CreateNew("NEWNPC"); gameDialogues = null; graphZoom = 1f; graphPan = new Vector2(20, 20); graphPath = ""; graphDirty = false; selNode = selReply = -1; sim = null; });
            if (GUILayout.Button(Tip("Greeting", "New dialogue from the greeting template"))) ConfirmLose(graphDirty, "dialogue has", () => { graph = DialogueGraph.CreateGreeting("NEWNPC"); gameDialogues = null; graphZoom = 1f; graphPan = new Vector2(20, 20); graphPath = ""; graphDirty = false; selNode = selReply = -1; sim = null; });
            if (GUILayout.Button(Tip("Shop", "New dialogue from the shop template"))) ConfirmLose(graphDirty, "dialogue has", () => { graph = DialogueGraph.CreateShop("NEWNPC"); gameDialogues = null; graphZoom = 1f; graphPan = new Vector2(20, 20); graphPath = ""; graphDirty = false; selNode = selReply = -1; sim = null; });
            if (GUILayout.Button(Tip("Quest giver", "New dialogue from the quest giver template"))) ConfirmLose(graphDirty, "dialogue has", () => { graph = DialogueGraph.CreateQuestGiver("NEWNPC"); gameDialogues = null; graphZoom = 1f; graphPan = new Vector2(20, 20); graphPath = ""; graphDirty = false; selNode = selReply = -1; sim = null; });
            if (GUILayout.Button(Tip("Follower", "New dialogue from the follower template")))
                ConfirmLose(graphDirty, "dialogue has", () =>
                {
                    graph = DialogueGraph.CreateFollower("NEWNPC"); gameDialogues = null; graphZoom = 1f; graphPan = new Vector2(20, 20);
                    graphPath = ""; graphDirty = false; selNode = selReply = -1; sim = null;
                });
            if (GUILayout.Button(Tip("Open..."))) ConfirmLose(graphDirty, "dialogue has", () => { pickerExt = ".JSON"; StartPicker(PickerMode.OpenFile, "Open dialogue (.json)", DesignerDir(), "", LoadGraph); });
            if (GUILayout.Button(Tip("From game..."))) OpenGameDialogues();
            if (GUILayout.Button(Tip("Save"))) SaveGraph(graphPath);
            if (GUILayout.Button(Tip("Save As..."))) SaveGraph(null);
            if (GUILayout.Button(Tip("Duplicate"))) { DuplicateGraph(); GUIUtility.ExitGUI(); }
            Divider();
            if (GUILayout.Button(Tip("Add node"))) AddNodeAt(new Vector2(graphArea.width * 0.4f, graphArea.height * 0.3f) / graphZoom);
            GUI.enabled = graph.Find(selNode) != null;
            if (GUILayout.Button(Tip("Delete node"))) DeleteNode(selNode);
            GUI.enabled = true;
            DrawGraphUndoButtons();
            graphSearch = TextField("Find node", graphSearch);
            if (GUILayout.Button(Tip("Replace...", "Replace in dialogue"))) graphReplaceOpen = !graphReplaceOpen;
            if (graphSearch.Length > 0 && graph != null)
            {
                int matches = graph.Nodes.Count(n => NodeMatches(n, graphSearch));
                GUILayout.Label(matches + " match" + (matches == 1 ? "" : "es"), miniStyle);
                if (matches == 1)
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
            OneLine(graph.ScriptName.ToUpperInvariant() + " - " + graph.NpcName, accentStyle);
            if (graphDirty) GUILayout.Label("unsaved", miniStyle);
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();

            float top = TopBarHeight - 24f, inspectorW = Mathf.Clamp(UiWidth * 0.32f, 320f, 460f);
            graphArea = new Rect(0, top, UiWidth - inspectorW - 4f, UiHeight - top);
            if (gameDialogues != null) DrawGameDialogues(graphArea); else DrawGraph(graphArea);
            if (graphReplaceOpen && graph != null && gameDialogues == null) DrawGraphReplaceBar();
            if (graphProblemsOpen && graph != null && gameDialogues == null) DrawGraphProblemsPanel();
            GUILayout.BeginArea(new Rect(UiWidth - inspectorW, top, inspectorW, UiHeight - top));
            if (sim != null) DrawSimPanel(); else DrawInspector();
            KeepTip(); GUILayout.EndArea();
        }

        /// <summary>The folder of the last dialogue file: exporting makes scripts_src, but the files stay where they were saved.</summary>
        private const string PrefTalkDir = "OFFalloutEditor.Play.TalkDir";

        private string DesignerDir()
        {
            string last = PlayerPrefs.GetString(PrefTalkDir, "");
            if (last.Length > 0 && Directory.Exists(last)) return last;
            string dir = string.IsNullOrEmpty(gameFolder) ? "" : Path.Combine(gameFolder, "scripts_src");
            return Directory.Exists(dir) ? dir : DefaultMapDir();
        }

        private void LoadGraph(string path)
        {
            try
            {
                graph = DialogueGraph.FromJson(File.ReadAllText(path));
                gameDialogues = null;
                graphPath = path;
                PlayerPrefs.SetString(PrefTalkDir, Path.GetDirectoryName(path));
                graphDirty = false;
                selNode = selReply = -1;
                sim = null;
                MarkExported();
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
                PlayerPrefs.SetString(PrefTalkDir, Path.GetDirectoryName(path));
                PlayerPrefs.SetString("OFFalloutEditor.Play.LastDialogue", path);
                graphDirty = false;
                statusMessage = "Saved dialogue " + path;
            }
            catch (Exception ex) { ShowMessage("Could not save dialogue", ex.Message); }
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

        private float NodeTextHeight(DialogueNode n)
        {
            if (n == null) return NodeText;
            string words = NodeWords(n);
            if (miniWrap == null) return NodeText;
            float h = miniWrap.CalcHeight(new GUIContent(words), NodeW - 12f);
            if (h < 1f) h = NodeText;
            return Mathf.Max(NodeText, Mathf.Ceil(h) + 4f);
        }
        private float NodeHeight(DialogueNode n)
        {
            float h = NodeHead + NodeInfo + NodeTextHeight(n);
            if (n.Replies.Count == 0) h += ReplyRow;
            else foreach (DialogueReply r in n.Replies) h += ReplyHeight(r);
            return h + 6f;
        }
        private string ReplyLabel(DialogueReply rep)
        {
            string tags = (DialogueGraph.StopsTalk(rep) ? "[never again] " : "") + (rep.Conditions.Count > 0 ? "? " : "") + (rep.Check != CheckKind.None ? "% " : "") + (rep.Actions.Count > 0 ? "! " : "");
            return tags + (rep.Target == DialogueReply.GoBack ? "[back] " : rep.Target < 0 && rep.Check == CheckKind.None ? "[end] " : "") + DialogueTexts.Shown(rep.Text, graph);
        }
        private float ReplyHeight(DialogueReply rep)
        {
            if (miniWrap == null) return ReplyRow;
            float h = miniWrap.CalcHeight(new GUIContent(ReplyLabel(rep)), NodeW - 20f);
            if (h < 1f) h = ReplyRow;
            return Mathf.Max(ReplyRow, Mathf.Ceil(h) + 2f);
        }
        private float ReplyOffset(DialogueNode n, int index)
        {
            float y = 0f;
            for (int i = 0; i < index && i < n.Replies.Count; i++) y += ReplyHeight(n.Replies[i]);
            return y;
        }
        private Rect NodeRect(DialogueNode n) { return new Rect(n.X + graphPan.x, n.Y + graphPan.y, NodeW, NodeHeight(n)); }
        private Vector2 PortOf(DialogueNode n, int reply, bool fail)
        {
            Rect r = NodeRect(n);
            float textH = NodeTextHeight(n);
            float replyH = (reply >= 0 && reply < n.Replies.Count) ? ReplyHeight(n.Replies[reply]) : ReplyRow;
            return new Vector2(r.xMax + (fail ? 10f : 0f), r.y + NodeHead + NodeInfo + textH + ReplyOffset(n, reply) + replyH * 0.5f);
        }

        private static Rect DeleteRect(Rect node) { return new Rect(node.xMax - 20f, node.y + 1f, 18f, NodeHead - 2f); }
        private DialogueNode NodeAt(Vector2 p) { return graph.Nodes.LastOrDefault(n => NodeRect(n).Contains(p)); }

        private void DrawGraph(Rect area)
        {
            Event e = Event.current;
            if (e.type == EventType.Repaint) DrawRect(area, ThemeBg);
            Matrix4x4 plain = GUI.matrix;
            GUI.matrix = plain * Matrix4x4.Scale(new Vector3(graphZoom, graphZoom, 1f));
            GUI.BeginGroup(new Rect(area.x / graphZoom, area.y / graphZoom, area.width / graphZoom, area.height / graphZoom));
            Vector2 m = e.mousePosition;
            var view = new Rect(0, 0, area.width / graphZoom, area.height / graphZoom);
            bool inside = view.Contains(m);
            // Arrows first, so the boxes cover their ends.
            DrawRoutes();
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
            foreach (DialogueNode n in graph.Nodes) if (NodeRect(n).Overlaps(view)) DrawNodeBox(n);
            HandleGraphInput(e, m, inside);
            GUI.EndGroup();
            GUI.matrix = plain;
            GUI.BeginGroup(area);
            DrawRect(new Rect(0, 0, area.width, 28f), new Color(0.07f, 0.07f, 0.09f, 0.9f));
            DrawMoodLegend();
            if (graph.Nodes.Count == 0) GUI.Label(new Rect(20, 20, 400, 22), "Double-click to add a node.", miniStyle);
            const string hint = "Wheel zooms, right drag pans. Drag a title to move a node, its x or Delete removes it. Drag a reply up or down to reorder. Drag its dot to a node to link it, or to empty space for a new node. Double-click adds.";
            float hintHeight = miniWrap.CalcHeight(new GUIContent(hint), area.width - 16f);
            DrawRect(new Rect(0, area.height - hintHeight - 8f, area.width, hintHeight + 8f), new Color(0.07f, 0.07f, 0.09f, 0.9f));
            GUI.Label(new Rect(8, area.height - hintHeight - 4f, area.width - 16, hintHeight), hint, miniWrap);
            GUI.EndGroup();
        }

        private void DrawNodeBox(DialogueNode n)
        {
            Rect r = NodeRect(n);
            bool selected = n.Id == selNode;
            bool start = graph.Starts.Any(s => s.Node == n.Id);
            Color borderColor = ThemeEdge;
            if (selected) borderColor = ThemeAccent;
            else if (trappedNodeIds != null && trappedNodeIds.Contains(n.Id)) borderColor = new Color(0.95f, 0.55f, 0.2f);
            else if (unreachableNodeIds != null && unreachableNodeIds.Contains(n.Id)) borderColor = new Color(0.9f, 0.25f, 0.25f);
            if (Event.current.type == EventType.Repaint)
            {
                DrawRect(new Rect(r.x - 1, r.y - 1, r.width + 2, r.height + 2), borderColor);
                DrawRect(r, ThemePanel);
                DrawRect(new Rect(r.x, r.y, r.width, NodeHead), start ? new Color32(70, 92, 60, 255) : n.Code.Length > 0 ? new Color32(92, 74, 48, 255) : n.IsSilent ? new Color32(58, 70, 92, 255) : ThemeRaised);
            }
            float textH = NodeTextHeight(n);
            string titleShown = n.Title; if (titleShown.Length > 24) titleShown = titleShown.Substring(0, 24) + "...";
            GUI.Label(new Rect(r.x + 6, r.y + 2, r.width - 30, NodeHead - 2), new GUIContent((start ? "START  " : "") + titleShown, n.Title + (string.IsNullOrWhiteSpace(n.Comment) ? "" : "\n" + n.Comment)), boldStyle);
            if (Event.current.type == EventType.Repaint && NodeChangedSinceExport(n))
                DrawRect(new Rect(r.xMax - 28f, r.y + 4f, 8f, 8f), new Color(1f, 0.78f, 0.15f));
            GUI.Label(DeleteRect(r), Tip("x", "Delete node"), boldStyle);
            string info = NodeInfoText(n);
            GUI.Label(new Rect(r.x + 6, r.y + NodeHead + 2, r.width - 12, NodeInfo - 2), info, miniWrap);
            GUI.Label(new Rect(r.x + 6, r.y + NodeHead + NodeInfo + 2, r.width - 12, textH - 4), NodeWords(n), miniWrap);
            if (n.Replies.Count == 0) GUI.Label(new Rect(r.x + 6, r.y + NodeHead + textH, r.width - 12, ReplyRow), n.IsSilent ? "(goes on at once)" : "(no replies)", miniStyle);
            float replyY = NodeHead + textH;
            for (int i = 0; i < n.Replies.Count; i++)
            {
                DialogueReply rep = n.Replies[i];
                float rowH = ReplyHeight(rep);
                Rect row = new Rect(r.x, r.y + replyY, r.width, rowH);
                if (Event.current.type == EventType.Repaint && selected && i == selReply) DrawRect(row, ThemeHover);
                GUI.Label(new Rect(row.x + 6, row.y + 2, row.width - 20, row.height), ReplyLabel(rep), GraphReplyStyle(rep.Reaction));
                if (Event.current.type == EventType.Repaint)
                {
                    DrawRect(new Rect(row.xMax - 6, row.y + 6, 8, 8), ThemeAccent);
                    if (rep.Check != CheckKind.None) DrawRect(new Rect(row.xMax + 6, row.y + 6, 8, 8), new Color(0.85f, 0.3f, 0.25f));
                }
                replyY += rowH;
            }
        }

        private void HandleGraphInput(Event e, Vector2 m, bool inside)
        {
            if (e.type == EventType.ScrollWheel && inside) ZoomGraph(e, m);
            else if (e.type == EventType.MouseDown && inside)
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
                    float y = m.y - r.y - NodeHead - NodeInfo - NodeTextHeight(n);
                    if (y < 0 || n.Replies.Count == 0) selReply = -1;
                    else
                    {
                        float acc = 0f; int idx = n.Replies.Count - 1;
                        for (int i = 0; i < n.Replies.Count; i++) { if (y < acc + ReplyHeight(n.Replies[i])) { idx = i; break; } acc += ReplyHeight(n.Replies[i]); }
                        selReply = idx;
                    }
                    if (DeleteRect(r).Contains(m)) { DeleteNode(n.Id); e.Use(); return; }
                    if (m.y < r.y + NodeHead) dragNode = n.Id;
                    else if (selReply >= 0) dragReplyNode = n.Id;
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
                else if (dragReplyNode >= 0 && graph.Find(dragReplyNode) is DialogueNode o)
                {
                    float relY = m.y - NodeRect(o).y - NodeHead - NodeTextHeight(o);
                    int target = 0; float acc = 0f;
                    for (int i = 0; i < o.Replies.Count; i++) { if (relY < acc + ReplyHeight(o.Replies[i])) { target = i; break; } acc += ReplyHeight(o.Replies[i]); target = i + 1; }
                    target = Mathf.Clamp(target, 0, Math.Max(0, o.Replies.Count - 1));
                    MoveReplyTo(o, selReply, target);
                    e.Use();
                }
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
                dragNode = linkNode = dragReplyNode = -1;
            }
        }
    }
}
