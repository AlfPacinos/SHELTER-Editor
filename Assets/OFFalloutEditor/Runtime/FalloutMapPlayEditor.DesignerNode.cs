using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The parts of a node beyond its line and replies: other lines, rules that go on at once, and what happens after the line.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool showNodeMore;

        /// <summary>Other things the NPC may say in this node.</summary>
        private void DrawLines(DialogueNode n)
        {
            if (n.Lines.Count > 0) GUILayout.Label(n.AnyLine ? "One of these lines, by chance:" : "The first of these whose conditions pass is said. If none passes, the line above.", miniWrap);
            for (int i = 0; i < n.Lines.Count; i++)
            {
                DialogueLine l = n.Lines[i];
                GUILayout.BeginVertical(boxStyle);
                GUILayout.BeginHorizontal();
                GUILayout.Label("Line " + (i + 1));
                if (GUILayout.Button(Tip("x", "Delete line"), GUILayout.Width(24))) { n.Lines.RemoveAt(i); if (n.Lines.Count == 0) n.AnyLine = false; graphDirty = true; GUIUtility.ExitGUI(); }
                GUILayout.EndHorizontal();
                string text = TextBox("line" + i, l.Text, 36f);
                if (text != l.Text) { l.Text = text; graphDirty = true; }
                if (!n.AnyLine) DrawConditions(l.Conditions, "line" + i);
                GUILayout.EndVertical();
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Add another line"))) { n.Lines.Add(new DialogueLine { Text = "..." }); graphDirty = true; GUIUtility.ExitGUI(); }
            if (n.Lines.Count > 1)
            {
                bool any = GUILayout.Toggle(n.AnyLine, Tip(" Pick one by chance", "Any line"));
                if (any != n.AnyLine) { n.AnyLine = any; graphDirty = true; GUIUtility.ExitGUI(); }
            }
            GUILayout.EndHorizontal();
        }

        /// <summary>Rules checked before the NPC speaks.</summary>
        private void DrawNodeRoutes(DialogueNode n)
        {
            GUILayout.Space(8);
            Bold("Go on to another node at once");
            Mini("Checked before the NPC speaks. The first rule that passes takes the talk to its node, and this one says nothing.");
            for (int i = 0; i < n.Routes.Count; i++)
            {
                DialogueStart s = n.Routes[i];
                GUILayout.BeginVertical(boxStyle);
                GUILayout.BeginHorizontal();
                GUILayout.Label("Go to", GUILayout.Width(50));
                string[] titles = new[] { "[End dialogue]" }.Concat(graph.Nodes.Select(o => o.Title)).ToArray();
                int now = graph.Nodes.FindIndex(o => o.Id == s.Node) + 1;
                PickRow("route" + i, titles[now], 0);
                if (GUILayout.Button(Tip("x", "Delete rule"), GUILayout.Width(24))) { n.Routes.RemoveAt(i); graphDirty = true; GUIUtility.ExitGUI(); }
                GUILayout.EndHorizontal();
                int pick = PickList("route" + i, now, titles);
                if (pick != now) { s.Node = pick == 0 ? -1 : graph.Nodes[pick - 1].Id; graphDirty = true; }
                DrawConditions(s.Conditions, "route" + i);
                GUILayout.EndVertical();
            }
            DialogueNode other = graph.Nodes.FirstOrDefault(o => o != n);
            if (other != null && GUILayout.Button(Tip("Add rule"))) { n.Routes.Add(new DialogueStart { Node = other.Id }); graphDirty = true; GUIUtility.ExitGUI(); }
        }

        private void DrawNodeMore(DialogueNode n)
        {
            GUILayout.Space(8);
            bool used = n.Routes.Count > 0 || n.Later.Count > 0;
            showNodeMore = GUILayout.Toggle(showNodeMore, Tip(" More: rules that go on at once" + (used ? " (used here)" : ""), "More node"));
            if (!showNodeMore && !used) return;
            DrawNodeRoutes(n);
            GUILayout.Space(8);
            Bold("After the line and replies are chosen");
            Mini("Like \"When the NPC says it\", but the conditions of the line and the replies still see the old values.");
            DrawActions(n.Later, "later" + n.Id);
        }

        /// <summary>A node the game keeps to itself: only the words can be changed.</summary>
        private void DrawWholeNode(DialogueNode n)
        {
            Mini("This node does something the designer has no words for, so it is kept as the game has it. You can change what is said. A line that the script puts together is shown but cannot be changed here.");
            GUILayout.Label("NPC says");
            n.NpcText = WholeText("npc", n.NpcText, n.Msg);
            for (int i = 0; i < n.Lines.Count; i++) n.Lines[i].Text = WholeText("line" + i, n.Lines[i].Text, n.Lines[i].Msg);
            GUILayout.Space(8);
            Bold("Player replies");
            for (int i = 0; i < n.Replies.Count; i++)
            {
                DialogueReply r = n.Replies[i];
                r.Text = WholeText("reply" + i, r.Text, r.Msg);
                DialogueNode to = graph.Find(r.Target);
                Mini((i + 1) + ". goes to " + (to != null ? to.Title : "the end, or somewhere the script works out") + ".");
            }
            GUILayout.Space(8);
            Bold("The script of this node");
            GUILayout.Label(n.Code, miniWrap);
        }

        private string WholeText(string key, string text, int number)
        {
            if (number <= 0) { GUILayout.Label(text.Length > 0 ? DialogueTexts.Shown(text, graph) : "(put together by the script)", miniWrap); return text; }
            string typed = TextBox(key, text, 36f);
            if (typed != text) graphDirty = true;
            return typed;
        }

        /// <summary>The Intelligence a reply needs. Scripts of the game also use values the list does not name.</summary>
        private void DrawIqPicker(DialogueReply r)
        {
            if (r.IqScript.Length > 0)
            {
                GUILayout.Label("Needs this Intelligence (worked out in script; empty it to pick a number)", miniWrap);
                Words("iqscript", ref r.IqScript);
                return;
            }
            List<int> values = IqValues.ToList();
            List<string> names = IqNames.ToList();
            if (!values.Contains(r.MinIq)) { values.Add(r.MinIq); names.Add(r.MinIq < 0 ? "Only Intelligence " + -r.MinIq + " or less" : "Intelligence " + r.MinIq + "+"); }
            int at = values.IndexOf(r.MinIq), iq = Pick("iq", at, names.ToArray(), 0);
            if (iq != at) { r.MinIq = values[iq]; graphDirty = true; }
        }

        /// <summary>A test written in script, for what the other kinds of condition cannot ask.</summary>
        private void DrawScriptCondition(DialogueCondition c, string key)
        {
            string text = TextBox(key, c.Text, 36f);
            if (text != c.Text) { c.Text = text; graphDirty = true; }
            string wrong = DialogueScript.TestProblem(c.Text);
            if (wrong != null) GUILayout.Label("Cannot run: " + wrong + ".", Mood(new GUIStyle(miniWrap), Reaction.Bad));
        }

        /// <summary>Answers to the script conditions that matter where the test is now.</summary>
        private void DrawSimTests()
        {
            IEnumerable<List<DialogueCondition>> lists = sim.Current != null ? sim.Current.Replies.Select(r => r.Conditions).Concat(sim.Current.Lines.Select(l => l.Conditions)) : graph.Starts.Select(s => s.Conditions);
            if (sim.Current != null) foreach (DialogueNode next in sim.Current.Replies.Select(r => graph.Find(r.Target)).Where(o => o != null)) lists = lists.Concat(next.Routes.Select(s => s.Conditions)).Concat(next.Lines.Select(l => l.Conditions));
            IEnumerable<string> values = sim.Current == null ? new string[0] : sim.Current.AllActions().Where(a => a.Kind == ActionKind.SetVariable && a.Script.Length > 0).Select(a => a.Script);
            List<string> tests = lists.SelectMany(l => l).Where(c => c.Kind == CondKind.Script).Select(c => c.Text).Concat(values).Distinct().Take(12).ToList();
            if (tests.Count == 0) return;
            GUILayout.Space(8);
            Bold("Script conditions");
            Mini("The test cannot run script. Tick the ones that should be true.");
            foreach (string t in tests)
            {
                bool was = sim.Player.Tests.Contains(t), on = GUILayout.Toggle(was, Tip(" " + t, "Script test"));
                if (on == was) continue;
                foreach (HashSet<string> set in new[] { sim.Player.Tests, testCharacter.Tests }) if (on) set.Add(t); else set.Remove(t);
            }
        }
    }
}
