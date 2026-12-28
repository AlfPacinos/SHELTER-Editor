using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The designer's right panel: dialogue settings, the selected node and the selected reply.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private Vector2 inspectorScroll;
        private static readonly string[] IqNames = { "Any Intelligence", "Normal (Intelligence 4+)", "Smart (Intelligence 7+)", "Dumb only (Intelligence 3 or less)" };
        private static readonly int[] IqValues = { 0, 4, 7, -3 };
        private static readonly string[] CheckNames = { "No roll", "Skill roll", "SPECIAL roll" };

        private string[] NodeChoices() { return new[] { "[End dialogue]", "[Go back]" }.Concat(graph.Nodes.Select(n => n.Title)).ToArray(); }
        private int NodeIndex(int id) { if (id == DialogueReply.GoBack) return 1; int i = graph.Nodes.FindIndex(n => n.Id == id); return i < 0 ? 0 : i + 2; }
        private int NodeIdAt(int choice) { return choice == 1 ? DialogueReply.GoBack : choice <= 0 || choice > graph.Nodes.Count + 1 ? -1 : graph.Nodes[choice - 2].Id; }

        private void DrawInspector()
        {
            if (Event.current.type == EventType.Layout) FollowNode();
            DrawStoryTabs();
            inspectorScroll = GUILayout.BeginScrollView(inspectorScroll, false, true, GUIStyle.none, theme.verticalScrollbar, panelStyle, GUILayout.ExpandHeight(true));
            DialogueNode node = graph.Find(selNode);
            if (storyTab == NpcTab) { DrawGraphHead(); DrawShop(); DrawDelivery(); DrawFollowerSettings(); }
            else if (storyTab == GameTab) { DrawInGame(); DrawExportSettings(); }
            else if (storyTab == TalkTab) DrawGraphSettings();
            else if (node == null) Mini("Click a box to see what is in it. Double click an empty place for a new one.");
            else DrawNodeEditor(node);
            GUILayout.EndScrollView();
        }

        private void DrawGraphSettings()
        {
            string name = TextField("Script name (8 letters)", graph.ScriptName);
            if (name != graph.ScriptName) { graph.ScriptName = name.Trim().ToUpperInvariant(); graphDirty = true; }
            string npc = TextField("NPC name", graph.NpcName);
            if (npc != graph.NpcName) { graph.NpcName = npc; graphDirty = true; }
            if (!graph.IsFromGame) GUILayout.Label("Line it floats when it will not talk");
            string refuse = graph.IsFromGame ? graph.RefuseText : TextBox("refuse", graph.RefuseText, 36f);
            if (refuse != graph.RefuseText) { graph.RefuseText = refuse; graphDirty = true; }
            if (graph.IsFromGame) DrawGameNotes(); else DrawStarts();
            DrawQuietSettings();
        }

        private void DrawStarts()
        {
            if (!Section("dlg.starts", "When the NPC talks")) return;
            Mini("The first rule whose conditions all pass picks the opening node. With no rule passing, the NPC floats the line above.");
            for (int i = 0; i < graph.Starts.Count; i++)
            {
                DialogueStart s = graph.Starts[i];
                GUILayout.BeginVertical(boxStyle);
                GUILayout.BeginHorizontal();
                GUILayout.Label("Rule " + (i + 1) + ": open at", GUILayout.Width(121));
                string[] titles = graph.Nodes.Select(n => n.Title).ToArray();
                int pick = Mathf.Max(0, graph.Nodes.FindIndex(n => n.Id == s.Node));
                if (titles.Length > 0) PickRow("start" + i, titles[pick], 160); else GUILayout.Label("(none)", miniStyle);
                if (GUILayout.Button(Tip("x"), GUILayout.Width(24))) { graph.Starts.RemoveAt(i); graphDirty = true; GUILayout.EndHorizontal(); GUILayout.EndVertical(); GUIUtility.ExitGUI(); break; }
                GUILayout.EndHorizontal();
                pick = PickList("start" + i, pick, titles);
                if (pick < graph.Nodes.Count && graph.Nodes[pick].Id != s.Node) { s.Node = graph.Nodes[pick].Id; graphDirty = true; }
                DrawConditions(s.Conditions, "start" + i);
                GUILayout.EndVertical();
            }
            if (graph.Nodes.Count > 0 && GUILayout.Button(Tip("Add start rule"))) { graph.Starts.Add(new DialogueStart { Node = graph.Nodes[0].Id }); graphDirty = true; }
        }

        private void FindCompiler()
        {
            pickerExt = ".EXE";
            StartPicker(PickerMode.OpenFile, "Find sfall's script compiler (sslc.exe)", DefaultMapDir(), "", p => { compilerPath = p; PlayerPrefs.SetString(PrefCompiler, p); });
        }

        private void DrawExportSettings()
        {
            if (!Section("dlg.export", "Export")) return;
            compilerPath = TextField("sslc.exe", compilerPath);
            if (GUILayout.Button(Tip("Find sslc.exe..."))) FindCompiler();
            Mini("Export writes the script source (.ssl) to <game>\\scripts_src and the text (.MSG) to the game's dialog folder. With sslc set, it also compiles data\\scripts\\<name>.int, which a new dialogue needs.");
            FindGraphIssues();
            GUILayout.Space(6);
            Bold(graphIssues.Count == 0 ? "No problems found." : graphIssues.Count + " problem(s):");
            foreach (string issue in graphIssues.Take(30)) Mini("- " + issue);
            foreach (string warning in graphWarnings.Take(12)) Mini("Warning: " + warning);
            if (graphWarnings.Count > 12) Mini("And " + (graphWarnings.Count - 12) + " more warnings.");
        }

        private void DrawNodeEditor(DialogueNode n)
        {
            if (Section("dlg.node", "Node")) {
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(Tip("Delete node"))) { DeleteNode(n.Id); GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            string title = TextField("Title", n.Title);
            if (title != n.Title) { n.Title = title; graphDirty = true; }
            string comment = TextField("Note (not exported)", n.Comment);
            if (comment != n.Comment) { n.Comment = comment; graphDirty = true; }
            if (sim == null && GUILayout.Button(Tip("Test from here"))) { TestFrom(n); GUIUtility.ExitGUI(); }
            if (n.Code.Length > 0) { DrawWholeNode(n); return; }
            GUILayout.Label("NPC says");
            string text = TextBox("npc", n.NpcText, 54f);
            if (text != n.NpcText) { n.NpcText = text; graphDirty = true; }
            Mini("{player} becomes the player's name." + (n.NpcText.Contains("{message_str(") ? " In { } the script works out which line it says; the graph shows the first one it can take, with ~." : ""));
            DrawLines(n);
            bool isStart = graph.IsFromGame || graph.Starts.Any(s => s.Node == n.Id);
            if (!isStart && GUILayout.Button(Tip("Open the dialogue here (add start rule)"))) { graph.Starts.Add(new DialogueStart { Node = n.Id }); graphDirty = true; }
            }
            if (n.Code.Length > 0) return;
            GUILayout.Space(4);
            if (Section("dlg.nodeenter", "When the NPC says it")) {
            DrawActions(n.OnEnter, "enter" + n.Id);
            }

            GUILayout.Space(8);
            if (Section("dlg.nodereplies", "Player replies")) {
            for (int i = 0; i < n.Replies.Count; i++) DrawReplyRow(n, i);
            GUILayout.BeginHorizontal();
            if (n.Replies.Count < 19 && GUILayout.Button(Tip("Add reply"))) { n.Replies.Add(new DialogueReply { Text = "..." }); selReply = n.Replies.Count - 1; graphDirty = true; GUIUtility.ExitGUI(); }
            if (n.Replies.Count < 19 && GUILayout.Button(Tip("Add go back reply"))) { n.Replies.Add(new DialogueReply { Text = "Let me ask something else.", Target = DialogueReply.GoBack }); selReply = n.Replies.Count - 1; graphDirty = true; GUIUtility.ExitGUI(); }
            if (n.Replies.Count > 1 && GUILayout.Button(Tip("Sort replies"))) { n.Replies = n.Replies.OrderBy(r => r.MinIq).ToList(); selReply = -1; graphDirty = true; GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            if (selReply >= 0 && selReply < n.Replies.Count) DrawReplyEditor(n, n.Replies[selReply]);
            DrawNodeMore(n);
            }
            DrawNodeQuest(n);
        }

        private void DrawReplyEditor(DialogueNode n, DialogueReply r)
        {
            GUILayout.Space(6);
            GUILayout.BeginVertical(boxStyle);
            if (Section("dlg.reply", "Reply " + (selReply + 1))) {
            string text = TextBox("reply", r.Text, 36f);
            if (text != r.Text) { r.Text = text; graphDirty = true; }
            DrawWordings(r);
            DrawIqPicker(r);
            DrawMoodPicker(r);
            DrawStopsTalk(r);
            GUILayout.Label("Goes to");
            int target = Pick("target", NodeIndex(r.Target), NodeChoices(), 0);
            if (NodeIdAt(target) != r.Target) { r.Target = NodeIdAt(target); graphDirty = true; }

            }
            GUILayout.Space(4);
            if (Section("dlg.replyshown", "Shown only when")) {
            DrawConditions(r.Conditions, "reply");
            }
            if (Section("dlg.replywhen", "When chosen")) {
            DrawActions(r.Actions, "replyact");
            }
            if (Section("dlg.replyroll", "Roll")) {
            int check = Pick("check", (int)r.Check, CheckNames, 0);
            if (check != (int)r.Check) { r.Check = (CheckKind)check; graphDirty = true; }
            if (r.Check != CheckKind.None)
            {
                string[] what = r.Check == CheckKind.SkillRoll ? GameNames.Skills : GameNames.Special;
                int which = Pick("checkref", Mathf.Clamp(r.CheckRef, 0, what.Length - 1), what, 0);
                if (which != r.CheckRef) { r.CheckRef = which; graphDirty = true; }
                int mod = IntField("Modifier", r.CheckMod);
                if (mod != r.CheckMod) { r.CheckMod = mod; graphDirty = true; }
                GUILayout.Label("If the roll fails, go to");
                int fail = Pick("fail", NodeIndex(r.FailTarget), NodeChoices(), 0);
                if (NodeIdAt(fail) != r.FailTarget) { r.FailTarget = NodeIdAt(fail); graphDirty = true; }
            }
            }
            GUILayout.EndVertical();
        }
    }
}
