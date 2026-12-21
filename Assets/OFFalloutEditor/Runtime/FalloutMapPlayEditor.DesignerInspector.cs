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

        private string[] NodeChoices() { return new[] { "[End dialogue]" }.Concat(graph.Nodes.Select(n => n.Title)).ToArray(); }
        private int NodeIndex(int id) { int i = graph.Nodes.FindIndex(n => n.Id == id); return i < 0 ? 0 : i + 1; }
        private int NodeIdAt(int choice) { return choice <= 0 || choice > graph.Nodes.Count ? -1 : graph.Nodes[choice - 1].Id; }

        private void DrawInspector()
        {
            inspectorScroll = GUILayout.BeginScrollView(inspectorScroll, false, true, GUIStyle.none, theme.verticalScrollbar, panelStyle, GUILayout.ExpandHeight(true));
            DialogueNode node = graph.Find(selNode);
            if (node == null) DrawGraphSettings();
            else DrawNodeEditor(node);
            GUILayout.EndScrollView();
        }

        private void DrawGraphSettings()
        {
            Bold("Dialogue");
            Mini("Click a node in the graph to edit it.");
            string name = TextField("Script name (8 letters)", graph.ScriptName);
            if (name != graph.ScriptName) { graph.ScriptName = name.ToUpperInvariant(); graphDirty = true; }
            string npc = TextField("NPC name", graph.NpcName);
            if (npc != graph.NpcName) { graph.NpcName = npc; graphDirty = true; }
            int line = IntField("scripts.lst line", graph.ScriptIndex);
            if (line != graph.ScriptIndex) { graph.ScriptIndex = line; graphDirty = true; }
            string[] scripts = protos != null ? protos.ScriptNames : new string[0];
            Mini(graph.ScriptIndex >= 0 && graph.ScriptIndex < scripts.Length ? "Line " + graph.ScriptIndex + " is " + scripts[graph.ScriptIndex] + "." : "Pick the scripts.lst line of this NPC's script; the game finds the text by it.");
            int found = Array.FindIndex(scripts, s => s != null && s.StartsWith(graph.ScriptName, System.StringComparison.OrdinalIgnoreCase));
            if (found >= 0 && found != graph.ScriptIndex && GUILayout.Button(Tip("Use line " + found + " (" + scripts[found] + ")", "Use line"))) { graph.ScriptIndex = found; graphDirty = true; }
            GUILayout.Label("Line it floats when it will not talk");
            string refuse = GUILayout.TextArea(graph.RefuseText ?? "", GUILayout.MinHeight(36));
            if (refuse != graph.RefuseText) { graph.RefuseText = refuse; graphDirty = true; }

            GUILayout.Space(8);
            Bold("When the NPC talks");
            Mini("The first rule whose conditions all pass picks the opening node. With no rule passing, the NPC floats the line above.");
            for (int i = 0; i < graph.Starts.Count; i++)
            {
                DialogueStart s = graph.Starts[i];
                GUILayout.BeginVertical(boxStyle);
                GUILayout.BeginHorizontal();
                GUILayout.Label("Rule " + (i + 1) + ": open at", GUILayout.Width(110));
                int pick = Pick("start" + i, NodeIndex(s.Node) - 1, graph.Nodes.Select(n => n.Title).ToArray(), 160);
                if (pick >= 0 && pick < graph.Nodes.Count && graph.Nodes[pick].Id != s.Node) { s.Node = graph.Nodes[pick].Id; graphDirty = true; }
                if (GUILayout.Button(Tip("x"), GUILayout.Width(24))) { graph.Starts.RemoveAt(i); graphDirty = true; GUILayout.EndHorizontal(); GUILayout.EndVertical(); GUIUtility.ExitGUI(); break; }
                GUILayout.EndHorizontal();
                DrawConditions(s.Conditions, "start" + i);
                GUILayout.EndVertical();
            }
            if (graph.Nodes.Count > 0 && GUILayout.Button(Tip("Add start rule"))) { graph.Starts.Add(new DialogueStart { Node = graph.Nodes[0].Id }); graphDirty = true; }

            GUILayout.Space(8);
            Bold("Export");
            compilerPath = TextField("sslc.exe (optional)", compilerPath);
            if (GUILayout.Button(Tip("Find sslc.exe...")))
            {
                pickerExt = ".EXE";
                StartPicker(PickerMode.OpenFile, "Find sfall's script compiler (sslc.exe)", DefaultMapDir(), "", p => { compilerPath = p; PlayerPrefs.SetString(PrefCompiler, p); });
            }
            Mini("Export writes the script source (.ssl) to <game>\\scripts_src and the text (.MSG) to the game's dialog folder. With sslc set, it also compiles data\\scripts\\<name>.int.");
            List<string> issues = graph.Validate();
            GUILayout.Space(6);
            Bold(issues.Count == 0 ? "No problems found." : issues.Count + " problem(s):");
            foreach (string issue in issues) Mini("- " + issue);
            foreach (string warning in graph.Warnings()) Mini("Warning: " + warning);
        }

        private void DrawNodeEditor(DialogueNode n)
        {
            Bold("Node");
            string title = TextField("Title", n.Title);
            if (title != n.Title) { n.Title = title; graphDirty = true; }
            GUILayout.Label("NPC says");
            string text = GUILayout.TextArea(n.NpcText ?? "", GUILayout.MinHeight(54));
            if (text != n.NpcText) { n.NpcText = text; graphDirty = true; }
            bool isStart = graph.Starts.Any(s => s.Node == n.Id);
            if (!isStart && GUILayout.Button(Tip("Open the dialogue here (add start rule)"))) { graph.Starts.Add(new DialogueStart { Node = n.Id }); graphDirty = true; }
            GUILayout.Space(4);
            Bold("When the NPC says it");
            DrawActions(n.OnEnter, "enter" + n.Id);

            GUILayout.Space(8);
            Bold("Player replies");
            for (int i = 0; i < n.Replies.Count; i++)
            {
                DialogueReply r = n.Replies[i];
                bool on = i == selReply;
                if (GUILayout.Button((i + 1) + ". " + (string.IsNullOrEmpty(r.Text) ? "(empty)" : r.Text), on ? accentStyleButton : GUI.skin.button)) { selReply = on ? -1 : i; GUIUtility.ExitGUI(); }
            }
            if (n.Replies.Count < 19 && GUILayout.Button(Tip("Add reply"))) { n.Replies.Add(new DialogueReply { Text = "..." }); selReply = n.Replies.Count - 1; graphDirty = true; GUIUtility.ExitGUI(); }
            if (selReply >= 0 && selReply < n.Replies.Count) DrawReplyEditor(n, n.Replies[selReply]);
        }

        private void DrawReplyEditor(DialogueNode n, DialogueReply r)
        {
            GUILayout.Space(6);
            GUILayout.BeginVertical(boxStyle);
            Bold("Reply " + (selReply + 1));
            string text = GUILayout.TextArea(r.Text ?? "", GUILayout.MinHeight(36));
            if (text != r.Text) { r.Text = text; graphDirty = true; }
            int iq = Pick("iq", System.Array.IndexOf(IqValues, r.MinIq) < 0 ? 1 : System.Array.IndexOf(IqValues, r.MinIq), IqNames, 0);
            if (IqValues[iq] != r.MinIq) { r.MinIq = IqValues[iq]; graphDirty = true; }
            int reaction = Pick("reaction", (int)r.Reaction, new[] { "Good reaction", "Neutral reaction", "Bad reaction" }, 0);
            if (reaction != (int)r.Reaction) { r.Reaction = (Reaction)reaction; graphDirty = true; }
            GUILayout.Label("Goes to");
            int target = Pick("target", NodeIndex(r.Target), NodeChoices(), 0);
            if (NodeIdAt(target) != r.Target) { r.Target = NodeIdAt(target); graphDirty = true; }

            GUILayout.Space(4);
            Bold("Shown only when");
            DrawConditions(r.Conditions, "reply");
            Bold("When chosen");
            DrawActions(r.Actions, "replyact");
            Bold("Roll");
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
            GUILayout.BeginHorizontal();
            int i = selReply;
            if (GUILayout.Button(Tip("Up")) && i > 0) { n.Replies.RemoveAt(i); n.Replies.Insert(i - 1, r); selReply--; graphDirty = true; GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Down")) && i < n.Replies.Count - 1) { n.Replies.RemoveAt(i); n.Replies.Insert(i + 1, r); selReply++; graphDirty = true; GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Delete reply"))) { n.Replies.RemoveAt(i); selReply = -1; graphDirty = true; GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }
    }
}
