using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The Test / Simulate panel: a test character to set up, and the dialogue played as in the game.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private DialogueSim sim;
        private TestCharacter testCharacter = new TestCharacter();
        private bool showTestCharacter = true;
        private bool showHiddenReplies = true;
        private Vector2 simScroll;
        private static readonly string[] RollNames = { "Roll dice", "Rolls always pass", "Rolls always fail" };

        private void ToggleSim()
        {
            if (sim != null) { sim = null; return; }
            RestartSim();
        }

        private void RestartSim()
        {
            sim = new DialogueSim(graph, testCharacter.Clone()) { Names = gameNames, Protos = protos, Quests = questBook, Rolls = sim?.Rolls ?? RollMode.Roll };
            sim.Start();
            selNode = sim.Current != null ? sim.Current.Id : -1;
            selReply = -1;
        }

        private void DrawSimPanel()
        {
            simScroll = GUILayout.BeginScrollView(simScroll, false, true, GUIStyle.none, theme.verticalScrollbar, panelStyle, GUILayout.ExpandHeight(true));
            GUILayout.BeginHorizontal();
            Bold("Test / Simulate");
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(Tip("Restart"))) RestartSim();
            GUILayout.EndHorizontal();
            int rolls = Pick("rolls", (int)sim.Rolls, RollNames, 0);
            sim.Rolls = (RollMode)rolls;
            showHiddenReplies = GUILayout.Toggle(showHiddenReplies, Tip(" Show hidden replies and why"));

            showTestCharacter = GUILayout.Toggle(showTestCharacter, Tip(" Test character (changes apply on Restart)"));
            if (showTestCharacter) DrawTestCharacter();

            GUILayout.Space(8);
            Bold("Conversation");
            foreach (string line in sim.Transcript.Skip(Mathf.Max(0, sim.Transcript.Count - 40)))
                GUILayout.Label(line, line.StartsWith("You:") ? accentStyle : line.StartsWith("   [") || line.StartsWith("--") ? miniStyle : wrapStyle);
            if (sim.Current != null)
            {
                GUILayout.Space(4);
                foreach (SimOption o in sim.Options())
                {
                    if (o.Visible)
                    {
                        string tag = o.Reply.Check != CheckKind.None ? "  [" + sim.CheckText(o.Reply) + "]" : "";
                        if (GUILayout.Button((o.Index + 1) + ". " + o.Reply.Text + tag)) { sim.Choose(o.Index); selNode = sim.Current != null ? sim.Current.Id : -1; selReply = -1; }
                    }
                    else if (showHiddenReplies) GUILayout.Label("(hidden) " + o.Reply.Text + " - " + o.Reason, miniWrap);
                }
                if (!sim.Options().Any(o => o.Visible)) Mini("No reply is shown to this character: the player is stuck here in the game.");
            }
            GUILayout.Space(8);
            Bold("Character now");
            Mini(StateSummary(sim.Player));
            GUILayout.EndScrollView();
        }

        private void DrawTestCharacter()
        {
            GUILayout.BeginVertical(boxStyle);
            for (int i = 0; i < 7; i++) testCharacter.Special[i] = Mathf.Clamp(IntSlider(GameNames.Special[i], testCharacter.Special[i], 1, 10), 1, 10);
            testCharacter.Level = IntField("Level", testCharacter.Level);
            testCharacter.Karma = IntField("Karma", testCharacter.Karma);
            testCharacter.Male = Pick("gender", testCharacter.Male ? 0 : 1, new[] { "Male", "Female" }, 0) == 0;
            Bold("Skills");
            int skill = Pick("simskill", simSkill, GameNames.Skills, 0);
            simSkill = skill;
            testCharacter.Skills[skill] = IntSlider(GameNames.Skills[skill], testCharacter.Skills[skill], 0, 300);
            Bold("Items, variables, perks");
            Mini("Everything the dialogue checks, with the test character's value. Change a value and click Restart.");
            foreach (DialogueCondition c in AllConditions().GroupBy(c => c.Kind + ":" + c.Ref).Select(g => g.First()))
                EditTestValue(c);
            GUILayout.EndVertical();
        }

        private int simSkill = 14;

        private IEnumerable<DialogueCondition> AllConditions()
        {
            foreach (DialogueStart s in graph.Starts) foreach (DialogueCondition c in s.Conditions) yield return c;
            foreach (DialogueNode n in graph.Nodes) foreach (DialogueReply r in n.Replies) foreach (DialogueCondition c in r.Conditions) yield return c;
        }

        private void EditTestValue(DialogueCondition c)
        {
            string label = DialogueRules.RefName(c.Kind, c.Ref, gameNames, protos, questBook);
            switch (c.Kind)
            {
                case CondKind.Item: testCharacter.Items[c.Ref] = IntField("Carries " + label, testCharacter.Item(c.Ref)); break;
                case CondKind.GlobalVar: case CondKind.Quest: testCharacter.Globals[c.Ref] = IntField(label, testCharacter.Global(c.Ref)); break;
                case CondKind.LocalVar: testCharacter.Locals[c.Ref] = IntField(label, testCharacter.Local(c.Ref)); break;
                case CondKind.Perk: if (GUILayout.Toggle(testCharacter.Perks.Contains(c.Ref), " Perk " + label) != testCharacter.Perks.Contains(c.Ref)) Flip(testCharacter.Perks, c.Ref); break;
                case CondKind.Trait: if (GUILayout.Toggle(testCharacter.Traits.Contains(c.Ref), " Trait " + label) != testCharacter.Traits.Contains(c.Ref)) Flip(testCharacter.Traits, c.Ref); break;
            }
        }

        private static void Flip(HashSet<int> set, int id) { if (!set.Remove(id)) set.Add(id); }

        private string StateSummary(TestCharacter p)
        {
            var parts = new List<string> { "Karma " + p.Karma, "XP " + p.Xp };
            parts.AddRange(p.Items.Where(kv => kv.Value > 0).Select(kv => kv.Value + " x " + DialogueRules.ItemName(kv.Key, protos)));
            parts.AddRange(p.Globals.Select(kv => (gameNames != null ? gameNames.Global(kv.Key) : "GVAR " + kv.Key) + " = " + kv.Value));
            parts.AddRange(p.Locals.Select(kv => "local " + kv.Key + " = " + kv.Value));
            return string.Join(", ", parts);
        }
    }
}
