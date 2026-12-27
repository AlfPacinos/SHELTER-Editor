using System;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Changing the dialogue graph: undo and redo, deleting boxes and replies, and moving replies up and down.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private readonly SnapshotUndo<string> graphUndo = new SnapshotUndo<string>(s => s);
        private DialogueGraph graphUndoFor;
        private string graphUndoState;
        private float graphUndoNext;
        private int dragReplyNode = -1;

        /// <summary>Delete removes the marked reply or box; Ctrl+Z and Ctrl+Y undo and redo. Not while a text field has focus.</summary>
        private void HandleDesignerKeys()
        {
            Event k = Event.current;
            if (k.type != EventType.KeyDown || GUIUtility.keyboardControl != 0) return;
            if (k.keyCode == KeyCode.Delete) { DeleteSelection(); k.Use(); }
            else if ((k.control || k.command) && k.keyCode == KeyCode.Z) { UndoGraph(k.shift); k.Use(); }
            else if ((k.control || k.command) && k.keyCode == KeyCode.Y) { UndoGraph(true); k.Use(); }
            else if ((k.control || k.command) && k.keyCode == KeyCode.S && !k.shift) { SaveGraph(graphPath); k.Use(); }
            else if ((k.control || k.command) && k.shift && k.keyCode == KeyCode.S) { SaveGraph(null); k.Use(); }
            else if ((k.control || k.command) && k.keyCode == KeyCode.D) { DuplicateGraph(); k.Use(); }
        }

        private void DrawGraphUndoButtons()
        {
            GUI.enabled = graphUndo.CanUndo;
            if (GUILayout.Button(Tip("Undo", "Undo dialogue"))) UndoGraph(false);
            GUI.enabled = graphUndo.CanRedo;
            if (GUILayout.Button(Tip("Redo", "Redo dialogue"))) UndoGraph(true);
            GUI.enabled = true;
        }

        /// <summary>A free name for the copy: eight letters at most, and never the name of the original.</summary>
        internal static string CopyName(string name)
        {
            string stem = (name ?? "").Trim();
            string copy = stem.Substring(0, Math.Min(7, stem.Length)) + "2";
            return string.Equals(copy, stem, StringComparison.OrdinalIgnoreCase) ? copy.Substring(0, copy.Length - 1) + "3" : copy;
        }

        private void DuplicateGraph()
        {
            if (graph == null) return;
            if (graph.IsFromGame) { ShowMessage("Duplicate", "A dialogue of the game belongs to its script, so it cannot be copied under another name."); return; }
            ConfirmLose(graphDirty, "dialogue has", DuplicateNow);
        }

        private void DuplicateNow()
        {
            try
            {
                DialogueGraph copy = DialogueGraph.FromJson(graph.ToJson());
                copy.ScriptName = CopyName(graph.ScriptName);
                copy.ScriptIndex = -1;
                graph = copy;
                graphPath = "";
                graphDirty = true;
                selNode = selReply = -1;
                sim = null;
                statusMessage = "Duplicated dialogue";
            }
            catch (Exception ex) { ShowMessage("Could not duplicate", ex.Message); }
        }

        private void DeleteSelection()
        {
            DialogueNode n = graph.Find(selNode);
            if (n == null) return;
            if (selReply >= 0 && selReply < n.Replies.Count) { n.Replies.RemoveAt(selReply); selReply = -1; graphDirty = true; }
            else DeleteNode(n.Id);
        }

        private void DeleteNode(int id)
        {
            graph.RemoveNode(id);
            selNode = selReply = dragNode = linkNode = dragReplyNode = -1;
            graphDirty = true;
        }

        private void MoveReplyTo(DialogueNode n, int from, int to)
        {
            int now = DialogueGraph.MoveReply(n, from, to);
            if (now != from) graphDirty = true;
            selReply = now;
        }

        /// <summary>When the graph differs from the last step, that step goes on the undo list. A drag or typed text is one step.</summary>
        private void TrackGraphChanges(bool force)
        {
            if (graphUndoFor != graph)
            { graphUndo.Clear(); graphUndoFor = graph; graphUndoState = JsonUtility.ToJson(graph); graphExportBaseline = null; return; }
            if (!force)
            {
                if (Event.current.type != EventType.Repaint || dragNode >= 0 || dragReplyNode >= 0 || linkNode >= 0 || GUIUtility.keyboardControl != 0 || Time.realtimeSinceStartup < graphUndoNext) return;
                graphUndoNext = Time.realtimeSinceStartup + 0.2f;
            }
            string now = JsonUtility.ToJson(graph);
            if (now == graphUndoState) return;
            graphUndo.Push(graphUndoState);
            graphUndoState = now;
        }

        private void UndoGraph(bool redo)
        {
            TrackGraphChanges(true);
            string back = redo ? graphUndo.Redo(graphUndoState) : graphUndo.Undo(graphUndoState);
            if (back == null) return;
            int line = graph.ScriptIndex;
            graph = graphUndoFor = DialogueGraph.FromJson(back);
            // A line in the game's script list is written: undo in the dialogue does not take it away.
            if (DialogueSetup.IsLineOf(ScriptLines(), line, graph.ScriptName)) graph.ScriptIndex = line;
            graphUndoState = JsonUtility.ToJson(graph);
            graphDirty = true;
            DialogueNode n = graph.Find(selNode);
            if (n == null) selNode = -1;
            if (n == null || selReply >= n.Replies.Count) selReply = -1;
            GUIUtility.keyboardControl = 0;
            if (sim != null) RestartSim();
        }

        /// <summary>One line of the reply list: its text, and buttons to move or delete it.</summary>
        private void DrawReplyRow(DialogueNode n, int i)
        {
            DialogueReply r = n.Replies[i];
            bool on = i == selReply;
            GUILayout.BeginHorizontal();
            var left = new GUIStyle(on ? accentStyleButton : GUI.skin.button) { alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip, wordWrap = false };
            if (!on) Mood(left, r.Reaction);
            string text = (i + 1) + ". " + (string.IsNullOrEmpty(r.Text) ? "(empty)" : r.Text.Replace('\n', ' '));
            if (GUILayout.Button(Tip(text, "Reply row"), left, GUILayout.MinWidth(60f), GUILayout.ExpandWidth(true))) { selReply = on ? -1 : i; GUIUtility.ExitGUI(); }
            MoodBar(r.Reaction, false);
            GUI.enabled = i > 0;
            if (GUILayout.Button(Tip("Up", "Reply up"), GUILayout.Width(36f))) { MoveReplyTo(n, i, i - 1); GUIUtility.ExitGUI(); }
            GUI.enabled = i < n.Replies.Count - 1;
            if (GUILayout.Button(Tip("Down", "Reply down"), GUILayout.Width(54f))) { MoveReplyTo(n, i, i + 1); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            if (GUILayout.Button(Tip("x", "Delete reply"), GUILayout.Width(24f))) { n.Replies.RemoveAt(i); selReply = -1; graphDirty = true; GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
        }

        /// <summary>A tick box for a reply after which the NPC never talks to the player again, with the line it floats.</summary>
        private void DrawStopsTalk(DialogueReply r)
        {
            bool was = DialogueGraph.StopsTalk(r);
            bool on = GUILayout.Toggle(was, Tip(" The NPC never talks to the player again", "Never again"));
            if (on != was) { DialogueGraph.SetStopsTalk(r, on); graphDirty = true; GUIUtility.ExitGUI(); }
            if (!on) return;
            GUILayout.Label("Line it floats then, and on every new try");
            string line = TextBox("replyquiet", graph.QuietText, 36f);
            if (line != graph.QuietText) { graph.QuietText = line; graphDirty = true; }
            Mini("All replies like this share the line." + (r.Target != -1 || r.Check != CheckKind.None ? " This dialogue goes on first: to end it at once, set Goes to to [End dialogue], with no roll." : ""));
        }

        /// <summary>The box for the script lines of "Run script", with what is wrong in them.</summary>
        private void DrawScriptResult(DialogueAction a)
        {
            string code = TextBox("script", a.Text, 72f);
            if (code != a.Text) { a.Text = code; graphDirty = true; }
            if (GUILayout.Button(Tip("Load from file...", "Script from file")))
            {
                pickerExt = ".SSL";
                StartPicker(PickerMode.OpenFile, "Load script lines (.ssl)", DesignerDir(), "", p => { a.Text = DialogueScript.Tidy(System.IO.File.ReadAllText(p, System.Text.Encoding.GetEncoding(28591))); graphDirty = true; });
            }
            string wrong = DialogueScript.Problem(a.Text);
            if (wrong != null) GUILayout.Label("Cannot run: " + wrong + ".", Mood(new GUIStyle(miniWrap), Reaction.Bad));
            Mini("Fallout script (SSL), only the lines to run. self_obj is the NPC, dude_obj the player. Use built-in commands and numbers: names from header files do not work here.");
        }

        /// <summary>When the NPC stops talking to the player for good, and what it floats then.</summary>
        private void DrawQuietSettings()
        {
            if (!Section("dlg.quiet", "When the NPC stops talking for good")) return;
            bool hit = GUILayout.Toggle(graph.QuietWhenAttacked, Tip(" The player attacks them", "Quiet attacked"));
            if (hit != graph.QuietWhenAttacked) { graph.QuietWhenAttacked = hit; graphDirty = true; }
            bool rob = GUILayout.Toggle(graph.QuietWhenRobbed, Tip(" The player is caught stealing from them", "Quiet robbed"));
            if (rob != graph.QuietWhenRobbed) { graph.QuietWhenRobbed = rob; graphDirty = true; }
            Mini("Or when all of these pass (checked when the player tries to talk):");
            DrawConditions(graph.QuietConditions, "quiet");
            Mini("Or from a reply or a node: add the result \"Stop talking for good\".");
            GUILayout.Label("Line it floats then, and on every new try");
            string line = TextBox("quiet", graph.QuietText, 36f);
            if (line != graph.QuietText) { graph.QuietText = line; graphDirty = true; }
            if (graph.UsesQuiet) Mini("The script remembers it in local variable " + graph.QuietVar + ".");
        }

        private void DrawGraphHead()
        {
            if (!Section("dlg.head", "Talking head")) return;
            if (graph.IsFromGame && !graph.HeadIsSet) { Mini("The script picks the head itself while the game runs. It stays that way."); return; }
            if (graph.IsFromGame && !graph.BackgroundIsSet) Mini("The script picks the background itself: only the head can be set here.");
            int head = graph.Head, back = graph.Background;
            bool setBack = !graph.IsFromGame || graph.BackgroundIsSet;
            if (!DrawHeadPicker("graph", ref head, ref back, setBack)) return;
            if (setBack && head >= 0 && heads.Background(back) == null) back = DefaultBackground();
            graph.Head = head;
            graph.Background = back;
            graphDirty = true;
        }

        /// <summary>Test buttons for what happens outside the talk.</summary>
        private void DrawSimOutside()
        {
            GUILayout.BeginHorizontal();
            if (graph.QuietWhenAttacked && GUILayout.Button(Tip("Attack the NPC"))) sim.Outside(true);
            if (graph.QuietWhenRobbed && GUILayout.Button(Tip("Get caught stealing"))) sim.Outside(false);
            if (sim.Ended && GUILayout.Button(Tip("Talk again"))) { sim.Start(); ShowSimNode(); }
            GUILayout.EndHorizontal();
        }
    }
}
